using UnityEngine;
using UnityEngine.Rendering;
using System.IO;
using System.IO.Compression;
using System.Collections.Generic;

namespace VRRacing.Desktop
{
    // Display-only PG86 parts. The racing prefab continues to use R12Coach.
    public sealed class R149PG : MonoBehaviour
    {
        readonly List<MeshRenderer> panels=new List<MeshRenderer>(4);
        readonly List<Mesh> meshes=new List<Mesh>(4);
        Renderer wheel;
        Transform eye,body;
        Material finish;
        bool close,previous;
        public void Setup(R147Catalogue book, Transform camera){
            eye=camera;
            foreach(var entry in book.cars)if(entry.prefab=="PG86_Drift"){
                body=entry.root.GetChild(0);
                foreach(var r in body.GetComponentsInChildren<MeshRenderer>())
                    if(r.name=="Steer_Wheel"){wheel=r;previous=wheel.forceRenderingOff;break;}
                break;
            }
            if(!wheel||!eye)enabled=false;
        }
        void Load(){
            var kit=Resources.Load<TextAsset>("R149PG");
            finish=new Material(Resources.Load<Shader>("R147Finish")){name="PG86 gallery trim"};
            finish.SetColor("_Tint",Color.white);
            finish.SetVector("_Pack",new Vector4(.14f,.03f,0,7));
            using(var packed=new MemoryStream(kit.bytes,false))
            using(var stream=new DeflateStream(packed,CompressionMode.Decompress))
            using(var raw=new MemoryStream()){
                stream.CopyTo(raw);raw.Position=0;
                using(var read=new BinaryReader(raw)){
                    for(int k=0;k<4;k++){
                        int n=read.ReadInt32(),count=read.ReadInt32();
                        if(n<3||n>65535||count<3||count>300000||count%3!=0)throw new InvalidDataException("PG86 kit");
                        var v=new Vector3[n];var normal=new Vector3[n];var uv=new Vector2[n];
                        for(int i=0;i<n;i++){
                            v[i]=new Vector3(read.ReadSingle(),read.ReadSingle(),read.ReadSingle());
                            normal[i]=new Vector3(read.ReadSByte(),read.ReadSByte(),read.ReadSByte())/127;
                            uv[i]=new Vector2(read.ReadByte(),read.ReadByte()/256f);read.ReadByte();
                        }
                        var indices=new int[count];
                        for(int i=0;i<count;i++)indices[i]=read.ReadUInt16();
                        var mesh=new Mesh{vertices=v,normals=normal,uv=uv,triangles=indices};
                        mesh.UploadMeshData(true);meshes.Add(mesh);
                        var go=new GameObject(k==1?"PG86_Door_F_R trim":"PG86 cabin "+k);
                        go.transform.SetParent(k==2?wheel.transform:body,false);
                        go.AddComponent<MeshFilter>().sharedMesh=mesh;
                        var mr=go.AddComponent<MeshRenderer>();mr.sharedMaterial=finish;
                        mr.shadowCastingMode=ShadowCastingMode.Off;mr.receiveShadows=false;
                        mr.lightProbeUsage=LightProbeUsage.Off;mr.reflectionProbeUsage=ReflectionProbeUsage.Off;
                        panels.Add(mr);
                    }
                }
            }
            Resources.UnloadAsset(kit);
            Debug.Log("R149 PG86 display ready");
        }
        void LateUpdate(){
            if(!eye)return;
            float range=R174Detail.GalleryXR?(close?5.8f:4.7f):(close?8f:6.7f);
            bool show=R174Detail.ExhibitLevel(9)==0||(eye.position-body.position).sqrMagnitude<range*range;
            if(show==close)return;
            close=show;
            if(show&&!finish)Load();
            wheel.forceRenderingOff=previous||show;
            foreach(var mr in panels)if(mr)mr.enabled=show;
        }
        void OnDestroy(){
            if(wheel)wheel.forceRenderingOff=previous;
            if(finish)Destroy(finish);
            foreach(var m in meshes)if(m)Destroy(m);
        }
    }
}
