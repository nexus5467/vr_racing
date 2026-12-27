using System;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace VRRacing.Desktop
{
    // NEW R14.7. Exhibition scenery, authored in the local walking space.
    // There are no changes to global render settings, cameras or race lighting.
    public sealed class R147Hall : MonoBehaviour
    {
        const string RootName="NEW R14.7 | Harbour Gallery";
        Material finish;
        Mesh[] meshes;

        public static void Build(Transform parent)
        {
            if(!parent)throw new ArgumentNullException(nameof(parent));
            if(parent.Find(RootName))return;
            var source=Resources.Load<TextAsset>("R147HallGeometry");
            var shader=Resources.Load<Shader>("R147Hall");
            if(!source||!shader||!shader.isSupported)throw new InvalidDataException("R147 gallery resources");
            var root=new GameObject(RootName){layer=parent.gameObject.layer};
            root.transform.SetParent(parent,false);
            var hall=root.AddComponent<R147Hall>();
            try{
                hall.finish=new Material(shader){name="R147 | Architectural finishes",hideFlags=HideFlags.DontSave};
                hall.Load(source.bytes);
            }
            catch{
                root.SetActive(false);
                Destroy(root);
                throw;
            }
            finally{Resources.UnloadAsset(source);}
        }

        void Load(byte[] data)
        {
            string[] names={"Inlaid stone","Vault and curtain wall","Exhibition lights","Gallery signs","Harbour","Sky","Palms"};
            using(var file=new BinaryReader(new MemoryStream(data,false))){
                if(file.ReadUInt32()!=0x37345845)throw new InvalidDataException("R147 gallery signature");
                int count=file.ReadInt32(),faces=0;
                if(count<1||count>32)throw new InvalidDataException("R147 gallery sections");
                meshes=new Mesh[count];
                for(int k=0;k<count;k++){
                    int n=file.ReadInt32(),m=file.ReadInt32();
                    if(n<3||n>65535||m<3||m>400000||m%3!=0)throw new InvalidDataException("R147 gallery counts");
                    var p=new Vector3[n];var normal=new Vector3[n];var material=new Vector2[n];
                    for(int j=0;j<n;j++){
                        p[j]=new Vector3(file.ReadSingle(),file.ReadSingle(),file.ReadSingle());
                        normal[j]=new Vector3(file.ReadSingle(),file.ReadSingle(),file.ReadSingle());
                        material[j]=new Vector2(file.ReadSingle(),0);
                    }
                    var indices=new int[m];
                    for(int j=0;j<m;j++)indices[j]=file.ReadUInt16();
                    var label=k<names.Length?names[k]:"Gallery extension";
                    var mesh=meshes[k]=new Mesh{name=label};
                    mesh.vertices=p;mesh.normals=normal;mesh.uv=material;mesh.triangles=indices;
                    mesh.UploadMeshData(true);
                    var item=new GameObject(label){layer=gameObject.layer};
                    item.transform.SetParent(transform,false);
                    item.AddComponent<MeshFilter>().sharedMesh=mesh;
                    var r=item.AddComponent<MeshRenderer>();
                    r.sharedMaterial=finish;
                    r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
                    r.lightProbeUsage=LightProbeUsage.Off;r.reflectionProbeUsage=ReflectionProbeUsage.Off;
                    r.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
                    faces+=m/3;
                }
                if(file.BaseStream.Position!=data.Length)throw new InvalidDataException("R147 gallery length");
                Debug.Log($"R147 gallery sections={count} faces={faces}");
            }
        }

        // Resolve the actual gallery pigment once, then update only on
        // workshop colour changes (including cancellation of a preview).
        static readonly int LayerId=Shader.PropertyToID("_R155Layer");
        static readonly int PigmentId=Shader.PropertyToID("_R155Pigment");
        static readonly int DyesId=Shader.PropertyToID("_R165Dyes");
        readonly Vector4[] dyes=new Vector4[12];
        readonly Material[] bodies=new Material[12];
        readonly int[] lastChoice=new int[12];
        R155Garage garage;
        internal Vector4 DisplayTint(int i)=>dyes[i];
        public int ReflectedCars {get;private set;}
        public int DyeRevisions {get;private set;}
        void Start(){
            garage=GetComponentInParent<R155Garage>();
            if(!garage||!finish)return;
            var parts=new System.Collections.Generic.List<MeshRenderer>();
            var mats=new System.Collections.Generic.List<Material>();
            for(int i=0;i<bodies.Length;i++){
                lastChoice[i]=-1;
                var coat=garage.Coats[i];
                if(!coat)continue;
                coat.GetComponentsInChildren(true,parts);
                foreach(var renderer in parts){
                    renderer.GetSharedMaterials(mats);
                    foreach(var m in mats){
                        if(!m||!m.HasProperty(LayerId)||m.GetFloat(LayerId)<.5f)continue;
                        bodies[i]=m;ReflectedCars++;break;
                    }
                    if(bodies[i])break;
                }
            }
            LateUpdate();
        }
        void LateUpdate(){
            if(!garage||!finish)return;
            bool dirty=false;
            for(int i=0;i<bodies.Length;i++){
                var coat=garage.Coats[i];
                if(!coat||lastChoice[i]==coat.Index)continue;
                var body=bodies[i];
                Vector4 value=body?body.GetVector(PigmentId):Vector4.zero;
                if(value.w<=0){
                    // Texture-atlas cars carry neutral material tints. Use the
                    // average colour of the original doors for their broad return.
                    if(i==9)value=new Vector4(.51f,.54f,.59f,1);
                    else if(i==10)value=new Vector4(.018f,.153f,.66f,1);
                    else if(i==11)value=new Vector4(.29f,.023f,.026f,1);
                    else if(i==5)value=new Vector4(.062f,.19f,.68f,1);
                    else value=body?(Vector4)body.GetColor("_Tint"):new Vector4(.11f,.14f,.17f,1);
                }
                value.w=1;
                dyes[i]=value;lastChoice[i]=coat.Index;dirty=true;
            }
            if(dirty){finish.SetVectorArray(DyesId,dyes);DyeRevisions++;}
        }

        void OnDestroy()
        {
            if(meshes!=null)foreach(var mesh in meshes)if(mesh)Destroy(mesh);
            if(finish)Destroy(finish);
        }
    }
}
