using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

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
            gameObject.AddComponent<VrGameMainMenu>().BindShowroom(this);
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
            float dt=Mathf.Min(.055f,Time.deltaTime);
            var key=Keyboard.current;
            var pad=Gamepad.current;
            var mouse=Mouse.current;
            if(!Loading&&Visitor.Step(dt,ref feet))return;
            if(!Loading&&VrGameMainMenu.IsOpen)return;
            if(!Loading&&Garage.Active>=0){
                Garage.Control(pad!=null?pad.leftStick.ReadValue():Vector2.zero,false,false,false);
                return;
            }
            Vector2 motion=pad!=null?pad.leftStick.ReadValue():Vector2.zero;
            bool enter=pad!=null&&pad.buttonSouth.wasPressedThisFrame;
            if(key!=null){
                motion.x+=(key.dKey.isPressed?1:0)-(key.aKey.isPressed?1:0);
                motion.y+=(key.wKey.isPressed?1:0)-(key.sKey.isPressed?1:0);
                enter|=key.eKey.wasPressedThisFrame;
            }
            var cam=Eye.transform;
            Vector3 offset=Vector3.up*1.56f;
            if(Loading){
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
            if(Nearby==R154Rally.Slot&&R154Rally.Current&&R154Rally.KeyPressed())R154Rally.Current.Cycle();
            signs.Look(Nearby,false,Nearby>=0&&Arrival.Unlocked==Nearby);
            if(Nearby>=0&&R155Garage.Shortcut()&&Garage.Begin(Nearby,false))return;
            if(enter&&Nearby>=0)Board(Nearby);
            else if(key!=null&&(key.enterKey.wasPressedThisFrame||key.numpadEnterKey.wasPressedThisFrame))Board(Nearby>=0?Nearby:0,Nearby<0);
        }
        public void QuickBoardFromMenu()
        {
            if(Loading)return;
            Board(Nearby>=0?Nearby:0,Nearby<0);
        }
        void Board(int id,bool skip=false){
            if(Loading)return;
            Selected=id;
            Book.Choose(id);
            quick=skip;
            if(!quick)Arrival.Begin(id,false);
            R170Transit.Board(quick);
            loading=SceneManager.LoadSceneAsync(Race,LoadSceneMode.Single);
            loading.allowSceneActivation=false;
            signs.Board(id,0,0);
            Debug.Log($"R147 boarding {id} {Book.cars[id].prefab}");
        }
    }
}
