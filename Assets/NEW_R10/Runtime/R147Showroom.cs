using UnityEngine;
using UnityEngine.InputSystem;

namespace VRRacing.Desktop
{
    [DefaultExecutionOrder(50)]
    public sealed class R147Showroom : MonoBehaviour
    {
        public const string Race="RaceTest_NewTrack_2500";
        public static readonly string[] Names={"812 GTS","V8 FASTBACK","ELECTRIC GT","HYPERCAR","POCKET ROCKET","RALLY HATCH","TARGA","TRACK DAY","WIDEBODY","PG86","S34","GMS 4×4"};
        public static readonly string[] Types={"敞篷跑车","美式快背","纯电轿跑","超级跑车","紧凑掀背","拉力掀背","半敞篷跑车","赛道双门","宽体漂移","轻量漂移","街道竞速","四驱越野"};
        public Camera Eye{get;private set;}
        public int Nearby{get;private set;}=-1;
        public int Selected{get;private set;}=-1;
        public bool Loading=>loading!=null;
        public R147Catalogue Book{get;private set;}
        R147Signs signs;
        public R155Garage Garage {get;private set;}
        Vector3 feet;
        public R148Arrival Arrival {get;private set;}
        float pitch=6,yaw,fastClock;
        bool quick,transition;
        AsyncOperation loading;
        public R149Visitor Visitor {get;private set;}
        public void VRSelection(int id){Selected=id;}
        CursorLockMode oldLock;
        bool oldVisible;
        // NEW R14.55. The desktop catalogue borrows the visitor camera.
        // Never animate, offset or change the lens of a tracked camera.
        bool menu195,menuXR195,walkLens195;
        int exhibit195=-1,guard195=-1;
        float aspect195,visitorFov195;
        public bool InXR195 {
            get {
#if UNITY_EDITOR
                if(Visitor&&Visitor.Preview)return true;
#endif
                return UnityEngine.XR.XRSettings.isDeviceActive||(Eye&&Eye.stereoEnabled);
            }
        }
        internal bool BlockWalk195=>menu195||guard195==Time.frameCount||R195Session.Blocked;

        public void Menu195(bool visible,int index){
            if(!Eye||!Visitor||!Book||Loading)return;
            if(!visible){
                if(!menu195)return;
                menu195=false;guard195=Time.frameCount;
                bool xr=InXR195;
                if(!xr){
                    Eye.fieldOfView=visitorFov195;
                    Eye.transform.SetPositionAndRotation(feet+1.56f*Vector3.up,Quaternion.Euler(pitch,yaw,0));
                }
                signs.DesktopVisible(!xr);
                // R195Menu owns cursor restoration, including an unlocked walk.
                return;
            }
            if(Garage.Active>=0||Visitor.Phase!=R149Visitor.Stage.Browse)return;
            int id=Mathf.Clamp(index,0,Book.cars.Length-1);
            if(!menu195){
                menu195=true;exhibit195=-1;Nearby=-1;
                visitorFov195=InXR195?64f:Eye.fieldOfView;
                signs.DesktopVisible(false);
            }
            if(exhibit195!=id){exhibit195=id;aspect195=-1;}
            Compose195();
        }
        void Compose195(){
            bool xr=InXR195;
            if(xr!=menuXR195){
                menuXR195=xr;aspect195=-1;
                signs.DesktopVisible(false);
                if(xr&&!Eye.stereoEnabled)Eye.fieldOfView=visitorFov195;
            }
            if(xr)return;
            float aspect=Mathf.Max(.1f,Eye.aspect);
            if(Mathf.Abs(aspect-aspect195)<.0001f)return;
            aspect195=aspect;
            var car=Book.cars[exhibit195];
            var root=car.root;
            var half=car.half;
            // Both rows are shot from the central aisle. The hero stays on
            // the right, with its bonnet and tail clear of the navigation.
            float side=root.position.x<0?-1:1;
            const float radius=5.2f;
            float height=.55f+.44f*half.y;
            var offset=Quaternion.Euler(0,48*side,0)*Vector3.forward*radius;
            var pos=root.TransformPoint(offset+Vector3.up*height);
            var toCar=root.TransformDirection(-offset.normalized);
            var right=Vector3.Cross(Vector3.up,toCar);
            float left=1,rightmost=-1;
            for(int i=0;i<4;i++){
                var delta=root.TransformPoint(new Vector3((i&1)==0?-half.x:half.x,0,
                    (i&2)==0?-half.z:half.z))-pos;
                float a=Mathf.Atan2(Vector3.Dot(delta,right),Vector3.Dot(delta,toCar));
                left=Mathf.Min(left,a);rightmost=Mathf.Max(rightmost,a);
            }
            // Fit the two boundary rays to viewport x = 0.45 and 0.96.
            // This is an ordinary perspective lens, not a custom XR matrix.
            const float x0=-.10f,x1=.92f,span=x1-x0;
            float t=Mathf.Tan(rightmost-left);
            float horizontal=2*t/(span+Mathf.Sqrt(span*span-4*x0*x1*t*t));
            float aim=left-Mathf.Atan(x0*horizontal);
            // The UI occupies the central 16:9 rect on wider monitors.
            // Keep vertical framing and reveal more of the hall at the edges.
            aspect=Mathf.Min(aspect,16f/9f);
            var heading=Quaternion.AngleAxis(aim*Mathf.Rad2Deg,Vector3.up)*toCar;
            float pitchDown=Mathf.Atan2(height-.35f*half.y,radius)*Mathf.Rad2Deg;
            Eye.fieldOfView=2*Mathf.Atan(horizontal/aspect)*Mathf.Rad2Deg;
            Eye.transform.SetPositionAndRotation(pos,Quaternion.LookRotation(heading,Vector3.up)*Quaternion.Euler(pitchDown,0,0));
        }

        public bool Workshop197(int slot){
            if(!Eye||!Visitor||!Garage||!Book||Loading||Garage.Active>=0||
                (uint)slot>=(uint)Book.cars.Length||Visitor.Phase!=R149Visitor.Stage.Browse)return false;
            if(InXR195)return Visitor.Workshop197(slot);
            return Garage.Begin(slot,false);
        }
        public bool Drive195(int index){
            if(!Eye||!Visitor||!Book||Loading||Garage.Active>=0||
               (uint)index>=(uint)Book.cars.Length||Visitor.Phase!=R149Visitor.Stage.Browse)return false;
            if(!Application.CanStreamedLevelBeLoaded(Race))return false;
            if(InXR195){
                // Use exactly the same fade, door and confirmation sequence
                // as on foot. No vehicle is committed until the driver sits.
                if(!Visitor.FromMenu195(index))return false;
                Menu195(false,index);
                return true;
            }
            // Keep the selected stand in view for the first frame of the walk.
            // Starting from the previous aisle position can cut through another car.
            Menu195(true,index);
            if(!menu195||menuXR195)return false;
            menu195=false;guard195=Time.frameCount;
            signs.DesktopVisible(true);walkLens195=true;
            Board(index);
            if(!Loading)Menu195(true,index);
            return Loading;
        }
        void Start(){
            Book=GetComponent<R147Catalogue>();
            oldLock=Cursor.lockState;oldVisible=Cursor.visible;
            var go=new GameObject("Showroom camera");
            go.transform.SetParent(transform,false);go.tag="MainCamera";
            Eye=go.AddComponent<Camera>();
            Eye.fieldOfView=64;Eye.nearClipPlane=.04f;Eye.farClipPlane=450;
            Eye.clearFlags=CameraClearFlags.SolidColor;Eye.backgroundColor=new Color(.008f,.016f,.032f);
            go.AddComponent<AudioListener>();
            R147Hall.Build(transform);
            gameObject.AddComponent<R147Exhibits>().Setup(Book,Eye.transform);
            gameObject.AddComponent<R152Front>().Setup(Book,Eye.transform);
            gameObject.AddComponent<R150Cabins>().Setup(Book,Eye.transform);
            gameObject.AddComponent<R150Shell>().Setup(Book,Eye.transform);
            gameObject.AddComponent<R149PG>().Setup(Book,Eye.transform);
            gameObject.AddComponent<R151Contact>().Setup(Book);
            gameObject.AddComponent<R151Sport>().Setup(Book,Eye.transform);
            gameObject.AddComponent<R151Mirrors>().Setup(Book,Eye.transform);
            gameObject.AddComponent<R152Studio>().Setup(Book);
            gameObject.AddComponent<R152Tail>().Setup(Book,Eye.transform);
            var sun=new GameObject("Softbox");
            sun.transform.SetParent(transform,false);sun.transform.rotation=Quaternion.Euler(53,-42,0);
            var light=sun.AddComponent<Light>();light.type=LightType.Directional;light.intensity=.88f;
            light.color=new Color(1,.969f,.92f);light.shadows=LightShadows.None;
            feet=new Vector3(0,0,-5.55f);
            Eye.transform.SetPositionAndRotation(feet+Vector3.up*1.56f,Quaternion.Euler(pitch,0,0));
            signs=gameObject.AddComponent<R147Signs>();signs.Setup(Eye);
            R155Aero.Fit(Book.cars[0].root,null);
            Garage=gameObject.AddComponent<R155Garage>();Garage.Setup(this,signs);
            Arrival=gameObject.AddComponent<R148Arrival>();Arrival.Setup(Book,Eye);
            Visitor=gameObject.AddComponent<R149Visitor>();Visitor.Setup(this,feet,signs);
            gameObject.AddComponent<R173Gallery>().Bind(this);
            gameObject.AddComponent<R176Studio>().Bind(this);
            SetLook(true);
            R195Menu.OpenHall(this);
            Debug.Log("R147 showroom ready exhibits="+Book.cars.Length);
        }
        void SetLook(bool on){
            Cursor.lockState=on?CursorLockMode.Locked:CursorLockMode.None;Cursor.visible=!on;
        }
        void OnDestroy(){
            Cursor.lockState=oldLock;Cursor.visible=oldVisible;
        }
        // Slide along each local bounding rectangle, leaving space for the visitor's shoulders.
        public Vector3 Constrain(Vector3 p){
            p.x=Mathf.Clamp(p.x,-8.45f,8.45f);p.z=Mathf.Clamp(p.z,-6.94f,33.9f);
            foreach(var car in Book.cars){
                var q=car.root.InverseTransformPoint(p);
                float x=car.half.x+.23f-Mathf.Abs(q.x);
                float z=car.half.z+.23f-Mathf.Abs(q.z);
                if(x<=0||z<=0)continue;
                if(x<z)q.x+=Mathf.Sign(q.x)*x;else q.z+=Mathf.Sign(q.z)*z;
                p=car.root.TransformPoint(q);
            }
            return p;
        }
        public int Focus(Vector3 p,Vector3 look){
            float best=float.MaxValue;int pick=-1;
            foreach(var car in Book.cars){
                var q=car.root.InverseTransformPoint(p);
                var delta=new Vector2(Mathf.Max(0,Mathf.Abs(q.x)-car.half.x),Mathf.Max(0,Mathf.Abs(q.z)-car.half.z));
                if(delta.sqrMagnitude>2.18f*2.18f)continue;
                float facing=Vector3.Dot(look,(car.root.position-p).normalized);
                if(facing<.04f&&delta.sqrMagnitude>1.04f)continue;
                float score=delta.magnitude-.84f*facing;
                if(score<best){best=score;pick=car.root.GetSiblingIndex();}
            }
            return pick;
        }
        void Update(){
            if(!Eye)return;
            // NEW RC1. The boarding gate cannot depend on a paused race clock.
            float dt=Mathf.Min(.055f,menu195||Loading||Visitor.Phase!=R149Visitor.Stage.Browse?
                Time.unscaledDeltaTime:Time.deltaTime);
            var key=Keyboard.current;
            var pad=Gamepad.current;
            var mouse=Mouse.current;
            if(!Loading){
                bool vr=Visitor.Step(dt,ref feet);
                if(menu195){
                    Compose195();
                    Arrival.Preview195(exhibit195,dt);
                    return;
                }
                if(vr||BlockWalk195)return;
                if(menuXR195){
                    // The headset was disconnected after closing the catalogue.
                    menuXR195=false;Eye.fieldOfView=64;
                }
            }
            if(!Loading&&Garage.Active>=0){
                Garage.Control(pad!=null?pad.leftStick.ReadValue():Vector2.zero,false,false,false);
                return;
            }
            Vector2 motion=pad!=null?pad.leftStick.ReadValue():Vector2.zero;
            bool enter=(pad!=null&&pad.buttonSouth.wasPressedThisFrame)||R197Wheel.Confirm;
            if(R197Wheel.Connected&&!R195Session.Consumes){
                motion.y-=R197Wheel.Vertical;
                yaw+=R197Wheel.Horizontal*dt*74;
            }
            if(key!=null){
                motion.x+=(key.dKey.isPressed?1:0)-(key.aKey.isPressed?1:0);
                motion.y+=(key.wKey.isPressed?1:0)-(key.sKey.isPressed?1:0);
                enter|=key.eKey.wasPressedThisFrame;
            }
            var cam=Eye.transform;
            Vector3 offset=Vector3.up*1.56f;
            if(Loading){
                if(walkLens195&&!InXR195){
                    Eye.fieldOfView=Mathf.MoveTowards(Eye.fieldOfView,visitorFov195,dt*38);
                    if(Eye.fieldOfView==visitorFov195)walkLens195=false;
                }
                float t=quick?(fastClock+=dt):Arrival.Tick(dt,false);
                float fade=quick?t:t-3.62f;
                signs.Board(Selected,fade,loading.progress);
                if(!transition&&fade>.55f&&(quick||t>4.18f)&&loading.progress>=.899f){
                    transition=true;
                    if(!quick)R148Drive.Arm(Selected);
                    R170Transit.Enter(loading);
                }
                return;
            }
            {
                if(key!=null&&key.escapeKey.wasPressedThisFrame)SetLook(Cursor.lockState!=CursorLockMode.Locked);
                if(mouse!=null&&mouse.leftButton.wasPressedThisFrame&&Cursor.lockState!=CursorLockMode.Locked)SetLook(true);
                Vector2 spin=pad!=null?pad.rightStick.ReadValue()*dt*120:Vector2.zero;
                if(mouse!=null&&(Cursor.lockState==CursorLockMode.Locked||mouse.rightButton.isPressed))spin+=mouse.delta.ReadValue()*.104f;
                if(key!=null){
                    spin.x+=dt*94*((key.rightArrowKey.isPressed?1:0)-(key.leftArrowKey.isPressed?1:0));
                    spin.y+=dt*70*((key.upArrowKey.isPressed?1:0)-(key.downArrowKey.isPressed?1:0));
                }
                yaw+=spin.x;pitch=Mathf.Clamp(pitch-spin.y,-73,73);
                cam.rotation=Quaternion.Euler(pitch,yaw,0);
            }
            var heading=Quaternion.Euler(0,cam.eulerAngles.y,0);
            var speed=key!=null&&key.leftShiftKey.isPressed?4.65f:2.64f;
            feet=Constrain(feet+heading*Vector3.ClampMagnitude(new Vector3(motion.x,0,motion.y),1)*dt*speed);
            cam.position=feet+offset;
            Nearby=Focus(feet,heading*Vector3.forward);
            Arrival.Observe(Nearby,dt);
            if(Nearby>=0 && Arrival.Unlocked==Nearby)R170Transit.PrepareSeat192();
            if(Nearby==R154Rally.Slot&&R154Rally.Current&&R154Rally.KeyPressed())R154Rally.Current.Cycle();
            signs.Look(Nearby,false,Nearby>=0&&Arrival.Unlocked==Nearby);
            if(Nearby>=0&&R155Garage.Shortcut()&&Garage.Begin(Nearby,false))return;
            if(enter&&Nearby>=0)Board(Nearby);
            else if(key!=null&&(key.enterKey.wasPressedThisFrame||key.numpadEnterKey.wasPressedThisFrame))Board(Nearby>=0?Nearby:0,Nearby<0);
        }
        void Board(int id,bool skip=false){
            if(Loading)return;
            loading=R170Transit.QueueRace203(skip);
            if(loading==null)return;
            Selected=id;
            if(R195Session.Configured)R195Session.Car=id;
            Book.Choose(id);
            quick=skip;
            if(!quick)Arrival.Begin(id,false);
            signs.Board(id,0,0);
            Debug.Log($"R147 boarding {id} {Book.cars[id].prefab}");
        }
    }

    // Numbers are handling references from the race simulation. Cache the
    // twelve strings once so the catalogue never instantiates a race prefab.
    public static class R195Cars {
        static readonly string[] brief={
            "敞篷十二缸，直道提速和弯中侧滑都能兼顾",
            "长车头配十字曲轴八缸，车尾滑开后收得慢",
            "双电机起步干脆，出弯补电要轻一点",
            "低坐姿增压跑车，长直道后段仍有推力",
            "短小的涡轮掀背，收尾利落，适合练习走线",
            "四盏可拆辅助灯，连续弯里车尾回稳快",
            "半敞篷配水平对置六缸，适合沿海岸看风景",
            "低坐姿赛道双门，松手刹后车尾回稳最快",
            "宽体六缸能拉出更大侧滑角，适合长弯连漂",
            "轻巧的右舵双门，适合练习连续反打",
            "右舵双涡轮六缸，适合街道攻弯和衔接直道",
            "高坐姿四驱，车尾动作慢，适合平稳巡游"
        };
        static readonly string[] advice={
            "等方向盘开始回正，再把油门踩深。",
            "入弯前先减速，留出反打收尾的空间。",
            "松开手刹后缓补油门，避免车尾甩过头。",
            "进山口前提早制动，先把车身摆正。",
            "先练小角度转向，再试轻点手刹。",
            "逛展时走近按 K，切换辅助灯架。",
            "过连续弯时分两次给油，留出换向时间。",
            "用外侧入弯，车头指向出口再加速。",
            "大角度滑行时提早收油，别等贴墙才反打。",
            "换向时松开手刹，车尾回收后再接下一弯。",
            "雨夜出弯先顺正车轮，再补足油门。",
            "重心转移需要时间，连续弯别急着打满方向。"
        };
        static readonly string[] specs=BuildSpecs();
        static string[] BuildSpecs(){
            var result=new string[brief.Length];
            for(int i=0;i<result.Length;i++){
                var drift=R168Drift.profiles[i];
                var tyre=R169Thermal.profiles[i];
                result[i]=System.FormattableString.Invariant($"漂移基角 {drift.angle:0}°   回稳 {drift.returnTime:F2} s   胎面 {tyre.width*1000:0} mm");
            }
            return result;
        }
        public static string Brief(int index)=>(uint)index<(uint)brief.Length?brief[index]:"";
        public static string Advice(int index)=>(uint)index<(uint)advice.Length?advice[index]:"";
        public static string Specs(int index)=>(uint)index<(uint)specs.Length?specs[index]:"";
    }
}
