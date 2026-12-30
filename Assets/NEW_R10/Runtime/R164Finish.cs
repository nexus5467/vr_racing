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
        float stoppedAfterFinish;
        // NEW R14.54. A locked result survives a missed bay. The return path
        // never grants a parking award, takes the wheel or moves the camera.
        bool AlignedForAssist=>Crossed&&car&&rb&&Frame&&!rb.isKinematic&&
            Vector3.Dot(car.transform.forward,Frame.forward)>=.58f;
        bool SafeToLeave=>R164Race.Current&&R164Race.Current.Finished&&rb&&
            rb.velocity.sqrMagnitude<.36f*.36f;
        void UpdateReturn(){
            if(!Parked&&SafeToLeave)
                stoppedAfterFinish=Mathf.Min(1f,stoppedAfterFinish+Mathf.Min(.1f,Time.deltaTime));
            else stoppedAfterFinish=0;
            bool ready=stoppedAfterFinish>=1f;
            if(ready!=canRestart){hintTime=0;returnTime=0;}
            canRestart=ready;
            if(!Crossed)Hint=ready?(IsXR?"长按 B 返回展厅":"Enter 返回展厅"):
                (R164Race.Current&&R164Race.Current.Finished?"停稳 1 秒后可返回展厅":"");
        }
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
                geometry=DecodeApron(stream);
            Resources.UnloadAsset(data);
            Triangles=(int)geometry.GetIndexCount(0)/3;
            var go=new GameObject("R164  /  Arrival observatory");
            go.transform.SetParent(Frame,false);
            go.transform.localPosition=Target;
            go.AddComponent<MeshFilter>().sharedMesh=geometry;
            draw=go.AddComponent<MeshRenderer>();
            draw.enabled=false;
            mat=new Material(shader){name="R164 night arrival"};
            UpdateBays();
            draw.sharedMaterial=mat;draw.shadowCastingMode=ShadowCastingMode.Off;
            draw.receiveShadows=false;draw.lightProbeUsage=LightProbeUsage.Off;
            draw.reflectionProbeUsage=ReflectionProbeUsage.Off;
        }
        // Augment the decoded pier before its single mesh upload. Seven ground
        // inlays, the four additional rank numerals and paired suspended lamps
        // share the source's material and coordinate system.
        static Mesh DecodeApron(BinaryReader b){
            int n=b.ReadInt32(),m=b.ReadInt32();
            const int faces=7+21+2*6*6;
            if(n<3||n+4*faces>65535||m<3||m>400000||m%3!=0)
                throw new InvalidDataException("R165 apron");
            Vector3 V()=>new Vector3(b.ReadSingle(),b.ReadSingle(),b.ReadSingle());
            var p=new Vector3[n+4*faces];var normal=new Vector3[p.Length];
            var uv=new Vector2[p.Length];var t=new int[m+6*faces];
            for(int j=0;j<n;j++){
                p[j]=V();normal[j]=V();uv[j]=new Vector2(b.ReadSingle(),0);
            }
            System.Buffer.BlockCopy(b.ReadBytes(m*4),0,t,0,m*4);
            void Face(Vector3 c,Vector3 a,Vector3 d,int family){
                p[n]=c-a-d;p[n+1]=c+a-d;p[n+2]=c+a+d;p[n+3]=c-a+d;
                Vector3 axis=Vector3.Cross(a,d).normalized;
                for(int j=0;j<4;j++){normal[n+j]=axis;uv[n+j]=new Vector2(family+.25f,0);}
                t[m++]=n;t[m++]=n+1;t[m++]=n+2;t[m++]=n;t[m++]=n+2;t[m++]=n+3;
                n+=4;
            }
            var x=Vector3.right;var y=Vector3.up;var z=Vector3.forward;
            void Block(float h,float height,float station,float w,float depth,float length,int family){
                var a=x*(w*.5f);var d=y*(depth*.5f);var e=z*(length*.5f);
                var c=new Vector3(h,height,station);
                Face(c+e,a,d,family);Face(c-e,d,a,family);
                Face(c+a,d,e,family);Face(c-a,e,d,family);
                Face(c+d,e,a,family);Face(c-d,a,e,family);
            }
            for(int i=0;i<7;i++)
                Face(BayOffset(i)+y*.007f,x*3.57f,-z*4.10f,20+i);
            for(int rank=5;rank<=8;rank++){
                // Match the original pierced seven-segment fascia.
                for(int j=0;j<7;j++){
                    int segments=rank==5?109:rank==6?125:rank==7?7:127;
                    if((segments&(1<<j))==0)continue;
                    bool horizontal=j==0||j==3||j==6;
                    float u=horizontal?0:(j==1||j==2?.244f:-.244f);
                    float v=j==0?.46f:j==3?-.46f:j==6?0:j==1||j==5?.23f:-.23f;
                    var c=new Vector3(1.58f+3.66f*u,5.2f+3.66f*v,19.61f-.003f*rank);
                    Face(c,x*(1.83f*(horizontal?.41f:.075f)),y*(1.83f*(horizontal?.075f:.405f)),(rank<7?10:20)+rank);
                }
            }
            for(int j=-1;j<=1;j+=2){
                float h=j*3.40f;
                Block(h,5.98f,0,.32f,.17f,7.24f,0);
                Block(h,5.89f,0,.243f,.036f,7.02f,j<0?17:18);
                for(int end=-1;end<=1;end+=2){
                    Block(h,7.26f,3.46f*end,.046f,2.54f,.046f,5);
                    Block(h,6.08f,3.46f*end,.34f,.075f,.22f,5);
                }
            }
            if(n!=p.Length||m!=t.Length)throw new InvalidDataException("R165 fixture count");
            var mesh=new Mesh{name="R165 observatory and arrival lane",vertices=p,normals=normal,uv=uv,triangles=t};
            mesh.UploadMeshData(true);return mesh;
        }
        static Vector3 BayOffset(int i)=>new Vector3(i==0?23:i==1?-23:i==2?-13.8f:i==3?13.8f:i==4?-23:i==5?23:-13.8f,0,i>=4?-10:0);
        static readonly int ArrivalId=Shader.PropertyToID("_R165Arrival");
        static readonly int AxesId=Shader.PropertyToID("_R165Axes");
        static readonly int BaysId=Shader.PropertyToID("_R165Bays");
        static readonly int DockId=Shader.PropertyToID("_Dock");
        readonly Vector4[] bays=new Vector4[7];
        bool illuminated;
        public int ArrivalBays {get;private set;}
        public float PierLight {get;private set;}
        void LightOff(){
            if(illuminated)Shader.SetGlobalVector(ArrivalId,Vector4.zero);
            PierLight=0;illuminated=false;
        }
        void Lamps(Vector3 p){
            float mix=Mathf.SmoothStep(0,1,Mathf.InverseLerp(3857,3888,p.z));
            if(mix<=0||p.z>3940||Mathf.Abs(p.x-Centre)>40||Mathf.Abs(p.y-126)>9){LightOff();return;}
            if(!illuminated){
                var x=Frame.right;var z=Frame.forward;
                Shader.SetGlobalVector(AxesId,new Vector4(x.x,x.z,z.x,z.z));
            }
            illuminated=true;
            if(PierLight==mix)return;
            var origin=Frame.TransformPoint(Target);
            PierLight=mix;
            Shader.SetGlobalVector(ArrivalId,new Vector4(origin.x,origin.y,origin.z,mix));
        }
        void UpdateBays(){
            int count=R164Race.FieldSize-1;
            bool dirty=count!=ArrivalBays;
            ArrivalBays=count;
            var rivals=R162Rivals.Current;
            for(int i=0;i<7;i++){
                var b=BayOffset(i);
                bool parked=false;
                if(i<count&&rivals){
                    if(rivals.ThroughRace)parked=rivals.Parked(i);
                    else for(int j=0;j<rivals.Count;j++){
                        if(rivals.Parked(j)&&(rivals.LocalPosition(j)-Target-b).sqrMagnitude<12){parked=true;break;}
                    }
                }
                float level=Mathf.MoveTowards(bays[i].z,parked?1:0,Time.deltaTime*1.64f);
                if(level!=bays[i].z)dirty=true;
                bays[i]=new Vector4(b.x,b.z,level,i<count?1:0);
            }
            if(dirty)mat.SetVectorArray(BaysId,bays);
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
            canRestart=false;hintTime=StoppedFor=transition=returnTime=stoppedAfterFinish=0;Hint="";
            if(mat)mat.SetVector(DockId,Vector4.zero);
            if(fade)fade.Cover(0);
        }
        public void Assist(bool enable){
            if(!Crossed||!car||!rb||Loading||Showing||transition>0)return;
            if(!enable){
                Release();AutoBrake=Parked=false;StoppedFor=0;hintTime=0;return;
            }
            if(Parked||!AlignedForAssist)return;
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
            if(R195Session.Consumes||(!Crossed&&!canRestart)||Loading||Time.timeScale<=0)return;
            var k=Keyboard.current;
            bool a=false,b=false;
            if(IsXR){
                var right=InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
                right.TryGetFeatureValue(UnityEngine.XR.CommonUsages.primaryButton,out a);
                right.TryGetFeatureValue(UnityEngine.XR.CommonUsages.secondaryButton,out b);
            }
            bool tap=(a&&!lastA)||R197Wheel.Confirm;lastA=a;
            b|=R197Wheel.BackHeld;
            if(canRestart&&SafeToLeave&&R197Wheel.Confirm){Replay();return;}
            if((tap&&!Parked)||(k!=null&&k.bKey.wasPressedThisFrame))Assist(!AutoBrake&&!Parked);
            if(Parked&&((k!=null&&k.pKey.wasPressedThisFrame)||tap))Showcase(!Showing);
            returnTime=b&&(Parked||canRestart)?returnTime+Mathf.Min(.08f,Time.unscaledDeltaTime):0;
            if(returnTime>=1.2f||(k!=null&&(k.enterKey.wasPressedThisFrame||k.numpadEnterKey.wasPressedThisFrame)))Replay();
        }
        public bool Replay(){
            if(Loading||transition>0||(!(Crossed&&Parked)&&!(canRestart&&SafeToLeave)))return false;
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
            if(canRestart&&!AlignedForAssist){
                Hint=IsXR?"长按 B 返回展厅":"Enter 返回展厅";
                return;
            }
            if(!AutoBrake&&!AlignedForAssist){Hint="对正车头，或停稳 1 秒后返回展厅";return;}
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
            if(mat&&((near&&p.z>3410)||ArrivalBays!=R164Race.FieldSize-1))UpdateBays();
            if(near||illuminated)Lamps(p);
            // The practice timer owns this crossing, never the parking pilot.
            if(R196Practice.Active)return;
            if(!near||p.z<Line-20||Mathf.Abs(Lateral)>45||Mathf.Abs(p.y-126)>9){
                if(Crossed||Showing||owned)ResetRun();
                if(canRestart||stoppedAfterFinish>0||(R164Race.Current&&R164Race.Current.Finished))UpdateReturn();
                lastZ=p.z;known=true;return;
            }
            SpeedKph=rb.velocity.magnitude*3.6f;
            if(!Crossed&&known&&lastZ<Line&&p.z>=Line&&p.z-lastZ<18&&Mathf.Abs(Lateral)<15&&Mathf.Abs(p.y-126)<7){
                Crossed=true;Crossings++;hintTime=0;
            }
            known=true;lastZ=p.z;
            UpdateReturn();
            if(!Crossed)return;
            bool inside=Mathf.Abs(Lateral)<1.64f&&Mathf.Abs(Remaining)<2.25f&&Mathf.Abs(p.y-126)<1.4f&&
                Vector3.Dot(car.transform.forward,Frame.forward)>.926f&&Vector3.Dot(car.transform.up,Frame.up)>.9f;
            if(!Parked){
                StoppedFor=inside&&SpeedKph<1.32f?StoppedFor+Time.deltaTime:0;
                if(StoppedFor>=.87f){
                    Take();pilot.Idle(true);AutoBrake=false;Parked=true;Parks++;hintTime=0;
                }
            }else if(!inside||SpeedKph>5)Assist(false);
            var race=R164Race.Current;
            int rank=race&&race.Finished?race.Position:sprint?sprint.Position:0;
            if(mat)mat.SetVector(DockId,new Vector4(Parked?1:0,AutoBrake?1:0,Remaining,rank));
            Guide();Present();
        }
        void OnDisable(){
            LightOff();ResetRun();if(draw)draw.enabled=false;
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
