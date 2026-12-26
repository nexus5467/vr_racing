using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;
using UnityEngine.XR;
using System.IO;

namespace VRRacing.Desktop
{
    // The cool-down is a continuation of the racing surface. No input is
    // replaced until the driver explicitly requests assistance or parks.
    [DefaultExecutionOrder(1984)]
    public sealed class R164Finish : MonoBehaviour
    {
        public const float Line=3345.376f,Centre=529.534f,StopZ=3899f;
        public static R164Finish Current {get;private set;}
        public bool Crossed {get;private set;}
        public bool Parked {get;private set;}
        public bool Showing {get;private set;}
        public bool AutoBrake {get;private set;}
        public bool Loading=>loading!=null;
        public int Bay=>Parked?1:0;
        public int Parks {get;private set;}
        public int Crossings {get;private set;}
        public float Remaining {get;private set;}
        public float SpeedKph {get;private set;}
        public float Lateral {get;private set;}
        public float StoppedFor {get;private set;}
        public string Hint {get;private set;}="";
        public Transform Frame {get;private set;}
        public int Triangles {get;private set;}
        public bool Visible=>draw&&draw.enabled;
        public Vector3 Target=>new Vector3(Centre,126,StopZ);
        public float Steer=>pilot.steer;
        public float Throttle=>pilot.power;
        public float Brake=>pilot.brake;
        public bool Holding=>pilot.hold;
        sealed class Pilot:PG.ICarControl {
            public float steer,power,brake;
            public bool hold;
            public float Acceleration=>power;
            public float BrakeReverse=>brake;
            public float Horizontal=>steer;
            public float Pitch=>0;
            public bool HandBrake=>hold;
            public bool Boost=>false;
            public void Idle(bool parked=false){hold=parked;steer=power=brake=0;}
        }
        readonly Pilot pilot=new Pilot();
        PG.ICarControl saved;
        PG.CarController car;
        Rigidbody rb;
        PlayerVehicleSwitcher roster;
        R162Sprint sprint;
        XrViewDirector view;
        VrCockpitRig rig;
        Transform anchor,seat;
        Camera shown;
        float fov,phase,lastZ,hintTime,returnTime,transition;
        bool lastA,seatView,request,known,owned,canRestart;
        Mesh geometry;
        MeshRenderer draw;
        Material mat;
        AsyncOperation loading;
        R149Comfort fade;
        void OnEnable(){Current=this;}
        void Start(){
            roster=FindObjectOfType<PlayerVehicleSwitcher>();
            view=FindObjectOfType<XrViewDirector>();
            sprint=GetComponent<R162Sprint>();
            var ride=R161Flight.Current;
            if(!ride||!ride.Frame||!roster){enabled=false;return;}
            Frame=ride.Frame;
            var data=Resources.Load<TextAsset>("R164FinishPier");
            var shader=Resources.Load<Shader>("R164Finish");
            if(!data||!shader){Debug.LogWarning("R164 arrival pier not installed");return;}
            using(var stream=new BinaryReader(new MemoryStream(data.bytes,false)))
                geometry=R10Fleet.Decode(stream,"R164 observatory and arrival lane");
            Resources.UnloadAsset(data);
            Triangles=(int)geometry.GetIndexCount(0)/3;
            var go=new GameObject("R164  /  Arrival observatory");
            go.transform.SetParent(Frame,false);
            go.transform.localPosition=Target;
            go.AddComponent<MeshFilter>().sharedMesh=geometry;
            draw=go.AddComponent<MeshRenderer>();
            draw.enabled=false;
            mat=new Material(shader){name="R164 night arrival"};
            draw.sharedMaterial=mat;draw.shadowCastingMode=ShadowCastingMode.Off;
            draw.receiveShadows=false;draw.lightProbeUsage=LightProbeUsage.Off;
            draw.reflectionProbeUsage=ReflectionProbeUsage.Off;
        }
        void Take(){
            if(!owned){saved=car.CarControl;owned=true;pilot.Idle();}
            car.CarControl=pilot;
        }
        void Release(){
            if(owned&&car&&ReferenceEquals(car.CarControl,pilot))car.CarControl=saved;
            saved=null;owned=false;pilot.Idle();
        }
        void ResetRun(){
            Release();ExitView();Crossed=AutoBrake=Parked=request=known=false;
            hintTime=StoppedFor=transition=returnTime=0;Hint="";
            if(fade)fade.Cover(0);
        }
        public void Assist(bool enable){
            if(!Crossed||!car||!rb||Loading||Showing||transition>0)return;
            if(!enable){
                Release();AutoBrake=Parked=false;StoppedFor=0;hintTime=0;return;
            }
            if(Parked||rb.isKinematic||Vector3.Dot(car.transform.forward,Frame.forward)<.58f)return;
            Take();AutoBrake=true;hintTime=0;
        }
        // A speed envelope and heading servo supply UVCP pedal and steering
        // inputs. The wheel colliders, engine, gearbox and ABS remain live.
        void FixedUpdate(){
            if(!owned||!car||!rb||!Frame||!roster||car!=roster.CurrentCar)return;
            if(!ReferenceEquals(car.CarControl,pilot)){ResetRun();return;}
            if(Parked){pilot.Idle(true);return;}
            if(!AutoBrake)return;
            Vector3 p=Frame.InverseTransformPoint(rb.position);
            float r=StopZ-p.z,dt=Time.fixedDeltaTime;
            var vel=Frame.InverseTransformDirection(rb.velocity);
            var dir=Frame.InverseTransformDirection(car.transform.forward);
            if(r>StopZ-Line+8||p.y<123||p.y>130||dir.z<.52f){Assist(false);return;}
            float dx=Centre-p.x;
            float speed=vel.z;
            float dist=Mathf.Abs(r);
            bool reverse=r< -1.2f;
            float sign=reverse?-1:1;
            float forward=speed*sign;
            float target=Mathf.Min(reverse?2.35f:40,Mathf.Sqrt(Mathf.Max(0,(dist-22)*5.05f+36)));
            if(dist<22)target=Mathf.Min(6,Mathf.Sqrt(Mathf.Max(0,dist-.32f)*1.75f));
            if(dist<4)target=Mathf.Min(target,Mathf.Max(.95f,dist*.71f));
            float look=Mathf.Clamp(Mathf.Abs(speed)*1.08f+4,5,43);
            float bearing=Mathf.Clamp(dx/look,-.36f,.36f);
            float turn=bearing-sign*dir.x-.11f*vel.x/Mathf.Max(2,Mathf.Abs(speed));
            float demand=Mathf.Clamp(turn*(look<14?1.48f:.83f),-.67f,.67f);
            pilot.steer=Mathf.MoveTowards(pilot.steer,demand,dt*1.72f);
            float err=target-forward;
            bool hold=dist<.87f&&Mathf.Abs(speed)<2.6f;
            if(hold){
                pilot.Idle(true);
                // Suppress the automatic gearbox's switch to reverse at rest.
                rb.AddForce(-Vector3.ClampMagnitude(Vector3.ProjectOnPlane(rb.velocity,Frame.up)/dt,5.8f),ForceMode.Acceleration);
                return;
            }
            pilot.hold=false;
            float gas=Mathf.Clamp(err*.27f+.045f,0,dist<14?.28f:.62f);
            float slow=Mathf.Clamp01((-err-.12f)*.23f);
            if(forward<-.5f){gas=.63f;slow=0;}
            if(forward<1.45f&&slow>0){slow=0;pilot.hold=true;}
            pilot.power=reverse?slow:gas;pilot.brake=reverse?gas:slow;
            if(forward>target+2.6f){
                float extra=Mathf.Min(7.5f,(forward-target-2.6f)*.86f);
                rb.AddForce(-Frame.forward*(extra*sign),ForceMode.Acceleration);
            }
        }
        bool IsXR=>view&&view.XrActive;
        void Update(){
            if(!Crossed||Loading||Time.timeScale<=0)return;
            var k=Keyboard.current;
            bool a=false,b=false;
            if(IsXR){
                var right=InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
                right.TryGetFeatureValue(UnityEngine.XR.CommonUsages.primaryButton,out a);
                right.TryGetFeatureValue(UnityEngine.XR.CommonUsages.secondaryButton,out b);
            }
            bool tap=a&&!lastA;lastA=a;
            if((tap&&!Parked)||(k!=null&&k.bKey.wasPressedThisFrame))Assist(!AutoBrake&&!Parked);
            if(Parked&&((k!=null&&k.pKey.wasPressedThisFrame)||tap))Showcase(!Showing);
            returnTime=b?returnTime+Mathf.Min(.08f,Time.unscaledDeltaTime):0;
            if(returnTime>=1.2f||(k!=null&&(k.enterKey.wasPressedThisFrame||k.numpadEnterKey.wasPressedThisFrame)))Replay();
        }
        public bool Replay(){
            if(!Crossed||Loading||transition>0||(!Parked&&!canRestart))return false;
            const string hall="NEW_R147_Showroom";
            string scene=Application.CanStreamedLevelBeLoaded(hall)?hall:R147Showroom.Race;
            if(!Application.CanStreamedLevelBeLoaded(scene))return false;
            if(view&&view.ActiveCamera){
                if(!fade)fade=R149Comfort.Create(view.ActiveCamera);
                fade.Cover(1);
            }
            Hint="正在返回展厅";
            loading=SceneManager.LoadSceneAsync(scene,LoadSceneMode.Single);
            return loading!=null;
        }
        public bool Showcase(bool enable){
            if(!Parked||!view||!view.ActiveCamera||Loading||transition>0)return false;
            if(Showing==enable)return true;
            if(IsXR){
                if(!rig)rig=FindObjectOfType<VrCockpitRig>();
                if(!rig||!rig.PlayerTarget)return false;
                if(!fade)fade=R149Comfort.Create(view.ActiveCamera);
                request=enable;transition=.001f;
            }else if(enable)EnterView();else ExitView();
            hintTime=0;return true;
        }
        void EnterView(){
            if(!car||!view||!view.ActiveCamera)return;
            shown=view.ActiveCamera;seatView=IsXR;
            if(seatView){
                if(!rig)return;
                if(!anchor){
                    anchor=new GameObject("R164 viewing point").transform;
                    anchor.SetParent(Frame,false);
                }
                seat=rig.PlayerTarget;
                var focus=car.transform.position;
                anchor.position=focus+Frame.TransformDirection(new Vector3(-3.38f,1.55f,4.38f));
                anchor.rotation=Quaternion.LookRotation(Vector3.ProjectOnPlane(focus-anchor.position,Frame.up),Frame.up);
                rig.PlayerTarget=anchor;
            }else fov=shown.fieldOfView;
            Showing=true;phase=-.68f;hintTime=0;
        }
        void ExitView(){
            if(!Showing)return;
            if(seatView){
                if(rig&&seat&&rig.PlayerTarget==anchor)rig.PlayerTarget=seat;
            }else if(shown)shown.fieldOfView=fov;
            Showing=false;shown=null;seat=null;hintTime=0;
        }
        void Present(){
            if(transition>0){
                transition+=Mathf.Min(Time.unscaledDeltaTime,.06f);
                if(fade)fade.Cover(Mathf.Clamp01(Mathf.Min(transition/.18f,(.68f-transition)/.29f)));
                if(transition>=.24f&&request!=Showing){
                    if(request&&Parked&&IsXR)EnterView();else ExitView();
                }
                if(transition>=.68f)transition=0;
            }
            if(!Showing)return;
            if(!view||view.ActiveCamera!=shown||IsXR!=seatView||!Parked){ExitView();return;}
            if(seatView)return;
            phase-=Time.deltaTime*.19f;
            var focus=car.transform.position+Frame.up*.76f;
            var at=focus+Frame.TransformDirection(new Vector3(5.84f*Mathf.Sin(phase),.82f+.43f*Mathf.Sin(2*phase),5.84f*Mathf.Cos(phase)));
            shown.transform.SetPositionAndRotation(at,Quaternion.LookRotation(focus-at,Frame.up));
            shown.fieldOfView=38;
        }
        void Guide(){
            if(Time.unscaledTime<hintTime)return;
            hintTime=Time.unscaledTime+.16f;
            if(Parked){
                Hint=IsXR?(Showing?"A 回到车内   长按 B 返回展厅":"A 展示车辆   长按 B 返回展厅"):
                    (Showing?"P 回到车内    Enter 返回展厅":"P 展示车辆    Enter 返回展厅");
                return;
            }
            string key=IsXR?"A":"B";
            int metres=Mathf.CeilToInt(Mathf.Abs(Remaining));
            if(AutoBrake){Hint=$"辅助入库  {metres} m   {key} 取消";return;}
            if(canRestart){Hint=IsXR?"长按 B 返回展厅   A 辅助入库":"Enter 返回展厅   B 辅助入库";return;}
            string aim=Mathf.Abs(Lateral)>1.2f?(Lateral>0?"向左对正":"向右对正"):
                Remaining< -2?"倒车入位":Remaining<2?"刹停 1 秒":Remaining<55?"轻踩刹车":"减速靠中";
            Hint=$"{aim}  {metres} m   {key} 辅助入库";
        }
        void LateUpdate(){
            if(!roster||!Frame||Loading)return;
            if(car!=roster.CurrentCar){
                bool keep=Crossed;
                ResetRun();car=roster.CurrentCar;rb=car?car.GetComponent<Rigidbody>():null;
                Crossed=keep&&car;
            }
            if(!rb||!car)return;
            Vector3 p=Frame.InverseTransformPoint(car.transform.position);
            Lateral=p.x-Centre;Remaining=StopZ-p.z;
            bool near=p.z>2630&&p.z<4010&&Mathf.Abs(Lateral)<450;
            if(draw&&draw.enabled!=near)draw.enabled=near;
            if(!near||p.z<Line-20||Mathf.Abs(Lateral)>45||Mathf.Abs(p.y-126)>9){
                if(Crossed||Showing||owned)ResetRun();
                lastZ=p.z;known=true;return;
            }
            SpeedKph=rb.velocity.magnitude*3.6f;
            if(!Crossed&&known&&lastZ<Line&&p.z>=Line&&p.z-lastZ<18&&Mathf.Abs(Lateral)<15&&Mathf.Abs(p.y-126)<7){
                Crossed=true;Crossings++;hintTime=0;
            }
            known=true;lastZ=p.z;
            if(!Crossed)return;
            bool inside=Mathf.Abs(Lateral)<1.64f&&Mathf.Abs(Remaining)<2.25f&&Mathf.Abs(p.y-126)<1.4f&&
                Vector3.Dot(car.transform.forward,Frame.forward)>.926f&&Vector3.Dot(car.transform.up,Frame.up)>.9f;
            canRestart=SpeedKph<2&&p.z>3845&&!inside;
            if(!Parked){
                StoppedFor=inside&&SpeedKph<1.32f?StoppedFor+Time.deltaTime:0;
                if(StoppedFor>=.87f){
                    Take();pilot.Idle(true);AutoBrake=false;Parked=true;Parks++;hintTime=0;
                }
            }else if(!inside||SpeedKph>5)Assist(false);
            if(mat)mat.SetVector("_Dock",new Vector4(Parked?1:0,AutoBrake?1:0,Remaining,sprint?sprint.Position:0));
            Guide();Present();
        }
        void OnDisable(){
            ResetRun();if(draw)draw.enabled=false;
            if(Current==this)Current=null;
        }
        void OnDestroy(){
            if(draw)Destroy(draw.gameObject);
            if(fade)Destroy(fade.gameObject);
            if(anchor)Destroy(anchor.gameObject);
            if(mat)Destroy(mat);
            if(geometry)Destroy(geometry);
        }
    }
}
