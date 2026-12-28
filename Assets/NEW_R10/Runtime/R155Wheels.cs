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
        static readonly Mesh[] cache=new Mesh[96];
        static int owners;
        // NEW R14.35. The 12 fitted sets share one linear microdetail atlas.
        // A raised stamp is encoded as height, two gradients and rubber grain.
        static Texture2D mould;
        static readonly int Stamp=Shader.PropertyToID("_R175Mould");
        static readonly int Use=Shader.PropertyToID("_R175Use");
        public bool SidewallReady=>surface&&mould&&surface.GetTexture(Stamp)==mould;
        public float Wear(int i)=>corners[i].wear;
        void FitMould(){
            if(!mould){
                var asset=Resources.Load<TextAsset>("R175Mould");
                if(asset){
                    var bytes=asset.GetData<byte>();
                    if(bytes.Length==256*512*4){
                        mould=new Texture2D(256,512,TextureFormat.RGBA32,true,true){
                            name="R175 sidewall mould and compound",
                            wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Trilinear,anisoLevel=1
                        };
                        mould.SetPixelData(bytes,0);
                        mould.Apply(true,true);
                    }
                    Resources.UnloadAsset(asset);
                }
            }
            if(mould)surface.SetTexture(Stamp,mould);
            surface.SetVector(Use,new Vector4(.095f,1,mould?1:0,Fidelity));
        }
        // Matching outer flange and friction track sizes in rim155.py, millimetres.
        static readonly float[] Flanges={253,227,247,259,217,235,251,246,239,207,243,196};
        static readonly float[] Discs={193,156,179,196,148,172,187,190,168,137,181,132};
        static readonly int Patch=Shader.PropertyToID("_R156Patch");
        static readonly int Shear=Shader.PropertyToID("_R185Shear");
        static readonly int Rotor=Shader.PropertyToID("_R156Rotor");
        const float Nominal=.325f;
        MaterialPropertyBlock wheelState;
        Rigidbody chassis;
        float deflection,heatCapacity;
        Vector4 rotor;

        sealed class Corner
        {
            public Transform swivel;
            public MeshFilter rim,pad;
            public Renderer brake,rubber;
            public bool grounded;
            public float load,compression,width,heat,power,wear=.095f;
            public Vector3 normal,contact;
            public WheelCollider hub;
            public float radius,rotation,lateral,shear;
        }
        readonly Corner[] corners=new Corner[4];
        Material surface;
        bool gallery,near=true;
        public int Style {get;private set;}=-1;
        public int Fidelity {get;private set;}
        // One shared pair of handed meshes per style and distance band.
        // The fixed caliper and every contact transform remain in place.
        internal void SetFidelity(int level){
            if(level==Fidelity||Style<0)return;
            var left=Fetch(Style,true,false,level);
            var right=Fetch(Style,false,false,level);
            for(int i=0;i<4;i++)corners[i].rim.sharedMesh=(i&1)==0?left:right;
            Fidelity=level;
            surface.SetVector(Use,new Vector4(.095f,1,mould?1:0,level));
        }
        public int FaceCount(bool enabledOnly){
            int sum=0;
            for(int i=0;i<4;i++){
                var c=corners[i];
                if(c==null)continue;
                if(!enabledOnly||(c.rubber.enabled&&!c.rubber.forceRenderingOff))
                    sum+=R174Detail.Faces(c.rim);
                if(!enabledOnly||(c.brake.enabled&&!c.brake.forceRenderingOff))
                    sum+=R174Detail.Faces(c.pad);
            }
            return sum;
        }
        public int Finish {get;private set;}
        public int Brake {get;private set;}
        public MeshFilter Rim(int i)=>corners[i].rim;
        public MeshFilter Caliper(int i)=>corners[i].pad;
        public WheelCollider Hub(int i)=>corners[i].hub;
        public float Radius(int i)=>corners[i].radius;
        public Material Surface=>surface;
        public bool Grounded(int i)=>corners[i].grounded;
        public float Compression(int i)=>corners[i].compression; // metres
        public float LoadRatio(int i)=>corners[i].load;
        public float SideDeflection(int i)=>corners[i].shear; // metres toward local +X
        public Vector3 GroundNormal(int i)=>corners[i].normal;
        public float BrakeHeat(int i)=>corners[i].heat; // normalized visual heat, not degrees
        public float BrakePower(int i)=>corners[i].power; // torque times angular speed, W
        public float Bulge(int i){
            var c=corners[i];
            return Mathf.Min(.0085f,.38f*c.compression*Nominal/c.radius)*c.width/.125f;
        }
        static Mesh Fetch(int style,bool left,bool pad,int level=0){
            int index=level==0?style*4+(left?1:0)+(pad?2:0):48+(level-1)*24+2*style+(left?1:0);
            if(!cache[index])cache[index]=R155Rim.Load(style,left,pad,level);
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
            kit.gallery=hall;kit.Fidelity=hall?2:1;
            if(!hall){
                kit.chassis=hubs[0].attachedRigidbody;
                kit.wheelState=new MaterialPropertyBlock();
            }
            kit.surface=new Material(shader){name="R155 wheel set "+slot};
            kit.FitMould();
            kit.surface.SetFloat("_Gallery",hall?1:0);kit.surface.SetFloat("_Bay",slot);
            root.TryGetComponent<PG.VehicleDamageController>(out var damage);
            for(int i=0;i<4;i++){
                var source=setup[i];var w=hubs[i];
                var p=root.InverseTransformPoint(source?source.transform.position:w.transform.position);
                float radius=source?source.sharedMesh.bounds.extents.y*Mathf.Abs(source.transform.lossyScale.y):w.radius;
                float half=source?source.sharedMesh.bounds.extents.x*Mathf.Abs(source.transform.lossyScale.x):(i>=2?.145f:.141f);
                if(slot==0&&hall&&i>=2)radius=.3689f;

                var c=kit.corners[i]=new Corner{hub=w,radius=radius,width=half,lateral=p.x};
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
                    if(pad)c.brake=r;else c.rubber=r;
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
            if(!hall){kit.SampleLoads(0);kit.Pose(false);}
            Debug.Log($"R155 fitted {slot} hall={hall} rim={kit.Style} hidden={existing.Count} front={kit.Radius(0):F3} rear={kit.Radius(2):F3}");
            return kit;
        }
        public void Apply(int style,int finish,int brake){
            if(style!=Style){
                for(int i=0;i<4;i++){
                    corners[i].rim.sharedMesh=Fetch(style,(i&1)==0,false,Fidelity);
                    corners[i].pad.sharedMesh=Fetch(style,(i&1)==0,true);
                }
                Style=style;
                // Tall section tyres deflect more than low-profile fitments.
                deflection=Mathf.Lerp(.030f,.045f,Mathf.InverseLerp(259f,196f,Flanges[style]));
                float scale=Discs[style]/180f;
                heatCapacity=310000f*scale*scale;
                rotor=new Vector4(0,Discs[style]*.001f,Flanges[style]*.001f,0);
                surface.SetVector(Rotor,rotor);
                if(gallery){
                    // One set of uniforms for all four static corners. No split
                    // materials or per-frame work on the 12 showroom cars.
                    surface.SetVector(Patch,new Vector4(0,1,0,Nominal*deflection));
                    for(int i=0;i<4;i++){
                        var c=corners[i];
                        c.grounded=true;c.load=1;c.normal=Vector3.up;
                        c.compression=deflection*c.radius;
                        Vector3 pos=c.swivel.position;
                        pos.y=c.radius-c.compression;
                        c.swivel.position=pos;
                    }
                }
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
        // A visual bedding-in and dust parameter only. Keep one accumulator
        // per rotor for this race. Neither force nor temperature is modified.
        void Rub(Corner c){
            float work=Mathf.Clamp(c.power,0,210000)*Time.fixedDeltaTime;
            c.wear=Mathf.Clamp01(c.wear+work/(heatCapacity*18));
        }
        void FixedUpdate(){
            if(gallery)return;
            // NEW R14.29. Preserve the existing renderer and property
            // block. Sample only the state owned by this car, never a
            // different player's discs or static showroom wheels.
            var heat=R169Thermal.Current;
            if(heat&&heat.transform==transform){
                for(int k=0;k<4;k++){
                    var wheelState=heat.Wheels[k];
                    corners[k].power=wheelState.BrakeWatts;
                    corners[k].heat=wheelState.Glow;
                    Rub(corners[k]);
                }
                return;
            }
            // Use torque after the vehicle controller's brake ramp, ABS and
            // handbrake logic. A motionless disc cannot generate friction heat.
            // The energy scale is for art direction, not a thermal simulation.
            float airflow=chassis?Mathf.Min(chassis.velocity.magnitude,95f):0f;
            float dt=Time.fixedDeltaTime;
            for(int i=0;i<4;i++){
                var c=corners[i];
                var wheel=c.hub;
                float rpm=Mathf.Abs(wheel.rpm);
                c.power=wheel.enabled&&rpm>1?Mathf.Max(0,wheel.brakeTorque)*rpm*(Mathf.PI/30f):0;
                Rub(c);
                float loss=.031f+.0025f*airflow+.066f*c.heat*c.heat;
                c.heat=Mathf.Clamp01((c.heat+dt*c.power/heatCapacity)/(1+dt*loss));
            }
        }
        void SampleLoads(float dt){
            float gravity=Mathf.Max(1,Physics.gravity.magnitude);
            Vector3 up=transform.up;
            float compress=1-Mathf.Exp(-dt*38);
            float release=1-Mathf.Exp(-dt*22);
            // NEW R14.45. Read the existing contact velocities, even when
            // cycling camera modes. Never write the collider or suspension.
            var thermal=R169Thermal.Current;
            bool ready=thermal&&thermal.gameObject==gameObject&&!R164Course.Relocated;
            Vector3 right=transform.right;
            float bind=1-Mathf.Exp(-dt*24f);
            float relax=1-Mathf.Exp(-dt*15f);
            float capacity=Mathf.Lerp(.0055f,.008f,Mathf.InverseLerp(.03f,.045f,deflection));
            for(int i=0;i<4;i++){
                var c=corners[i];var w=c.hub;
                if(!w.enabled||!w.GetGroundHit(out var hit)||Vector3.Dot(hit.normal,up)<.55f){
                    c.grounded=false;
                    c.load=c.compression=c.shear=0;
                    c.normal=up;
                    continue;
                }
                float resting=Mathf.Max(1,w.sprungMass*gravity);
                float load=Mathf.Clamp(hit.force/resting,0,2.5f);
                c.load=c.grounded?Mathf.Lerp(c.load,load,load>c.load?compress:release):load;
                c.normal=hit.normal;c.contact=hit.point;c.grounded=true;
                c.compression=deflection*c.radius*Mathf.Min(1.56f,Mathf.Sqrt(c.load));
                if(!ready||!thermal.Wheels[i].Grounded){
                    c.shear=0;
                    continue;
                }
                // The contact patch lags centre motion in the *steered*
                // tyre frame. Mirror handedness changes the mesh, not +X.
                var velocity=thermal.Wheels[i].Velocity;
                var axis=hit.sidewaysDir;
                float slip=Vector3.Dot(axis,velocity)*(Vector3.Dot(axis,right)<0?-1:1);
                float direction=-Mathf.Sign(slip)*Mathf.InverseLerp(.045f,2.65f,Mathf.Abs(slip));
                float force=Mathf.Clamp01(c.load*.78f);
                float goal=direction*capacity*force*Mathf.InverseLerp(1,16,velocity.sqrMagnitude);
                bool building=Mathf.Abs(goal)>Mathf.Abs(c.shear)||goal*c.shear<0;
                c.shear=Mathf.Lerp(c.shear,goal,building?bind:relax);
                if(Mathf.Abs(c.shear)<.000002f)c.shear=0;
            }
        }
        void LateUpdate(){
            if(gallery)return;
            SampleLoads(Time.deltaTime);
            if(!corners[0].brake.forceRenderingOff)Pose(true);
        }
        void Pose(bool spin){
            var body=transform;
            var up=body.up;
            for(int i=0;i<4;i++){
                var c=corners[i];var w=c.hub;
                w.GetWorldPose(out var pos,out _);
                var p=body.InverseTransformPoint(pos);
                p.x=c.lateral;p.y+=c.radius-w.radius;
                if(c.grounded){
                    // Translate the complete upright along its suspension axis.
                    // Limit a bad ground hit (curb or teleport) to a small correction.
                    float gap=Vector3.Dot(body.TransformPoint(p)-c.contact,c.normal)-c.radius;
                    p.y-=(c.compression+Mathf.Clamp(gap,-.012f,.012f))/Mathf.Max(.55f,Vector3.Dot(up,c.normal));
                }
                c.swivel.localPosition=p;
                c.swivel.localRotation=Quaternion.Euler(0,w.steerAngle,0);
                float rpm=w.rpm;
                if(spin)c.rotation=Mathf.Repeat(c.rotation+rpm*6*Time.deltaTime,360);
                c.rim.transform.localRotation=Quaternion.Euler(c.rotation,0,0);
                // Carry the ground plane back through steer, wheel rotation and
                // unequal lateral/radial scale. No per-eye offsets or camera input.
                Vector3 n=c.rim.transform.InverseTransformDirection(c.normal);
                n.x*=c.width*Nominal/(.125f*c.radius);
                wheelState.SetVector(Patch,new Vector4(n.x,n.y,n.z,c.compression*Nominal/c.radius));
                wheelState.SetFloat(Shear,c.shear*.125f/Mathf.Max(.04f,c.width));
                rotor.x=c.heat;
                rotor.w=Mathf.SmoothStep(0,1,Mathf.InverseLerp(75,510,Mathf.Abs(rpm)));
                wheelState.SetVector(Rotor,rotor);
                wheelState.SetVector(Use,new Vector4(c.wear,c.load,mould?1:0,Fidelity));
                c.rubber.SetPropertyBlock(wheelState);
            }
        }
        void OnDestroy(){
            if(surface)Destroy(surface);
            if(--owners>0)return;
            for(int i=0;i<cache.Length;i++){if(cache[i])Destroy(cache[i]);cache[i]=null;}
            if(mould){Destroy(mould);mould=null;}
            R155Rim.ReleaseSource();
        }
    }
}
