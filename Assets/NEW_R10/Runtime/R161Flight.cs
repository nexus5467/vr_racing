using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using VRRacing.Finale;

namespace VRRacing.Desktop
{
    // NEW R14.21. The original deck remains the through lane. Only the outer
    // spur can be armed. No force acts on the position or velocity in flight.
    [DefaultExecutionOrder(1558)]
    public sealed class R161Flight : MonoBehaviour
    {
        public const float MinSpeed=112f,MaxSpeed=160f;
        public const float Centre=529.534f;
        const string Pref="VRRacing.R161.Ride";
        public static R161Flight Current { get; private set; }
        public static float Comfort {get;private set;}
        public Transform Frame {get;private set;}
        public int Mode {get;private set;} // 0 original seat, 1 reduced tilt, 2 continuous deck
        public int Lane {get;private set;}
        public bool Armed {get;private set;}
        public float LandingValve {get;private set;}
        public bool InAir {get;private set;}
        public bool Recovering=>rescue>0;
        public bool LockVehicle=>Armed||InAir||Recovering||LandingValve>.05f;
        public int Recoveries {get;private set;}
        public int Flights {get;private set;}
        public int Landings {get;private set;}
        public float LastHang {get;private set;}
        public float LastImpact {get;private set;}
        public float LastSpeed {get;private set;}
        public float LaunchZ {get;private set;}
        public float LandedZ {get;private set;}
        public int Wheels {get;private set;}
        public R161FlightAudio Sound {get;private set;}
        PlayerVehicleSwitcher roster;
        R160Quality budget;
        XrViewDirector view;
        R149Comfort shade;
        PG.CarController driver;
        Rigidbody rb;
        WheelCollider[] hubs;
        bool deckLocked,decided,active,latched,relocated;
        float valveAge=2;
        float hold,rescue,overturned,flyTime,vertical,returnZ;
        public const float Lip=R161Isles.LipZ;
        const float Open=R161Isles.StartZ,Close=R161Isles.EndZ;
        static readonly string[] captions={"Island   /   Standard","Island   /   Soft VR","Island   /   Bridge assist"};
        void OnEnable(){Current=this;}
        void Start(){
            roster=FindObjectOfType<PlayerVehicleSwitcher>();
            view=FindObjectOfType<XrViewDirector>();
            var port=FindObjectOfType<R08Passage>();
            var root=GameObject.Find("NEW_R06_Finale");
            if(!port || !root || !roster){enabled=false;return;}
            Frame=port.transform;
            R161Isles.Install(root.transform);
            Sound=R161FlightAudio.Fit(transform);
            R161Harbor.Fit(Frame);
            Mode=R196Settings.Active?R196Settings.Ride:Mathf.Clamp(PlayerPrefs.GetInt(Pref,1),0,2);
            Debug.Log($"R161 fork ready={R161Isles.Ready} root={root.transform.position} frame={Frame.position} entry={Frame.TransformPoint(R161Isles.Path(0,Open))}");
        }
        public void Choose(int mode,bool save){
            Mode=Mathf.Clamp(mode,0,2);
            if(!save)return;
            if(R196Settings.Active)R196Settings.Shortcut(false,-1,-1,Mode);
            else if(!R195Session.Testing)PlayerPrefs.SetInt(Pref,Mode);
            if(!budget)budget=GetComponent<R160Quality>();
            if(budget){
                bool next=deckLocked && ((Mode==2)!=R161Isles.BypassEnabled);
                budget.Notify(next?"Next pass  /  "+captions[Mode]:captions[Mode]);
            }
        }
        public bool StepButton(bool down,float dt){
            if(!down){latched=false;hold=0;return false;}
            if(latched)return false;
            hold+=Mathf.Min(dt,.1f);
            if(hold<1.15f)return false;
            latched=true;return true;
        }
        void Update(){
            if(R195Session.Consumes){StepButton(false,0);return;}
            var k=Keyboard.current;
            bool y=false;
            if(view&&view.XrActive)
                InputDevices.GetDeviceAtXRNode(XRNode.LeftHand).TryGetFeatureValue(UnityEngine.XR.CommonUsages.secondaryButton,out y);
            if(StepButton(y,Time.unscaledDeltaTime) || (k!=null&&k.f10Key.wasPressedThisFrame))
                Choose((Mode+1)%3,true);
        }
        void Bind(PG.CarController next){
            Clear(active);
            driver=next;rb=next?next.GetComponent<Rigidbody>():null;
            hubs=next?next.GetComponentsInChildren<WheelCollider>():null;
            returnZ=Open-25;
        }
        void Clear(bool keepDeck=false){
            active=Armed=decided=InAir=false;
            Lane=0;Comfort=0;LandingValve=0;valveAge=2;rescue=overturned=flyTime=0;
            if(driver)driver.ClearIslandDrive();
            if(Sound)Sound.ResetFlight();
            if(shade)shade.Cover(0);
            if(!keepDeck)deckLocked=false;
            if(R161Isles.Ready){
                R161Isles.SetSupport(true);
                if(!keepDeck)R161Isles.SetBypass(false);
            }
        }
        void FixedUpdate(){
            if(!roster||!Frame||!R161Isles.Ready)return;
            if(driver!=roster.CurrentCar)Bind(roster.CurrentCar);
            if(!rb||!driver)return;
            var p=Frame.InverseTransformPoint(rb.position);
            float z=p.z,dt=Time.fixedDeltaTime;
            if(rescue>0){Recover(dt);return;}
            if(z<Open-170 || z>Close+64 || Mathf.Abs(p.x-Centre)>130){
                if(active)Clear();
                return;
            }
            Wheels=0;
            for(int j=0;j<hubs.Length;j++)if(hubs[j]&&hubs[j].isGrounded)Wheels++;
            var v=Frame.InverseTransformDirection(rb.velocity);
            float kph=v.z*3.6f;
            if(!active){returnZ=Open-25;active=true;}
            if(z<Open-2 && Wheels>=3 && Mathf.Abs(p.x-Centre)<8 && Mathf.Abs(p.y-126)<1.3f)
                returnZ=Mathf.Clamp(z-6,Open-120,Open-14);
            Lane=0;
            if(z>=Open && z<=Close && Mathf.Abs(p.x-Centre)>5){
                int side=p.x>Centre?1:-1;
                if(Mathf.Abs(p.x-R161Isles.Path(side,z).x)<Mathf.Abs(p.x-Centre))Lane=side;
            }
            float rightX=Centre+R161Isles.Offset;
            bool jumpLane=Mathf.Abs(p.x-rightX)<9 && z>Lip-63 && z<Lip+74;
            float smooth=(Mode==0?0:Mathf.SmoothStep(0,1,Mathf.Clamp01((z-Open+105)/88))*
                Mathf.SmoothStep(0,1,Mathf.Clamp01((Close+61-z)/55)));
            Comfort=Mathf.MoveTowards(Comfort,smooth,dt*2.5f);
            // Choose the whole flat bridge before its first joint. Never swap
            // slopes under a car that brakes on the lip or backs up on the deck.
            var rivals=R162Rivals.Current;
            bool occupied=rivals&&rivals.OnBridge;
            if(z<Lip-142 || z>R161Isles.BypassEnd+45){
                if(!occupied&&(deckLocked||R161Isles.BypassEnabled)){
                    R161Isles.SetBypass(false);
                    deckLocked=false;
                }
            }else if(!deckLocked && z<R161Isles.BypassStart-9 && z>R161Isles.BypassStart-23){
                bool flat=Mode==2 || kph<MinSpeed+1 || kph>MaxSpeed-2;
                if(!occupied&&flat!=R161Isles.BypassEnabled)R161Isles.SetBypass(flat);
                deckLocked=true;
            }
            if(z<Lip-56 || z>Lip+68){
                if(decided||Armed){
                    decided=Armed=false;
                    R161Isles.SetSupport(true);
                }
            }
            if(jumpLane && !decided && z>=Lip-37 && z<Lip-3.6f){
                // Fall back to the deck on a late brake or a yawed approach.
                bool ok=!R161Isles.BypassEnabled && Mode!=2 && kph>=MinSpeed && kph<=MaxSpeed && Wheels>=2 &&
                    Mathf.Abs(v.x)<3.25f && Mathf.Abs(p.x-rightX+v.x*.75f)<5 &&
                    Vector3.Dot(driver.transform.forward,Frame.forward)>.975f;
                if(ok!=Armed){Armed=ok;R161Isles.SetSupport(!ok);}
            }
            if(!decided && z>=Lip-3.6f && z<Lip+39){
                decided=true;
                if(!jumpLane || kph<MinSpeed-2 || kph>MaxSpeed+2 || Mode==2 || v.z<0){
                    Armed=false;R161Isles.SetSupport(true);
                }
            }
            // Once the trailing axle has cleared the receiving lip, close
            // the opening behind the driver. A reversal must not re-arm it.
            if(decided && Armed && !InAir && ((z>R161Isles.LandZ+5 && Wheels>=2) || v.z<0)){
                Armed=false;
                R161Isles.SetSupport(true);
            }
            if(decided && Armed && !InAir && z>Lip-1 && z<Lip+8 && v.z>0 && Wheels==0){
                driver.LeaveIslandRamp(roster.CurrentIndex);
                InAir=true;Flights++;LaunchZ=z;LastSpeed=kph;flyTime=0;Sound.Launch(v.z);
            }
            if(InAir){
                flyTime+=dt;
                if(Wheels>0 && z>R161Isles.LandZ-2.6f){
                    LastHang=flyTime;LandedZ=z;Landings++;
                    LastImpact=Mathf.Max(0,-vertical-.055f*v.z);
                    Sound.Land(LastImpact);InAir=false;
                }else if(Wheels==0){
                    // Stabilise only the chassis pitch/roll rates, leaving gravity,
                    // drag, yaw, the head pose and the suspension to the simulator.
                    var av=Frame.InverseTransformDirection(rb.angularVelocity);
                    var f=driver.transform.forward;
                    float desired=Mathf.Lerp(.081f,-.052f,Mathf.SmoothStep(0,1,Mathf.Clamp01((z-Lip-1)/21f)));
                    float pitch=Mathf.Asin(Mathf.Clamp(f.y,-1,1));
                    float roll=driver.transform.right.y;
                    float tx=Mathf.Clamp(62*(pitch-desired)-12*av.x,-8,8);
                    float tz=Mathf.Clamp(-45*roll-10*av.z,-6,6);
                    rb.AddTorque(Frame.TransformDirection(new Vector3(tx,0,tz)),ForceMode.Acceleration);
                }
            }
            if(InAir)valveAge=0;
            else valveAge+=dt;
            LandingValve=1-Mathf.SmoothStep(0,1,Mathf.Clamp01((valveAge-.53f)/.66f));
            vertical=v.y;
            if(InAir)Sound.SetFlight(1,Mathf.Abs(v.z));
            overturned=driver.transform.up.y<.22f?overturned+dt:0;
            bool outside=z>=Open-50 && z<Close+40 &&
                (p.y<122.4f || Mathf.Abs(p.x-Centre)>43 || overturned>.55f || (InAir&&(flyTime>1.45f||z>Lip+60)));
            if(outside){
                LandingValve=0;valveAge=2;
                driver.ClearIslandDrive();
                relocated=false;rescue=.001f;Sound.ResetFlight();InAir=false;
                EnsureFade();
            }
        }
        void EnsureFade(){
            if(!view||!view.ActiveCamera)return;
            if(!shade)shade=R149Comfort.Create(view.ActiveCamera);
            else if(shade.transform.parent!=view.ActiveCamera.transform)
                shade.transform.SetParent(view.ActiveCamera.transform,false);
        }
        void Recover(float dt){
            EnsureFade();
            rescue+=dt;
            if(shade)shade.Cover(Mathf.Clamp01(Mathf.Min(rescue/.12f,(.72f-rescue)/.33f)));
            if(!relocated&&rescue>=.16f){
                relocated=true;Recoveries++;
                driver.ResetVehicle();
                rb.position=Frame.TransformPoint(R161Isles.Path(0,returnZ)+Vector3.up*.29f);
                rb.rotation=Frame.rotation*Quaternion.LookRotation(R161Isles.Path(0,returnZ+2)-R161Isles.Path(0,returnZ));
                rb.velocity=rb.angularVelocity=Vector3.zero;
                driver.transform.SetPositionAndRotation(rb.position,rb.rotation);
                R161Isles.SetSupport(true);
                Armed=decided=false;Lane=0;
            }
            if(rescue>=.72f){rescue=overturned=0;Comfort=0;deckLocked=false;R161Isles.SetBypass(false);}
        }
        void OnDisable(){if(Current==this){Clear();Current=null;}}
        void OnDestroy(){if(shade)Destroy(shade.gameObject);}
    }
}
