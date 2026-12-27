using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace VRRacing.Desktop
{
    // One emitter frame per player, shared by the cockpit, mirrors and both eyes.
    // The active R153 kit calls Step after reading the vehicle's light circuits.
    [DisallowMultipleComponent]
    public sealed class R159RoadLight : MonoBehaviour
    {
        static readonly int FrameId=Shader.PropertyToID("_R159Frame");
        static readonly int BeamId=Shader.PropertyToID("_R159Beam");
        static readonly int AimId=Shader.PropertyToID("_R159Aim");
        static readonly int ResponseId=Shader.PropertyToID("_R159Response");
        static R159RoadLight owner;
        public int Mode {get;private set;}
        public int Model {get;private set;}
        public float Low {get;private set;}
        public float High {get;private set;}
        public float Brake {get;private set;}
        public float Tail => Mathf.Clamp01(Low+High);
        public float Tunnel {get;private set;}
        public float Adaptation {get;private set;}
        public float Bounce {get;private set;}
        public float Reach => Low*44f+High*94f;
        public bool OceanBound => deck&&replacement&&deck.sharedMaterial==replacement;
        R160Scatter scatter;
        static readonly int DuskId=Shader.PropertyToID("_R146Journey");
        public float Mist=>scatter?.Density??0;
        public bool MistVisible=>scatter!=null&&scatter.Visible;
        public int MistSlices=>scatter?.Slices??0;
        public int ReceiverSets=>scatter?.Sets??0;
        R153Lamps kit;
        Light[] native;
        int[] masks;
        Vector3 previous;
        Vector4 aim;
        float cover;
        bool reset;
        Renderer deck;
        Material original,replacement;

        public void SetMode(int mode){Mode=Mathf.Clamp(mode,0,3);}
        internal void Select(R153Lamps lamps){
            kit=lamps;Model=kit.Model;
            Bounds front=kit.Front.localBounds, rear=kit.Tail.localBounds;
            aim=new Vector4(Mathf.Clamp(front.extents.x*.83f,.47f,.89f),
                front.max.z, rear.min.z, Mathf.Clamp(front.center.y,.32f,1.1f));
            if(isActiveAndEnabled)Acquire();
        }
        void OnEnable(){if(kit)Acquire();}
        void Acquire(){
            if(owner==this)return;
            if(owner)owner.Release();
            owner=this;reset=true;
            // The ocean streamer can re-enable PG spots every frame. Keep its
            // mechanisms and circuits alive but do not light the road twice.
            native=GetComponentsInChildren<Light>(true);
            masks=new int[native.Length];
            for(int j=0;j<native.Length;j++){
                var lamp=native[j];
                if(lamp.type!=LightType.Spot){native[j]=null;continue;}
                masks[j]=lamp.cullingMask;lamp.cullingMask=0;
            }
            SceneManager.sceneLoaded+=Ocean;
            SceneManager.sceneUnloaded+=Leave;
            var scene=SceneManager.GetSceneByName("Ocean_Tunnel_Track");
            if(scene.isLoaded)Ocean(scene,LoadSceneMode.Additive);
            Shader.SetGlobalVector(AimId,aim);
            scatter=new R160Scatter(transform);
        }
        void Ocean(Scene scene,LoadSceneMode mode){
            if(scene.name!="Ocean_Tunnel_Track"||deck)return;
            var shader=Shader.Find("VRRacing/TrackSurface");
            if(!shader||!shader.isSupported)return;
            foreach(var root in scene.GetRootGameObjects()){
                var t=root.name=="Ocean_TunnelCore"?root.transform:root.transform.Find("Ocean_TunnelCore");
                if(!t)continue;
                t=t.Find("Ocean_RoadDeck");
                if(!t||!t.TryGetComponent<Renderer>(out deck))continue;
                original=deck.sharedMaterial;
                if(!original||original.shader==shader)return;
                // The stock Lit deck has unit scale and no normal texture.
                replacement=new Material(shader){name="R159 Ocean road",enableInstancing=original.enableInstancing};
                replacement.SetTexture("_BaseMap",original.GetTexture("_BaseMap"));
                replacement.SetColor("_BaseColor",original.GetColor("_BaseColor"));
                replacement.SetFloat("_Smoothness",original.GetFloat("_Smoothness"));
                replacement.SetFloat("_Metallic",original.GetFloat("_Metallic"));
                replacement.SetFloat("_TileScale",1);
                replacement.SetFloat("_R159OceanDeck",1);
                replacement.SetFloat("_BumpScale",0);
                deck.sharedMaterial=replacement;
                return;
            }
        }
        void Leave(Scene s){if(s.name=="Ocean_Tunnel_Track")RestoreDeck();}
        void RestoreDeck(){
            if(OceanBound)deck.sharedMaterial=original;
            if(replacement)Destroy(replacement);
            deck=null;original=null;replacement=null;
        }
        void OnDisable(){if(owner==this)Release();}
        void Release(){
            scatter?.Release();scatter=null;
            SceneManager.sceneLoaded-=Ocean;
            SceneManager.sceneUnloaded-=Leave;
            RestoreDeck();
            for(int j=0;j<native.Length;j++)if(native[j])native[j].cullingMask=masks[j];
            Shader.SetGlobalVector(BeamId,Vector4.zero);
            Shader.SetGlobalVector(AimId,Vector4.zero);
            Shader.SetGlobalVector(ResponseId,Vector4.zero);
            Shader.SetGlobalMatrix(FrameId,Matrix4x4.identity);
            Low=High=Brake=Tunnel=Adaptation=Bounce=cover=0;
            owner=null;
        }
        internal float Step(float circuit,float brake,bool reverse){
            if(owner!=this)return circuit;
            if(Keyboard.current!=null&&Keyboard.current.jKey.wasPressedThisFrame&&Time.timeScale>0)
                SetMode((Mode+1)%4);
            var p=transform.position;
            bool jump=reset||(p-previous).sqrMagnitude>64*64;
            previous=p;
            float dt=Mathf.Min(.1f,Time.deltaTime);
            float target=Mathf.Max(cover,R146Motor.Enclosure(p));
            Tunnel=jump?target:Mathf.Lerp(Tunnel,target,1-Mathf.Exp(-dt*10));
            Adaptation=jump?target:Mathf.Lerp(Adaptation,Tunnel,1-Mathf.Exp(-dt*(Tunnel>Adaptation?2.25f:3.4f)));
            float signal=Mode==0?Mathf.Max(circuit,Mathf.SmoothStep(0,1,Mathf.InverseLerp(.08f,.67f,Tunnel))):Mode==3?0:1;
            if(Mode==0)signal=Mathf.Max(signal,R171Event.City);
            float step=jump?1:dt*4.4f;
            Low=Mathf.MoveTowards(Low,Mode==2?0:signal,step);
            High=Mathf.MoveTowards(High,Mode==2?1:0,step);
            Brake=Mathf.MoveTowards(Brake,brake,jump?1:dt*14f);
            Bounce=(Low*.85f+High)*(.42f+.58f*Adaptation);
            Shader.SetGlobalMatrix(FrameId,transform.worldToLocalMatrix);
            Shader.SetGlobalVector(BeamId,new Vector4(Low,High,Tail,Brake));
            Shader.SetGlobalVector(ResponseId,new Vector4(Tunnel,Adaptation,reverse?1:0,1));
            scatter?.Step(Low,High,Tunnel,Mathf.Max(R171Event.City,Shader.GetGlobalVector(DuskId).x));
            reset=false;
            return Tail;
        }
        // Called before R144's existing temporal response. The return from
        // pavement and rear reflectors is indirect and deliberately restrained.
        internal static void ApplyCabin(Transform car,float roof,ref Vector3 fill,ref Vector3 local){
            if(!owner||owner.transform!=car)return;
            owner.cover=roof;
            float t=owner.Tunnel,a=owner.Adaptation;
            fill*=1-.25f*t+.19f*a;
            local+=new Vector3(.014f,.025f,.041f)*owner.Bounce+
                   new Vector3(.012f,.0017f,.0008f)*(owner.Brake+.12f*owner.Tail)*(.34f+.66f*t);
        }
    }
}
