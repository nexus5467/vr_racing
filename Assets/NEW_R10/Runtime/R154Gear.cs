using UnityEngine;
using UnityEngine.Rendering;
using System.Collections.Generic;
using System.IO;

namespace VRRacing.Desktop
{
    // One pair of handed wheels shared by both axles. Keep the stock transforms,
    // WheelCollider assembly and R08 rig in charge of suspension, steer and spin.
    public sealed class R154Gear : MonoBehaviour
    {
        public MeshRenderer Guards {get; private set;}
        public readonly List<MeshRenderer> Wheels=new List<MeshRenderer>(4);
        Mesh left,right,arches;
        Material finish;

        static Mesh Read(BinaryReader b,string label,bool flip=false){
            int n=b.ReadInt32(),m=b.ReadInt32();
            if(n<3||n>12000||m<3||m>60000||m%3!=0)throw new InvalidDataException(label);
            var p=new Vector3[n];var normals=new Vector3[n];var c=new Color32[n];var uv=new Vector2[n];
            for(int i=0;i<n;i++){
                p[i]=new Vector3(b.ReadSingle(),b.ReadSingle(),b.ReadSingle());
                normals[i]=new Vector3(b.ReadSByte(),b.ReadSByte(),b.ReadSByte())/127f;
                if(flip){p[i].x=-p[i].x;normals[i].x=-normals[i].x;}
                c[i]=new Color32(b.ReadByte(),b.ReadByte(),b.ReadByte(),b.ReadByte());
                uv[i]=new Vector2(b.ReadByte(),b.ReadByte()/255f);
            }
            var tri=new int[m];
            for(int i=0;i<m;i++)tri[i]=b.ReadUInt16();
            if(flip)System.Array.Reverse(tri);
            var mesh=new Mesh{name=label,vertices=p,normals=normals,colors32=c,uv=uv,triangles=tri};
            mesh.UploadMeshData(true);return mesh;
        }

        public static void Fit(Transform root,List<Renderer> exterior){
            if(root.TryGetComponent<R154Gear>(out var existing)){
                existing.Register(exterior);return;
            }
            var shader=Resources.Load<Shader>("R154Gear");
            var source=Resources.Load<TextAsset>("R154GearData");
            if(!shader||!source)return;
            var node=root.gameObject.AddComponent<R154Gear>();
            Transform shell=null;
            foreach(var f in root.GetComponentsInChildren<MeshFilter>()){
                if(!f.sharedMesh)continue;
                if(f.name=="Body"&&f.sharedMesh.vertexCount==90848)shell=f.transform;
                if(f.name.StartsWith("Wheel_")&&f.sharedMesh.vertexCount==9201&&
                   f.TryGetComponent<MeshRenderer>(out var r)&&r.enabled)node.Wheels.Add(r);
            }
            if(!shell||node.Wheels.Count!=4){Debug.LogWarning("R154 unexpected rally wheel layout");Destroy(node);return;}
            var replacement=Resources.Load<Shader>("R155Rim");
            bool guardsOnly=replacement&&replacement.isSupported;
            using(var s=new BinaryReader(new MemoryStream(source.bytes,false))){
                if(s.ReadUInt32()!=0x34315247)throw new InvalidDataException("R154 gear");
                if(guardsOnly){
                    int n=s.ReadInt32(),m=s.ReadInt32();
                    s.BaseStream.Position+=n*21L+m*2L;
                }else{
                    node.left=Read(s,"R154 left",true);
                    s.BaseStream.Position=4;
                    node.right=Read(s,"R154 right");
                }
                node.arches=Read(s,"R154 arc guards");
            }
            Resources.UnloadAsset(source);
            node.finish=new Material(shader){name="R154 powder coat"};
            node.finish.SetFloat("_Gallery",exterior==null?1:0);
            if(!guardsOnly)foreach(var wheel in node.Wheels){
                wheel.GetComponent<MeshFilter>().sharedMesh=wheel.name.EndsWith("L")?node.left:node.right;
                // Assign exactly one slot even when the donor had four.
                wheel.sharedMaterials=new[]{node.finish};
            }
            var g=new GameObject("R154 clipped arches and flaps"){layer=shell.gameObject.layer};
            g.transform.SetParent(shell,false);
            g.AddComponent<MeshFilter>().sharedMesh=node.arches;
            var mr=node.Guards=g.AddComponent<MeshRenderer>();
            mr.shadowCastingMode=ShadowCastingMode.Off;mr.receiveShadows=false;
            mr.reflectionProbeUsage=ReflectionProbeUsage.Off;mr.lightProbeUsage=LightProbeUsage.Off;
            mr.sharedMaterial=node.finish;
            node.Register(exterior);
            Debug.Log(guardsOnly?"R155 rally guards fitted":"R154 gear fitted wheels="+node.Wheels.Count+" meshes=3 slots=5");
        }
        void Register(List<Renderer> exterior){
            if(exterior==null)return;
            if(Guards&&!exterior.Contains(Guards))exterior.Add(Guards);
            if(left)foreach(var r in Wheels)if(r&&!exterior.Contains(r))exterior.Add(r);
        }
        void OnDestroy(){
            if(finish)Destroy(finish);
            if(left)Destroy(left);
            if(right)Destroy(right);
            if(arches)Destroy(arches);
        }
    }
}
