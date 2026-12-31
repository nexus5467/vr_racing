using UnityEngine;

namespace VRRacing.Desktop
{
    // A one-shot handoff. A direct race launch (including Enter at the gallery entrance)
    // has no interlock and retains normal instrument brightness.
    [DefaultExecutionOrder(-250)]
    public sealed class R148Drive : MonoBehaviour
    {
        public static float DashLevel {get;private set;}=1;
        public static float Sweep {get;private set;}
        public static float RadioLevel {get;private set;}=1;
        public static bool Starting {get;private set;}
        public static float Clock {get;private set;}
        static int slot;
        bool owned,previousPause;
        UnityEngine.UI.Image veil;
        R149Comfort stereo;
        VrCockpitRig rig;
        float settling;
        bool buckle,crank,awakeSound,needle,tape;
        PG.CarController car;
        PlayerVehicleSwitcher switcher;
        R148Foley foley;
        XrViewDirector view;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset(){
            Starting=false;DashLevel=RadioLevel=1;Sweep=Clock=0;
        }
        public static void Arm(int id){
            slot=id;Starting=true;DashLevel=Sweep=RadioLevel=Clock=0;
        }
        void Awake(){
            if(!Starting){enabled=false;return;}
            owned=true;
            previousPause=AudioListener.pause;
            AudioListener.pause=true;
            foley=gameObject.AddComponent<R148Foley>();
            switcher=FindObjectOfType<PlayerVehicleSwitcher>();
            view=FindObjectOfType<XrViewDirector>();
        }
        void Start(){
            if(!owned||!view||!view.ActiveCamera)return;
            if(view.XrActive){
                rig=FindObjectOfType<VrCockpitRig>();
                stereo=R149Comfort.Create(view.ActiveCamera);
                stereo.Cover(1);
                return;
            }
            var camera=view.ActiveCamera;
            var canvas=new GameObject("Arrival fade",typeof(RectTransform),typeof(Canvas)).GetComponent<Canvas>();
            canvas.transform.SetParent(transform,false);
            canvas.renderMode=RenderMode.ScreenSpaceCamera;
            canvas.worldCamera=camera;canvas.planeDistance=camera.nearClipPlane+.01f;canvas.sortingOrder=120;
            veil=new GameObject("Exposure",typeof(RectTransform),typeof(UnityEngine.UI.Image)).GetComponent<UnityEngine.UI.Image>();
            veil.transform.SetParent(canvas.transform,false);
            veil.raycastTarget=false;veil.color=Color.black;
            var t=veil.rectTransform;t.anchorMin=Vector2.zero;t.anchorMax=Vector2.one;
            t.offsetMin=t.offsetMax=Vector2.zero;
        }
        static float Ease(float a,float b,float t)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
        void Play(string cue){
            var pos=view&&view.ActiveCamera?view.ActiveCamera.transform.position:car.transform.position;
            foley.Play(cue,slot,pos);
        }
        void Update(){
            if(!Starting){Release();return;}
            if(!car&&switcher)car=switcher.CurrentCar;
            if(!car){Release();return;}
            // Keep the existing seated blackout over scene activation. The
            // guard uses wall time and never stalls the quick-start path.
            if(Clock<=0&&R170Transit.HoldCover)return;
            if(stereo&&view&&view.XrActive&&Clock<=0){
                settling+=Mathf.Min(.07f,Time.unscaledDeltaTime);
                if(settling<.15f||(rig&&!rig.EyeReady&&settling<3.15f))return;
            }
            // NEW RC1. Paused simulation must not own the ignition curtain.
            // Keep the frame cap so a slow activation never skips the fade.
            float t=Clock+=Mathf.Min(.07f,Time.unscaledDeltaTime);
            if(stereo){
                stereo.Cover(1-Ease(.02f,.48f,t));
                if(t>=.48f){Destroy(stereo.gameObject);stereo=null;}
            }
            if(veil){
                veil.color=new Color(.008f,.019f,.032f,1-Ease(.03f,.49f,t));
                if(t>=.49f){Destroy(veil.transform.parent.gameObject);veil=null;}
            }
            if(t>=.09f&&!buckle){
                buckle=true;Play("belt");
                Debug.Log($"R148 belt slot={slot} engine={car.EngineIsOn}");
            }
            if(t>=.91f&&!crank){
                crank=true;
                if(!car.EngineIsOn)car.StartEngine();
                // The sequence already supplies the starter sound. Remove only UVCP's
                // queued one-shot before unpausing, leaving looping RPM layers alone.
                var sfx=car.GetComponentInChildren<PG.CarSFX>();
                if(sfx)foreach(var a in sfx.GetComponentsInChildren<AudioSource>())
                    if(a.name=="OtherSource"&&!a.loop)a.Stop();
                Play("ignition");
                Debug.Log($"R148 ignition t={t:F3}");
            }
            if(t>=1.36f&&!awakeSound){
                awakeSound=true;
                AudioListener.pause=previousPause;
            }
            if(t>=1.48f&&!needle){needle=true;Play("sweep");}
            DashLevel=Ease(1.24f,1.71f,t);
            Sweep=Ease(1.54f,2.21f,t)*(1-Ease(2.29f,2.99f,t));
            if(t>=3.09f&&!tape){tape=true;Play("radio");}
            RadioLevel=Ease(3.12f,3.83f,t);
            if(t>=3.94f){
                Debug.Log($"R148 ready slot={slot} engine={car.EngineIsOn} rpm={car.EngineRPM:F0} t={t:F3}");
                Release();
            }
        }
        void Release(){
            if(!owned)return;
            if(stereo)Destroy(stereo.gameObject);
            if(veil)Destroy(veil.transform.parent.gameObject);
            AudioListener.pause=previousPause;owned=false;
            Starting=false;DashLevel=RadioLevel=1;Sweep=0;
            enabled=false;
        }
        void OnDisable(){Release();}
        void OnDestroy(){Release();}
    }
}
