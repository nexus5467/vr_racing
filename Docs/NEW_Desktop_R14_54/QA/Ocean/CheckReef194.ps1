#requires -Version 7.0
# NEW R14.54. Run with the real Assets tree for instance data. Supply a
# separate candidate Assets directory to test before integration.
param(
    [Parameter(Mandatory=$true)][string]$Assets,
    [string]$CandidateAssets=$Assets,
    [string]$Python='python'
)
$ErrorActionPreference='Stop'
$code=Get-Content -LiteralPath (Join-Path $CandidateAssets 'NEW_R09/Runtime/R09Detail.cs') -Raw -Encoding UTF8
$source=$code.Replace('public sealed class R09Detail','public sealed partial class R09Detail')
$rows=& $Python (Join-Path $PSScriptRoot 'ReadReef194.py') $Assets
if($LASTEXITCODE -ne 0){throw 'Scene instance verification failed'}
$rows=$rows | ConvertFrom-Json
# Compile the full candidate with minimal engine stand-ins. The generated
# partial adds only tests. No measured Unity timings come from this harness.
$stub=@"
namespace UnityEngine {
    public sealed class DefaultExecutionOrder:Attribute {public DefaultExecutionOrder(int i){}}
    public static class Debug {public static void Log(string s){} }
    public static class Time {public static float time;}
    public struct Vector3 {
        public float x,y,z;
        public Vector3(float x,float y=0,float z=0){this.x=x;this.y=y;this.z=z;}
        public static Vector3 one=>new Vector3(1,1,1);
        public float magnitude=>(float)Math.Sqrt(sqrMagnitude);
        public float sqrMagnitude=>x*x+y*y+z*z;
        public static Vector3 operator-(Vector3 a,Vector3 b)=>new Vector3(a.x-b.x,a.y-b.y,a.z-b.z);
        public static Vector3 operator+(Vector3 a,Vector3 b)=>new Vector3(a.x+b.x,a.y+b.y,a.z+b.z);
        public static Vector3 operator*(Vector3 a,float b)=>new Vector3(a.x*b,a.y*b,a.z*b);
        public static Vector3 Min(Vector3 a,Vector3 b)=>new Vector3(Math.Min(a.x,b.x),Math.Min(a.y,b.y),Math.Min(a.z,b.z));
        public static Vector3 Max(Vector3 a,Vector3 b)=>new Vector3(Math.Max(a.x,b.x),Math.Max(a.y,b.y),Math.Max(a.z,b.z));
    }
    public static class Mathf {
        public static int Min(int a,int b)=>Math.Min(a,b);
        public static int Max(int a,int b)=>Math.Max(a,b);
        public static float Min(float a,float b)=>Math.Min(a,b);
        public static float Max(float a,float b)=>Math.Max(a,b);
        public static int Clamp(int a,int b,int c)=>Math.Clamp(a,b,c);
        public static float Clamp(float a,float b,float c)=>Math.Clamp(a,b,c);
    }
    public class Item {
        public string name="";
        public bool enabled=true,isActiveAndEnabled=true;
        public static implicit operator bool(Item i)=>i!=null;
        public Item attached;
        public bool TryGetComponent<T>(out T v)where T:class { v=attached as T;return v!=null;}
        public T GetComponent<T>() where T:class=>attached as T;
        public T AddComponent<T>() where T:new()=>new T();
        public List<MeshFilter> children=new List<MeshFilter>();
        public T[] GetComponentsInChildren<T>(bool all)=>typeof(T)==typeof(MeshFilter)?(T[])(object)children.ToArray():Array.Empty<T>();
    }
    public class GameObject:Item {public bool activeInHierarchy;}
    public class Transform:Item {public Vector3 position; public Transform parent;}
    public class MonoBehaviour:Item {
        public GameObject gameObject=new GameObject();
        public Transform transform=new Transform();
        protected void StartCoroutine(System.Collections.IEnumerator routine){while(routine.MoveNext()){}}
    }
    public class Mesh:Item {}
    public class LODGroup:Item {public int lodCount=4;public float size=1;}
    public class MeshFilter:Item {public Mesh sharedMesh=new Mesh();}
    public class Renderer:MonoBehaviour {
        public bool forceRenderingOff;
        public Rendering.ShadowCastingMode shadowCastingMode;
        public Bounds bounds=new Bounds();
    }
    public class MeshRenderer:Renderer {}
    public class Bounds {public Vector3 center,extents=new Vector3(1);}
}
namespace UnityEngine.Rendering {public enum ShadowCastingMode {Off,On}}
namespace UnityEngine.SceneManagement {
    public enum LoadSceneMode { Additive }
    public class Scene {
        public int handle;
        public string name="Ocean_Tunnel_Track";
        public bool isLoaded=true;
        public GameObject root=new GameObject();
        public GameObject[] GetRootGameObjects()=>new[]{root};
    }
    public static class SceneManager {
        public static Action<Scene,LoadSceneMode> sceneLoaded;
        public static int sceneCount=0;
        public static Scene GetSceneAt(int i)=>null;
    }
}
namespace PG { public class CarController:MonoBehaviour{} }
namespace VRRacing.Desktop {
    public class R09AudioBank:Item{}
    public class R09Footprint:MonoBehaviour {public void Setup(R09AudioBank a,bool b,int c){}}
    public class XrViewDirector:Item { public MonoBehaviour ActiveCamera=new MonoBehaviour();public bool XrActive,DesktopCockpit; }
    public class R09Soundscape:Item {public R09Zone Zone;}
    public enum R09Zone {Ocean,Summit,Harbour}
    public static class R160Quality {public static int Tier=1;}
    public class R164Span:Item { public bool Complete=true; }
    public static class R161Trace { public static double Now=>0; public static void End(string name,double start,int n){} }
    public sealed partial class R09Detail {
        static void Must(bool ok,string label){if(!ok)throw new InvalidOperationException(label);}
        static MeshRenderer Insert(Scene scene,string name,bool lod,bool live){
            var r=new MeshRenderer{name=name};
            r.gameObject.activeInHierarchy=live;
            r.transform.parent=new Transform{attached=lod?new LODGroup():null};
            scene.root.children.Add(new MeshFilter{attached=r,name=name});
            return r;
        }
        static R09Detail Make(Scene scene){
            var owner=new R09Detail{attached=new R09Soundscape()};
            owner.Prepare(new R09AudioBank(),new XrViewDirector());
            owner.Loaded(scene,LoadSceneMode.Additive);
            return owner;
        }
        void Pass(float metres){
            view.ActiveCamera.transform.position=new Vector3(metres);
            LateUpdate();
            foreach(var part in parts){
                Must(part.renderer.forceRenderingOff==part.hidden,"mask mismatch");
                if(part.reefAsleep)Must(!part.renderer.enabled&&part.hidden,"sleep owner");
                if(!part.hidden)Must(part.renderer.enabled,"visible renderer not restored");
            }
        }
        public static string Run(string root,string[] names,int[] rows,bool[] lod){
            var scene=new Scene();
            scene.root.name=root;
            for(int i=0;i<names.Length;i++)
                for(int j=0;j<rows[i];j++)Insert(scene,names[i],lod[i],false);
            var off=Insert(scene,names[0],false,false);off.enabled=false;
            var external=Insert(scene,names[0],false,false);external.forceRenderingOff=true;
            var native=Insert(scene,names[0],true,false);
            var other=Insert(scene,"Rocks_Merged_1",false,false);
            var test=Make(scene);
            int selected=ReefRegistered;
            Must(selected==917,"real instance eligibility");
            test.Pass(160);Must(ReefParked==12,"cold cap");
            for(int i=0;i<150;i++)test.Pass(160);
            Must(ReefParked==selected,"cold coverage");
            Must(native.enabled&&other.enabled,"foreign owner touched");
            test.OnDisable();test.OnDestroy();
            Must(!off.enabled&&external.forceRenderingOff,"original state changed on teardown");
            foreach(var p in test.parts)Must(p.renderer.enabled&&!p.renderer.forceRenderingOff,"release");
            scene=new Scene();
            scene.root.name=root;
            for(int i=0;i<16;i++)Insert(scene,names[0],false,true);
            test=Make(scene);
            for(int i=1;i<=16;i++){test.Pass(160);Must(ReefParked==i,"live cap");}
            for(int i=0;i<80;i++)test.Pass(96);
            Must(ReefParked==16&&ReefWoken==16&&ReefUrgent==0&&ReefWakePeak==1,"pre-wake and hysteresis");
            test.Pass(84);Must(test.parts[0].hidden,"equality concealed");
            test.Pass(83);Must(!test.parts[0].hidden,"back boundary");
            test.Pass(102);Must(!test.parts[0].hidden,"equality visible");
            for(int i=0;i<80;i++)test.Pass(160);
            Must(ReefParked==32,"retire again");
            test.Pass(0);Must(ReefUrgent==16&&ReefWakePeak==16,"teleport");
            var rng=new Random(194);
            for(int tier=0;tier<3;tier++){
                R160Quality.Tier=tier;
                float range=tier==0?.64f:tier==2?1.21f:1f;
                bool hidden=false;
                test.Pass(0);
                for(int i=0;i<2000;i++){
                    float distance=rng.Next(0,20000)*.01f;
                    hidden=hidden?distance*distance>=84*84*range:distance*distance>102*102*range;
                    test.Pass(distance);
                    Must(test.parts[0].hidden==hidden,"visibility regression");
                }
            }
            Must(ReefLivePeak==1,"live cap telemetry");
            test.OnDisable();test.OnDestroy();
            return "NEW R14.54 state checks passed. Effective instance candidates="+selected+", cold cap=12, live cap=1, 6000 transitions, 16/16 restored on seek.";
        }
    }
}
"@
Add-Type -TypeDefinition ($source+[Environment]::NewLine+$stub) -Language CSharp
[VRRacing.Desktop.R09Detail]::Run([string]$rows[0].root,[string[]]$rows.name,[int[]]($rows|ForEach-Object {$_.count}),[bool[]]$rows.lod)
