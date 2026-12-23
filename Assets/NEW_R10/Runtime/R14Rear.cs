using System;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace VRRacing.Desktop
{
    // Separate bounds let the engine cull the rear trim independently of the dashboard.
    [DefaultExecutionOrder(1942)]
    public sealed class R14Rear : MonoBehaviour
    {
        byte[] data;
        readonly long[] offsets=new long[20];
        Mesh mesh;
        MeshRenderer part;
        XrViewDirector director;
        bool[] replaced;
        int slot;
        public int Removed {get;private set;}
        public bool Visible => part && part.enabled;
        public bool Fits(int vertices) => replaced != null && replaced.Length==vertices;

        void Awake()
        {
            var asset=Resources.Load<TextAsset>("R14Rear");
            if(!asset)return;
            data=asset.bytes;
            Resources.UnloadAsset(asset);
            using(var b=new BinaryReader(new MemoryStream(data,false))){
                if(b.ReadUInt32()!=0x31414552)throw new InvalidDataException("R14 rear header");
                for(int i=0;i<20;i++){
                    offsets[i]=b.BaseStream.Position;
                    int count=b.ReadInt32(), length=b.ReadInt32(), source=b.ReadInt32();
                    b.ReadInt32();
                    int spans=b.ReadInt32();
                    if(count<0 || count>65535 || length<0 || length>400000 || length%3!=0 ||
                       source<0 || source>200000 || spans<0 || spans>128)
                        throw new InvalidDataException("R14 rear counts");
                    b.BaseStream.Seek(8L*spans+17L*count+2L*length,SeekOrigin.Current);
                }
                if(b.BaseStream.Position!=data.Length)throw new InvalidDataException("R14 rear length");
            }
        }

        public bool HideSeat(int subset,int a,int b,int c)
        {
            if(replaced==null || (subset!=slot && subset!=slot+1))return false;
            if(!replaced[a] || !replaced[b] || !replaced[c])return false;
            Removed++;
            return true;
        }

        public void Fit(Transform car,XrViewDirector view,int id,Material finish)
        {
            Clear();
            director=view;
            if(data==null || !finish)return;
            using(var b=new BinaryReader(new MemoryStream(data,false))){
                b.BaseStream.Position=offsets[id];
                int n=b.ReadInt32(),length=b.ReadInt32(),source=b.ReadInt32();
                slot=b.ReadInt32();
                int spans=b.ReadInt32();
                if(n==0)return;
                if(spans>0)replaced=new bool[source];
                for(int j=0;j<spans;j++){
                    int first=b.ReadInt32(),last=b.ReadInt32();
                    if(first<0 || last>=source || last<first)throw new InvalidDataException("R14 bench range");
                    for(int k=first;k<=last;k++)replaced[k]=true;
                }
                var p=new Vector3[n];var normal=new Vector3[n];var uv=new Vector2[n];
                for(int j=0;j<n;j++){
                    p[j]=new Vector3(b.ReadSingle(),b.ReadSingle(),b.ReadSingle());
                    normal[j]=new Vector3(b.ReadSByte(),b.ReadSByte(),b.ReadSByte())*(1f/127f);
                    uv[j]=new Vector2(b.ReadByte(),b.ReadByte()/256f);
                }
                var indices=new int[length];
                for(int j=0;j<length;j++)indices[j]=b.ReadUInt16();
                mesh=new Mesh{name="R14 rear furnishings",vertices=p,normals=normal,uv=uv,triangles=indices};
                mesh.UploadMeshData(true);
                var obj=new GameObject(mesh.name){layer=car.gameObject.layer};
                obj.transform.SetParent(car,false);
                obj.AddComponent<MeshFilter>().sharedMesh=mesh;
                part=obj.AddComponent<MeshRenderer>();
                part.sharedMaterial=finish;
                part.shadowCastingMode=ShadowCastingMode.Off;part.receiveShadows=false;
                part.lightProbeUsage=LightProbeUsage.Off;part.reflectionProbeUsage=ReflectionProbeUsage.Off;
                Debug.Log($"R14 rear {id} triangles={length/3} base={source}");
            }
            LateUpdate();
        }

        void LateUpdate()
        {
            if(part)part.enabled=director && (director.DesktopCockpit||director.XrActive);
        }

        void Clear()
        {
            if(part){part.enabled=false;Destroy(part.gameObject);}
            if(mesh)Destroy(mesh);
            mesh=null;part=null;replaced=null;Removed=0;
        }

        void OnDestroy() => Clear();
    }
}
