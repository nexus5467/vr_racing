using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace VRRacing.Desktop
{
    // Keep the actual wheel colliders and tyre forces. Only the visual contact radius
    // and the position of the rim face follow the donor body/axle.
    [DefaultExecutionOrder(1930)]
    public sealed class R155Wheels : MonoBehaviour
    {
        public static readonly string[] Names={"星芒五辐","深唇五辐","涡轮导风","分叉 Y","花瓣六辐","砂砾十二辐","弯月双七","中锁十辐","深唇网格","黑银四叶","锻造六爪","越野八孔"};
        public static readonly string[] Finishes={"原装","亮银","炭黑","古铜"};
        public static readonly string[] Brakes={"竞速红","明黄","钴蓝","烈橙"};
        static readonly Mesh[] cache=new Mesh[48];
        static int owners;
        sealed class Corner
        {
            public Transform swivel;
            public MeshFilter rim,pad;
            public Renderer brake;
            public WheelCollider hub;
            public float radius,rotation,lateral;
        }
        readonly Corner[] corners=new Corner[4];
        Material surface;
        bool gallery,near=true;
        public int Style {get;private set;}=-1;
        public int Finish {get;private set;}
        public int Brake {get;private set;}
        public MeshFilter Rim(int i)=>corners[i].rim;
        public MeshFilter Caliper(int i)=>corners[i].pad;
        public WheelCollider Hub(int i)=>corners[i].hub;
        public float Radius(int i)=>corners[i].radius;
        public Material Surface=>surface;
        static Mesh Fetch(int style,bool left,bool pad){
            int index=style*4+(left?1:0)+(pad?2:0);
            if(!cache[index])cache[index]=R155Rim.Load(style,left,pad);
            return cache[index];
        }
        // Match by quadrant, not hierarchy order. Some PG prefabs are right-hand drive.
        static int Key(Vector3 p)=>(p.z<0?2:0)+(p.x>0?1:0);
        static bool Donor(string name,int slot){
            if(slot==0)return name=="Exhibit 5";
            if(slot>=9)return name=="Wheel_02"||name=="Wheel_03";
            return name=="Wheel_FL"||name=="Wheel_FR"||name=="Wheel_RL"||name=="Wheel_RR";
        }
        public static R155Wheels Fit(Transform root,int slot,List<Renderer> exterior){
            if(root.TryGetComponent<R155Wheels>(out var found))return found;
            var shader=Resources.Load<Shader>("R155Rim");
            if(!shader||!shader.isSupported||slot<0||slot>=12)return null;
            bool hall=exterior==null;
            var existing=new List<Renderer>(12);
            var setup=new MeshFilter[4];
            var hubs=new WheelCollider[4];
            if(!hall){
                foreach(var w in root.GetComponentsInChildren<WheelCollider>())
                    hubs[Key(root.InverseTransformPoint(w.transform.position))]=w;
            }
            if(slot!=0||hall){
                foreach(var r in root.GetComponentsInChildren<MeshRenderer>()){
                    string name=r.name;
                    if(slot==0?(name=="Exhibit 2"||name=="Exhibit 3"):
                        (slot>=9&&(name.StartsWith("BrakeShoe_")||name.StartsWith("BrakeDisk_")))){
                        existing.Add(r);continue;
                    }
                    if(!Donor(name,slot)||!r.enabled||!r.TryGetComponent<MeshFilter>(out var f)||!f.sharedMesh)continue;
                    var p=root.InverseTransformPoint(f.transform.position);
                    if(Mathf.Abs(p.x)<.43f||Mathf.Abs(p.z)<.75f)continue;
                    setup[Key(p)]=f;existing.Add(r);
                }
            }
            for(int i=0;i<4;i++){
                if(((!hall&&!hubs[i])||((slot!=0||hall)&&!setup[i]))){
                    Debug.LogWarning($"R155 wheel attachment unavailable {slot}/{i} hall={hall}");return null;
                }
            }
            var kit=root.gameObject.AddComponent<R155Wheels>();owners++;
            kit.gallery=hall;
            kit.surface=new Material(shader){name="R155 wheel set "+slot};
            kit.surface.SetFloat("_Gallery",hall?1:0);kit.surface.SetFloat("_Bay",slot);
            root.TryGetComponent<PG.VehicleDamageController>(out var damage);
            for(int i=0;i<4;i++){
                var source=setup[i];var w=hubs[i];
                var p=root.InverseTransformPoint(source?source.transform.position:w.transform.position);
                float radius=source?source.sharedMesh.bounds.extents.y*Mathf.Abs(source.transform.lossyScale.y):w.radius;
                float half=source?source.sharedMesh.bounds.extents.x*Mathf.Abs(source.transform.lossyScale.x):(i>=2?.145f:.141f);
                if(slot==0&&hall&&i>=2)radius=.3689f;
                if(hall)p.y=radius-root.position.y-.003f;
                var c=kit.corners[i]=new Corner{hub=w,radius=radius,lateral=p.x};
                c.swivel=new GameObject("R155 upright "+i).transform;
                c.swivel.SetParent(root,false);c.swivel.localPosition=p;
                c.swivel.localScale=new Vector3(half/.125f,radius/.325f,radius/.325f);
                MeshFilter Part(bool pad){
                    var g=new GameObject(pad?"R155 caliper":"R155 wheel and rotor"){layer=root.gameObject.layer};
                    g.transform.SetParent(c.swivel,false);
                    var mesh=g.AddComponent<MeshFilter>();
                    var r=g.AddComponent<MeshRenderer>();r.sharedMaterial=kit.surface;
                    r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
                    r.lightProbeUsage=LightProbeUsage.Off;r.reflectionProbeUsage=ReflectionProbeUsage.Off;
                    if(pad)c.brake=r;
                    if(damage)damage.IgnoreDeformMeshes.Add(mesh);
                    exterior?.Add(r);return mesh;
                }
                c.rim=Part(false);c.pad=Part(true);
            }
            foreach(var part in existing){
                // The previous camera system can reset forceRenderingOff on
                // its original wheel list. Retire those renderers at source.
                part.enabled=false;
                part.forceRenderingOff=true;
                exterior?.Remove(part);
            }
            // Apply the saved configuration before the first draw.
            var cfg=R155Garage.Get(slot);
            kit.Apply(cfg.rim,cfg.finish,cfg.brake);
            if(!hall)kit.Pose(false);
            Debug.Log($"R155 fitted {slot} hall={hall} rim={kit.Style} hidden={existing.Count} front={kit.Radius(0):F3} rear={kit.Radius(2):F3}");
            return kit;
        }
        public void Apply(int style,int finish,int brake){
            if(style!=Style){
                for(int i=0;i<4;i++){
                    corners[i].rim.sharedMesh=Fetch(style,(i&1)==0,false);
                    corners[i].pad.sharedMesh=Fetch(style,(i&1)==0,true);
                }
                Style=style;
            }
            Finish=finish;Brake=brake;
            surface.SetFloat("_Finish",finish);surface.SetFloat("_Caliper",brake);
        }
        public void Detail(float sqrDistance){
            bool show=sqrDistance<(near?144:100);
            if(near==show)return;
            near=show;
            for(int i=0;i<4;i++)corners[i].brake.enabled=show;
        }
        void LateUpdate(){
            if(!gallery&&!corners[0].brake.forceRenderingOff)Pose(true);
        }
        void Pose(bool spin){
            var body=transform;
            for(int i=0;i<4;i++){
                var c=corners[i];var w=c.hub;
                w.GetWorldPose(out var pos,out _);
                var p=body.InverseTransformPoint(pos);
                // Retain track width and the stock physical contact point even
                // when a compact body uses a smaller tyre on the same chassis.
                p.x=c.lateral;p.y+=c.radius-w.radius;
                c.swivel.localPosition=p;
                c.swivel.localRotation=Quaternion.Euler(0,w.steerAngle,0);
                if(spin)c.rotation=Mathf.Repeat(c.rotation+w.rpm*6*Time.deltaTime,360);
                c.rim.transform.localRotation=Quaternion.Euler(c.rotation,0,0);
            }
        }
        void OnDestroy(){
            if(surface)Destroy(surface);
            if(--owners>0)return;
            for(int i=0;i<cache.Length;i++){if(cache[i])Destroy(cache[i]);cache[i]=null;}
            R155Rim.ReleaseSource();
        }
    }
}
