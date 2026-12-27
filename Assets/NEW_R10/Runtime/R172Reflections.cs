using UnityEngine;
using UnityEngine.Rendering;

namespace VRRacing.Desktop
{
    // NEW R14.32. Depth-tested images of the actual competitors, mirrored about
    // their own tyre planes. No cloned cars or recursive scene cameras.
    public static class R172Reflections
    {
        static readonly int Image=Shader.PropertyToID("_R172Bodies");
        static readonly int Pass=Shader.PropertyToID("_R172RoadVP");
        static readonly int Eye=Shader.PropertyToID("_R172RoadEye");
        static readonly int Info=Shader.PropertyToID("_R172Road");
        static readonly int Axis=Shader.PropertyToID("_R172RoadAxis");
        static readonly R163Models[] sources=new R163Models[7];
        static readonly int[] order=new int[7];
        static readonly float[] cost=new float[7];
        static RenderTexture road;
        static CommandBuffer buffer;
        static XrViewDirector view;
        static int last=-1;
        public static int Bodies{get;private set;}
        public static int Frames{get;private set;}
        public static int Width=>road?road.width:0;
        public static int Height=>road?road.height:0;
        public static int RearCars{get;private set;}
        public static int RearFrames{get;private set;}
        public static int HeadPairs{get;private set;}
        public static int TailPairs{get;private set;}
        public static Texture Road=>Bodies>0?road:null;
        public static Texture Rear=>R10Fleet.Instance?R10Fleet.Instance.RearTexture:null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset(){
            RenderPipelineManager.beginCameraRendering-=CameraBegin;
            Bodies=Frames=RearCars=RearFrames=HeadPairs=TailPairs=0;last=-1;
            view=null;
        }
        internal static void Bind(XrViewDirector v){
            view=v;
            RenderPipelineManager.beginCameraRendering-=CameraBegin;
            RenderPipelineManager.beginCameraRendering+=CameraBegin;
        }
        internal static void Dispose(){
            RenderPipelineManager.beginCameraRendering-=CameraBegin;
            Shader.SetGlobalTexture(Image,null);
            Shader.SetGlobalVector(Info,Vector4.zero);
            if(buffer!=null){buffer.Release();buffer=null;}
            if(road){road.Release();Object.Destroy(road);road=null;}
            System.Array.Clear(sources,0,sources.Length);
            view=null;Bodies=RearCars=HeadPairs=TailPairs=0;last=-1;
        }
        internal static bool Following(Transform root){
            var race=R162Rivals.Current;
            if(!root||!race)return false;
            var pos=root.position;
            for(int i=0;i<race.Count;i++){
                var other=race.DriverRoot(i);
                if(!other||!other.gameObject.activeInHierarchy)continue;
                var d=other.position-pos;
                if(d.sqrMagnitude<900&&Vector3.Dot(d,root.forward)<-1.8f)return true;
            }
            return false;
        }
        internal static void RearBegin(Camera c){
            ++RearFrames;HeadPairs=TailPairs=RearCars=0;
            var race=R162Rivals.Current;
            var origin=c.transform.position;
            if(race)for(int i=0;i<race.Count;i++){
                var other=race.DriverRoot(i);
                if(!other||!other.gameObject.activeInHierarchy)continue;
                var p=c.WorldToViewportPoint(other.position+other.up*.65f);
                if(p.z<c.nearClipPlane||p.z>c.farClipPlane||p.x<0||p.x>1||p.y<0||p.y>1)continue;
                ++RearCars;
                float side=Vector3.Dot(other.forward,origin-other.position);
                if(side>0)++HeadPairs;else ++TailPairs;
            }
            R171Night.Current?.FromCamera(c);
        }
        static void CameraBegin(ScriptableRenderContext context,Camera c){
            if(!view||!c)return;
            bool active=c==view.ActiveCamera;
            // The second case is the opt-in test recorder's alternate angle.
            if(!active&&(!Application.isBatchMode||c.name!="Trackside test camera"))return;
            if(active&&last==Time.frameCount)return;
            last=Time.frameCount;
            Bodies=0;
            Shader.SetGlobalVector(Info,Vector4.zero);
            var race=R162Rivals.Current;
            if(!race||R170Weather.Wet<.025f||R164Course.Relocated||R164Course.PlayerStage>=6)return;
            bool eco=view.XrActive||R160Quality.Tier==0;
            bool high=R172Quality.Ultra&&!eco;
            float radius=high?58:eco?24:40;
            int cap=high?7:eco?2:4;
            var eye=c.transform.position;
            var ahead=c.transform.forward;
            int count=0;
            for(int i=0;i<race.Count&&i<sources.Length;i++){
                var root=race.DriverRoot(i);
                if(!root||!root.gameObject.activeInHierarchy)continue;
                var d=root.position-eye;float sq=d.sqrMagnitude;
                if(sq>radius*radius||Vector3.Dot(d,ahead)<-2)continue;
                var car=sources[i];
                if(!car||car.transform!=root)car=sources[i]=root.GetComponent<R163Models>();
                if(!car||!car.Body||!car.Body.enabled||car.Body.forceRenderingOff||!car.Finish||!car.RoadMesh)continue;
                int j=count++;
                while(j>0&&cost[j-1]>sq){cost[j]=cost[j-1];order[j]=order[j-1];--j;}
                cost[j]=sq;order[j]=i;
            }
            if(count==0)return;
            int w=high?768:eco?256:R160Quality.Tier==2?512:384;
            int h=Mathf.Clamp(Mathf.RoundToInt(w/Mathf.Max(.6f,c.aspect)*.25f)*4,100,w);
            if(!road||road.width!=w||road.height!=h){
                if(road){road.Release();Object.Destroy(road);}
                road=new RenderTexture(w,h,16,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB){
                    name="R172 mirrored race field",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp
                };
            }
            if(!road.IsCreated()&&!road.Create())return;
            if(buffer==null)buffer=new CommandBuffer{name="R172 local wet vehicle silhouettes"};
            buffer.Clear();
            buffer.SetRenderTarget(road);
            buffer.ClearRenderTarget(true,true,Color.clear);
            // Keep these independent of the game camera's viewport, dynamic
            // resolution and jitter. XR samples the same centre projection.
            var vp=GL.GetGPUProjectionMatrix(c.nonJitteredProjectionMatrix,true)*c.worldToCameraMatrix;
            buffer.SetGlobalMatrix(Pass,vp);
            buffer.SetGlobalVector(Eye,new Vector4(eye.x,eye.y,eye.z,R171Event.City));
            buffer.SetGlobalVector(Axis,new Vector4(ahead.x,ahead.y,ahead.z,0));
            for(int i=0;i<count&&i<cap;i++){
                var source=sources[order[i]];
                int pass=source.RoadPass;
                if(pass<0)continue;
                var mesh=high&&cost[i]<196?source.CloseRoadMesh:source.RoadMesh;
                buffer.DrawMesh(mesh,source.transform.localToWorldMatrix,source.Finish,0,pass);
                ++Bodies;
            }
            if(Bodies==0)return;
            buffer.SetGlobalTexture(Image,road);
            buffer.SetGlobalVector(Info,new Vector4(1f/w,1f/h,radius,high?3:eco?1:2));
            context.ExecuteCommandBuffer(buffer);
            ++Frames;
        }
    }
}
