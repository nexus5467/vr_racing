using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using XRKeys=UnityEngine.XR.CommonUsages;

namespace VRRacing.Desktop
{
    // With a headset the virtual origin moves only on intentional locomotion
    // or behind an opaque stereo fade. The head pose itself is never animated.
    public sealed class R149Visitor : MonoBehaviour
    {
        public enum Stage { Browse, ToDoor, Open, Wait, ToSeat, Seated, Return, Depart }
        public Stage Phase {get;private set;}
        public int Near {get;private set;}=-1;
        public float Opacity=>cover?cover.Opacity:0;
        public struct Frame {
            public bool tracked,confirm,cancel,centre,rack,workshop;
            public Vector3 position;
            public Quaternion rotation;
            public Vector2 walk;
            public float turn;
        }
#if UNITY_EDITOR
        public bool Preview;
        public Frame Sample;
#endif
        R147Showroom hall;
        R147Signs signs;
        R149Comfort cover;
        Transform eye;
        Quaternion originYaw=Quaternion.identity;
        Vector3 origin,home,returnPoint,returnAim;
        Vector2 velocity;
        int slot=-1,shown=-2;
        float phaseAge,stable,lost,turnLock,helpAge,cancelFraction;
        bool live,ready,pressed,back,centred,snapArmed=true,trigger,restored;
        AsyncOperation load;
        const string intro="左摇杆走动   右摇杆转向   左手菜单键\n靠近展车，按 A 或右扳机开门";
        static string SeatPrompt197=>R197Wheel.Connected?
            "请先坐稳，面向驾驶正前方\n再按盘面确认键入座，返回键取消":confirmSeat;
        const string confirmSeat="请先坐稳，面向驾驶正前方\n再按 A 或右扳机入座    B 返回";
        public void Setup(R147Showroom room,Vector3 start,R147Signs ui){
            hall=room;eye=room.Eye.transform;signs=ui;origin=start+Vector3.up*1.56f;
        }
        static Quaternion Yaw(Vector3 direction){
            direction.y=0;
            return direction.sqrMagnitude>.001f?Quaternion.LookRotation(direction):Quaternion.identity;
        }
        public static bool ReadHead(out Vector3 p,out Quaternion q){
            var head=InputDevices.GetDeviceAtXRNode(XRNode.Head);
            p=Vector3.zero;q=Quaternion.identity;
            if(!head.isValid||!head.TryGetFeatureValue(XRKeys.isTracked,out var tracked)||!tracked)return false;
            bool pos=head.TryGetFeatureValue(XRKeys.centerEyePosition,out p)||head.TryGetFeatureValue(XRKeys.devicePosition,out p);
            bool rot=head.TryGetFeatureValue(XRKeys.centerEyeRotation,out q)||head.TryGetFeatureValue(XRKeys.deviceRotation,out q);
            return pos&&rot&&p.sqrMagnitude<10000&&Quaternion.Dot(q,q)>.9f;
        }
        Frame Poll(){
#if UNITY_EDITOR
            if(Preview)return Sample;
#endif
            Frame f=default;
            f.tracked=ReadHead(out f.position,out f.rotation);
            var left=InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
            var right=InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
            left.TryGetFeatureValue(XRKeys.primary2DAxis,out f.walk);
            left.TryGetFeatureValue(XRKeys.secondaryButton,out f.rack);
            left.TryGetFeatureValue(XRKeys.primaryButton,out f.workshop);
            if(right.TryGetFeatureValue(XRKeys.primary2DAxis,out var turn))f.turn=turn.x;
            right.TryGetFeatureValue(XRKeys.primaryButton,out f.confirm);
            right.TryGetFeatureValue(XRKeys.secondaryButton,out f.cancel);
            right.TryGetFeatureValue(XRKeys.primary2DAxisClick,out f.centre);
            if(right.TryGetFeatureValue(XRKeys.trigger,out var squeeze)){
                trigger=squeeze>(trigger?.36f:.78f);f.confirm|=trigger;
            }else if(right.TryGetFeatureValue(XRKeys.triggerButton,out var held))f.confirm|=held;
            var k=Keyboard.current;
            if(k!=null){
                f.confirm|=k.eKey.isPressed||k.enterKey.isPressed;
                f.cancel|=k.escapeKey.isPressed;f.centre|=k.hKey.isPressed;
                f.walk+=new Vector2((k.dKey.isPressed?1:0)-(k.aKey.isPressed?1:0),(k.wKey.isPressed?1:0)-(k.sKey.isPressed?1:0));
            }
            var pad=Gamepad.current;
            if(pad!=null){
                f.walk+=pad.leftStick.ReadValue();f.confirm|=pad.buttonSouth.isPressed;
                f.cancel|=pad.buttonEast.isPressed;f.turn+=pad.rightStick.x.ReadValue();
            }
            if(R197Wheel.Connected&&!R195Session.Consumes){
                f.confirm|=R197Wheel.ConfirmHeld;f.cancel|=R197Wheel.BackHeld;
                f.centre|=R197Wheel.Recenter;
                if(hall.Garage&&hall.Garage.Active<0){
                    f.walk.y-=R197Wheel.Vertical;f.turn+=R197Wheel.Horizontal;
                }
            }
            return f;
        }
        void Rebase(Frame f,Vector3 point,Vector3 forward){
            home=f.position;origin=point;
            originYaw=Yaw(forward)*Quaternion.Inverse(Yaw(f.rotation*Vector3.forward));
            Apply(f.position,f.rotation);
        }
        void Apply(Vector3 p,Quaternion q){
            eye.SetPositionAndRotation(origin+originYaw*(p-home),originYaw*q);
        }
        void LatePose(){
            if(!live||!ready||lost>0)return;
#if UNITY_EDITOR
            if(Preview)return;
#endif
            if(ReadHead(out var p,out var q))Apply(p,q);
        }
        void OnEnable(){Application.onBeforeRender+=LatePose;}
        void OnDisable(){Application.onBeforeRender-=LatePose;}
        void Enter(Stage s){
            Phase=s;phaseAge=0;restored=false;
            cover.Prompt(null);
            Debug.Log("R149 phase "+s+" car="+slot);
        }
        static float Fade(float s)=>Mathf.SmoothStep(0,1,s);
        Vector3 Floor=>new Vector3(eye.position.x,0,eye.position.z);
        bool heldRack,heldWorkshop;
        void Browse(Frame f,float dt,bool select,bool recenter){
            if(recenter)Rebase(f,Floor+Vector3.up*1.56f,eye.forward);
            bool open=(f.workshop&&!heldWorkshop)||R155Garage.Shortcut();
            heldWorkshop=f.workshop;
            turnLock=Mathf.Max(0,turnLock-dt);
            if(Mathf.Abs(f.turn)<.3f)snapArmed=true;
            if(snapArmed&&turnLock<=0&&Mathf.Abs(f.turn)>.72f){
                var q=Quaternion.Euler(0,30*Mathf.Sign(f.turn),0);
                origin=eye.position+q*(origin-eye.position);originYaw=q*originYaw;
                Apply(f.position,f.rotation);snapArmed=false;turnLock=.31f;
            }
            float len=f.walk.magnitude;
            Vector2 requested=len>.2f?f.walk/len*Mathf.InverseLerp(.2f,1,len):Vector2.zero;
            velocity=Vector2.MoveTowards(velocity,requested,dt*(len>.2f?4.2f:8));
            Quaternion heading=Yaw(eye.forward);
            var projected=Floor;
            // Constrain the virtual stick only. Physically leaning toward a door
            // must not pull the head away from its tracked position.
            if(velocity.sqrMagnitude>.0001f){
                Vector3 delta=heading*new Vector3(velocity.x,0,velocity.y)*(1.28f*dt);
                origin+=hall.Constrain(projected+delta)-hall.Constrain(projected);
                Apply(f.position,f.rotation);projected=Floor;
            }
            Near=hall.Focus(projected,heading*Vector3.forward);
            hall.Arrival.Observe(Near,dt);
            int pick=hall.Arrival.Focused;
            bool valid=Near>=0&&pick==Near;
            int id=valid?pick:-1;
            if(open&&id>=0&&hall.Garage.Begin(id,true)){
                velocity=Vector2.zero;heldRack=f.rack;cover.Prompt(null);shown=-2;return;
            }
            bool rack=id==R154Rally.Slot&&R154Rally.Current;
            bool toggle=rack&&((f.rack&&!heldRack)||R154Rally.KeyPressed());
            heldRack=f.rack;
            if(toggle)R154Rally.Current.Cycle();
            if(shown!=id||recenter||toggle){
                shown=id;helpAge=0;
                cover.Prompt(R156Profiles.WriteError?"改装未写入存档，仅本次有效\n左 X 重试    A 开门":rack?"灯架 "+R154Rally.Label+"    左 Y 切换\n左 X 改装    A / 右扳机开门":id<0?intro:"<color=#83F4D9>"+R147Showroom.Names[id]+"</color>\n左 X 改装    A / 右扳机开门");
            }
            helpAge+=dt;
            if(helpAge>4.8f)cover.Prompt(null);
            float penetration=(hall.Constrain(projected)-projected).magnitude;
            cover.Cover(Mathf.Max(1-Fade(phaseAge/.35f),Fade((penetration-.19f)/.2f)));
            if(!select||!valid||penetration>.22f)return;
            ToDoor195(pick);
        }
        // Move tracking space only behind a full fade after an explicit request.
        // The player can keep the wheel in hand and inspect the chosen car.
        internal bool Workshop197(int index){
            if(!live||!ready||!cover||lost>0||stable<.38f||Phase!=Stage.Browse)return false;
            Frame f=Poll();
            if(!f.tracked||!hall.Garage.Begin(index,true))return false;
            cover.Cover(1);
            Vector3 car=hall.Book.cars[index].root.position;
            Vector3 aisle=hall.Constrain(new Vector3(0,0,car.z-1.1f));
            Rebase(f,aisle+Vector3.up*1.50f,car-aisle);
            hall.Garage.PlaceInRoom();
            velocity=Vector2.zero;phaseAge=0;pressed=back=true;shown=-2;
            return true;
        }
        internal bool FromMenu195(int id){
            if(!live||!ready||!cover||lost>0||stable<.38f||Phase!=Stage.Browse)return false;
            // A menu confirmation cannot also be the seating gesture.
            pressed=true;back=true;
            ToDoor195(id);
            return true;
        }
        void ToDoor195(int id){
            slot=id;hall.VRSelection(slot);returnPoint=eye.position;returnAim=eye.forward;
            velocity=Vector2.zero;Enter(Stage.ToDoor);
        }
        void ReturnNow(){
            hall.Arrival.ReturnToHall();slot=-1;hall.VRSelection(-1);
            shown=-2;Enter(Stage.Browse);
        }
        // NEW RC1. Only a confirmed seat can commit a scene. A device
        // disconnect during activation must not request a second handoff.
        void Depart203(bool keepPose){
            if(restored||load==null)return;
            restored=true;
            R148Drive.Arm(slot);
            try{
                if(keepPose)VrCockpitRig.CarrySeatedPose(home,originYaw,hall.Arrival.Door.Facing);
            }finally{R170Transit.Enter(load);}
        }
        public bool Step(float dt,ref Vector3 desktopFeet){
            if(restored&&load!=null)return true;
            bool active=hall.InXR195;
            if(!active){
                if(live){
                    if(hall.Garage.Active>=0)hall.Garage.End(false);
                    if(load!=null){
                        Depart203(false);live=false;
                        return true;
                    }
                    desktopFeet=hall.Constrain(Phase==Stage.Browse?Floor:new Vector3(returnPoint.x,0,returnPoint.z));
                    ReturnNow();cover.Cover(0);signs.DesktopVisible(true);live=ready=false;
                }
                return load!=null;
            }
            if(!live){
                if(hall.Garage.Active>=0)hall.Garage.End(false);
                live=true;signs.DesktopVisible(false);
                if(!cover)cover=R149Comfort.Create(hall.Eye);
                cover.Cover(1);origin=desktopFeet+Vector3.up*1.56f;
                phaseAge=stable=lost=0;pressed=back=centred=true;
            }
            Frame f=Poll();
            bool select=f.confirm&&!pressed,abort=f.cancel&&!back,recenter=f.centre&&!centred;
            pressed=f.confirm;back=f.cancel;centred=f.centre;
            if(!f.tracked){
                lost+=dt;velocity=Vector2.zero;
                if(lost>.12f){
                    stable=0;
                    cover.Cover(Mathf.Max(cover.Opacity,Fade((lost-.12f)/.21f)));
                }
                return true;
            }
            if(!ready||lost>.12f){
                if(!ready)Rebase(f,origin,Vector3.forward);
                else Rebase(f,eye.position,eye.forward);
                ready=true;stable=0;shown=-2;
            }
            lost=0;stable+=dt;phaseAge+=dt;
            Apply(f.position,f.rotation);
            if(stable<.17f){cover.Cover(1);return true;}
            float recovery=1-Fade((stable-.17f)/.28f);
            if(Phase==Stage.Browse){
                if(hall.BlockWalk195){
                    velocity=Vector2.zero;snapArmed=false;shown=-2;
                    heldRack=f.rack;heldWorkshop=f.workshop;
                    cover.Prompt(null);
                    cover.Cover(Mathf.Max(1-Fade(phaseAge/.35f),recovery));
                    return true;
                }
                if(hall.Garage.Active>=0){
                    hall.Garage.Control(f.walk,select&&stable>.38f,abort,f.rack&&!heldRack);
                    heldRack=f.rack;heldWorkshop=f.workshop;
                    if(hall.Garage.Active<0){velocity=Vector2.zero;shown=-2;}
                    cover.Cover(Mathf.Max(1-Fade(phaseAge/.35f),recovery));return true;
                }
                Browse(f,dt,select&&stable>.38f,recenter);
                cover.Cover(Mathf.Max(cover.Opacity,recovery));return true;
            }
            var arrival=hall.Arrival;
            if(Phase==Stage.ToDoor){
                cover.Cover(Fade(phaseAge/.23f));
                if(phaseAge>=.26f){
                    arrival.Begin(slot,true);
                    var door=arrival.Door;
                    Rebase(f,door.Waiting,door.Seat-door.Waiting);
                    Enter(Stage.Open);
                }
            }else if(Phase==Stage.Open||Phase==Stage.Wait){
                float t=arrival.Tick(dt,true,true);
                cover.Cover(Mathf.Max(recovery,Phase==Stage.Open?1-Fade(phaseAge/.32f):0));
                if(abort){cancelFraction=Fade((t-.21f)/.79f);Enter(Stage.Return);return true;}
                if(Phase==Stage.Open&&t>1.04f){
                    Enter(Stage.Wait);cover.Prompt(SeatPrompt197);
                }else if(Phase==Stage.Wait){
                    if(recenter){Rebase(f,arrival.Door.Waiting,arrival.Door.Seat-arrival.Door.Waiting);cover.Prompt(null);cover.Prompt(SeatPrompt197);}
                    if(select&&phaseAge>.28f&&stable>.42f)Enter(Stage.ToSeat);
                }
            }else if(Phase==Stage.Return){
                // Also relax a half-pulled handle if B arrived before hinge travel.
                arrival.Door.Release(arrival.ActionTime,1-Fade(phaseAge/.12f));
                arrival.Door.Open(cancelFraction*(1-Fade(phaseAge/.49f)));
                cover.Cover(Fade((phaseAge-.3f)/.23f));
                if(phaseAge>=.56f){Rebase(f,returnPoint,returnAim);ReturnNow();}
            }else if(Phase==Stage.ToSeat){
                cover.Cover(Fade(phaseAge/.24f));
                if(phaseAge>=.27f){
                    load=R170Transit.QueueRace203(false);
                    if(load==null){
                        Rebase(f,returnPoint,returnAim);ReturnNow();return true;
                    }
                    Rebase(f,arrival.Door.Seat,arrival.Door.Facing);
                    if(R195Session.Configured)R195Session.Car=slot;
                    hall.Book.Choose(slot);
                    Enter(Stage.Seated);
                }
            }else if(Phase==Stage.Seated){
                cover.Cover(Mathf.Max(recovery,1-Fade(phaseAge/.37f)));
                float t=arrival.Tick(dt,true);
                if(t>3.93f&&load.progress>=.899f){cover.Prompt(null);Enter(Stage.Depart);}
                else if(t>3.93f&&shown!=-196){shown=-196;cover.Prompt("正在准备赛道\n"+R195Menu.RouteTitle);}
            }else if(Phase==Stage.Depart){
                cover.Cover(Fade(phaseAge/.28f));
                if(phaseAge>=.31f)Depart203(true);
            }
            return true;
        }
    }
}
