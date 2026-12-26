using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace VRRacing.Desktop
{
    // One mesh for nested, soft projector shells. Opaque geometry occludes
    // each shell with the normal depth test, including the hood in cockpit view.
    internal sealed class R160Scatter
    {
        readonly struct Binding {
            public readonly Renderer surface;
            public readonly Material before,after;
            public readonly int slot;
            public Binding(Renderer r,int i,Material a,Material b){surface=r;slot=i;before=a;after=b;}
        }
        readonly List<Binding> bindings=new List<Binding>();
        readonly Dictionary<Material,Material> copies=new Dictionary<Material,Material>();
        readonly List<MeshRenderer> renderers=new List<MeshRenderer>();
        readonly List<Material> slots=new List<Material>();
        readonly Shader solid;
        readonly List<Transform> traffic=new List<Transform>(3);
        readonly Transform driver;
        static readonly int ScreenCar=Shader.PropertyToID("_R160Car");
        bool blocked;
        // A soft angular shadow for the nearest opponent, in the same frame as the
        // road projector. No render target, contact query or second eye traversal.
        void TrafficShadow(bool on){
            Vector4 winner=Vector4.zero;
            if(on){
                var inverse=driver.worldToLocalMatrix;
                float nearest=58;
                for(int j=0;j<traffic.Count;j++){
                    var other=traffic[j];
                    if(!other||!other.gameObject.activeInHierarchy)continue;
                    Vector3 q=inverse.MultiplyPoint3x4(other.position);
                    if(q.z<3.8f||q.z>=nearest||Mathf.Abs(q.y)>1.2f+.036f*q.z||Mathf.Abs(q.x)>1.5f+.36f*q.z)continue;
                    float oblique=Mathf.Abs(Vector3.Dot(other.forward,driver.right));
                    nearest=q.z;
                    winner=new Vector4(q.x,q.z,.91f+oblique*1.04f,1);
                }
                // The finale uses visual pace cars. Reuse the same angular mask
                // without giving a second vehicle collision or shadow geometry.
                var rivals=R162Rivals.Current;
                var ride=R161Flight.Current;
                if(rivals&&rivals.Running&&ride&&ride.Frame){
                    var toLamp=inverse*ride.Frame.localToWorldMatrix;
                    for(int i=0;i<rivals.Count;i++){
                        if(rivals.Airborne(i))continue;
                        Vector3 q=toLamp.MultiplyPoint3x4(rivals.LocalPosition(i));
                        if(q.z<3.8f||q.z>=nearest||Mathf.Abs(q.y)>1.2f+.036f*q.z||Mathf.Abs(q.x)>1.5f+.36f*q.z)continue;
                        nearest=q.z;
                        winner=new Vector4(q.x,q.z,.95f,1);
                    }
                }
            }
            if(winner.w>0||blocked)Shader.SetGlobalVector(ScreenCar,winner);
            blocked=winner.w>0;
        }
        readonly MeshRenderer veil;
        readonly MeshFilter filter;
        readonly PG.VehicleDamageController damage;
        readonly Material mist;
        readonly Mesh[] meshes=new Mesh[2];
        public int Sets=>bindings.Count;
        public float Density {get;private set;}
        public int Slices {get;private set;}
        public bool Visible=>veil&&veil.enabled;
        static readonly int Dose=Shader.PropertyToID("_Dose");
        public R160Scatter(Transform car){
            driver=car;
            solid=Resources.Load<Shader>("R160Solid");
            SceneManager.sceneLoaded+=Bind;
            SceneManager.sceneUnloaded+=Unbind;
            for(int j=0;j<SceneManager.sceneCount;j++)Bind(SceneManager.GetSceneAt(j),LoadSceneMode.Additive);
            var shader=Resources.Load<Shader>("R160Mist");
            if(!shader||!shader.isSupported)return;
            var obj=new GameObject("R160 suspended light");
            obj.transform.SetParent(car,false);
            filter=obj.AddComponent<MeshFilter>();
            damage=car.GetComponent<PG.VehicleDamageController>();
            if(damage)damage.IgnoreDeformMeshes.Add(filter);
            veil=obj.AddComponent<MeshRenderer>();
            veil.enabled=false;
            veil.shadowCastingMode=ShadowCastingMode.Off;
            veil.receiveShadows=false;
            veil.lightProbeUsage=LightProbeUsage.Off;
            veil.reflectionProbeUsage=ReflectionProbeUsage.Off;
            veil.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
            mist=new Material(shader){name="R160 droplet scattering"};
            veil.sharedMaterial=mist;
        }
        void Bind(Scene s,LoadSceneMode mode){
            if(!solid||!solid.isSupported||!s.isLoaded)return;
            foreach(var root in s.GetRootGameObjects()){
                string key=root.name;
                bool ai=key.StartsWith("AI Car ");
                if(ai&&!traffic.Contains(root.transform))traffic.Add(root.transform);
                if(!ai&&key!="Ocean_TunnelCore"&&key!="Bridge_CableStayed"&&key!="ExitApproach_1300m"&&
                   key!="EntryApproach_550m"&&key!="Track_2500_Greybox"&&key!="MountainWhitebox"&&key!="ExitBore")continue;
                root.GetComponentsInChildren(true,renderers);
                if(key=="Bridge_CableStayed"){
                    bridge=renderers.ToArray();
                    cursor=0;
                }else ApplyRange(renderers,0,renderers.Count,ai,key);
                renderers.Clear();slots.Clear();
            }
        }
        MeshRenderer[] bridge;
        int cursor;
        void ApplyRange(IList<MeshRenderer> items,int first,int end,bool ai,string key){
                for(int idx=first;idx<end;idx++){
                    var r=items[idx];if(!r)continue;
                    string part=r.name;
                    if(ai&&part!="body_car"&&part!="logo_car"&&part!="Body")continue;
                    if(key=="Ocean_TunnelCore"&&part!="Ocean_CaveTunnel")continue;
                    if(key=="MountainWhitebox"&&part.IndexOf("Bore")<0&&part.IndexOf("Tunnel")<0)continue;
                    r.GetSharedMaterials(slots);
                    bool changed=false;
                    for(int j=0;j<slots.Count;j++){
                        var m=slots[j];
                        if(!m||!m.shader||m.shader.name!="Universal Render Pipeline/Lit"||m.renderQueue>2500)continue;
                        if(ai&&!m.name.Contains("Paint")&&!m.name.Contains("Livery")&&!m.name.Contains("Chrome"))continue;
                        if(!ai&&part!="ExitBore"&&!m.name.StartsWith("M_BridgeWall")&&!m.name.StartsWith("M_OceanCaveRock")&&
                           !part.Contains("Rail")&&!part.Contains("Guard")&&!part.Contains("Tunnel")&&!part.Contains("Wall"))continue;
                        if(!copies.TryGetValue(m,out var clone)){
                            clone=new Material(solid);
                            clone.CopyPropertiesFromMaterial(m);
                            clone.name=m.name;
                            copies.Add(m,clone);
                        }
                        bindings.Add(new Binding(r,j,m,clone));
                        slots[j]=clone;changed=true;
                    }
                    if(changed)r.SetSharedMaterials(slots);
                }
        }
        void Unbind(Scene scene){
            if(scene.name=="Bridge_Standalone")bridge=null;
            for(int j=bindings.Count-1;j>=0;j--)if(!bindings[j].surface||bindings[j].surface.gameObject.scene==scene)bindings.RemoveAt(j);
            // A streamed scene can reappear with another instance of its materials.
            var stale=new List<Material>();
            foreach(var pair in copies){
                bool used=false;
                foreach(var a in bindings)if(a.after==pair.Value){used=true;break;}
                if(!used){Object.Destroy(pair.Value);stale.Add(pair.Key);}
            }
            foreach(var key in stale)copies.Remove(key);
        }
        public void Release(){
            TrafficShadow(false);
            SceneManager.sceneLoaded-=Bind;
            SceneManager.sceneUnloaded-=Unbind;
            foreach(var a in bindings){
                if(!a.surface)continue;
                a.surface.GetSharedMaterials(slots);
                if(a.slot>=slots.Count||slots[a.slot]!=a.after)continue;
                slots[a.slot]=a.before;a.surface.SetSharedMaterials(slots);
            }
            foreach(var pair in copies)Object.Destroy(pair.Value);
            if(damage)damage.IgnoreDeformMeshes.Remove(filter);
            if(veil){veil.enabled=false;Object.Destroy(veil.gameObject);}
            foreach(var mesh in meshes)if(mesh)Object.Destroy(mesh);
            if(mist)Object.Destroy(mist);
        }
        public void Step(float low,float high,float tunnel,float dusk){
            if(bridge!=null){
                int end=driver&&driver.position.x > -1400?Mathf.Min(cursor+64,bridge.Length):bridge.Length;
                ApplyRange(bridge,cursor,end,false,"Bridge_CableStayed");
                cursor=end;slots.Clear();
                if(end==bridge.Length)bridge=null;
            }
            TrafficShadow(low+high>.001f);
            if(!veil)return;
            int quality=(int)R160Quality.Tier;
            float weather=Mathf.Max(Mathf.Clamp01(dusk)*.51f,tunnel);
            Density=quality<=0?0:Mathf.Clamp01((.71f*low+high)*weather);
            veil.enabled=Density>.003f;
            if(!veil.enabled){Slices=0;return;}
            int index=quality>=2?1:0;
            Slices=index==1?7:4;
            if(!meshes[index])meshes[index]=Build(Slices);
            if(filter.sharedMesh!=meshes[index])filter.sharedMesh=meshes[index];
            mist.SetVector(Dose,new Vector4(Density/Slices,high,0,0));
        }
        static Mesh Build(int count){
            const int sides=12;
            var p=new Vector3[4*sides*count];
            var faces=new int[12*sides*count];
            int v=0,t=0;
            for(int lamp=-1;lamp<=1;lamp+=2)for(int layer=0;layer<count;layer++){
                float radius=(layer+.6f)/count;
                int ring=v;
                for(int j=0;j<sides;j++){
                    float a=j*(2*Mathf.PI/sides);
                    var q=new Vector3(Mathf.Cos(a)*radius,Mathf.Sin(a)*radius,lamp);
                    p[v++]=q;q.z*=2;p[v++]=q;
                    int i=ring+2*j,b=ring+2*((j+1)%sides);
                    faces[t++]=i;faces[t++]=b;faces[t++]=i+1;
                    faces[t++]=b;faces[t++]=b+1;faces[t++]=i+1;
                }
            }
            var result=new Mesh{name="R160 depth-tested shells "+count,vertices=p,triangles=faces};
            result.bounds=new Bounds(new Vector3(0,.7f,24),new Vector3(23,9,54));
            result.UploadMeshData(true);return result;
        }
    }
}
