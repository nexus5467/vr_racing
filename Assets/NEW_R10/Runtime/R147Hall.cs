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

        void OnDestroy()
        {
            if(meshes!=null)foreach(var mesh in meshes)if(mesh)Destroy(mesh);
            if(finish)Destroy(finish);
        }
    }
}
