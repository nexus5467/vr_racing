using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace VRRacing.Desktop
{
    // The caller caches the handed pairs and owns their lifetime. The compact
    // source contains only right-hand geometry, indexed independently per part.
    public static class R155Rim
    {
        const int Styles=12;
        static byte[] source,reduced;
        [StructLayout(LayoutKind.Sequential)]
        struct Vertex
        {
            public Vector3 p,normal;
            public Color32 finish;
            public Vector2 surface;
        }
        static readonly VertexAttributeDescriptor[] Layout={
            new VertexAttributeDescriptor(VertexAttribute.Position,VertexAttributeFormat.Float32,3),
            new VertexAttributeDescriptor(VertexAttribute.Normal,VertexAttributeFormat.Float32,3),
            new VertexAttributeDescriptor(VertexAttribute.Color,VertexAttributeFormat.UNorm8,4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord0,VertexAttributeFormat.Float32,2)
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ReleaseSource(){source=reduced=null;}

        public static Mesh Load(int style,bool left,bool caliper,int level=0)
        {
            if((uint)style>=Styles)throw new System.ArgumentOutOfRangeException(nameof(style));
            if(caliper)level=0;
            var bytes=level==0?source:reduced;
            if(bytes==null){
                string key=level==0?"R155RimData":"R174Rims";
                var data=Resources.Load<TextAsset>(key);
                if(!data)throw new FileNotFoundException(key);
                bytes=data.bytes;
                Resources.UnloadAsset(data);
                if(level==0)source=bytes;else reduced=bytes;
            }
            using(var reader=new BinaryReader(new MemoryStream(bytes,false))){
                uint header=level==0?0x35353152u:0x34373152u;
                if(reader.ReadUInt32()!=header)throw new InvalidDataException("R155 wheel header");
                int id=level==0?2*style+(caliper?1:0):Styles*(level-1)+style;
                reader.BaseStream.Position=4+4*id;
                int start=reader.ReadInt32(),end=reader.ReadInt32();
                if(start<104||end>bytes.Length||end-start<8)throw new InvalidDataException("R155 wheel offset");
                reader.BaseStream.Position=start;
                int n=reader.ReadInt32(),m=reader.ReadInt32();
                if(n<3||n>20000||m<3||m>30000||m%3!=0||end-start!=8+15*n+2*m)
                    throw new InvalidDataException("R155 wheel record");
                var buffers=Mesh.AllocateWritableMeshData(1);
                bool applied=false;
                try{
                    var data=buffers[0];
                    data.SetVertexBufferParams(n,Layout);
                    data.SetIndexBufferParams(m,IndexFormat.UInt16);
                    var verts=data.GetVertexData<Vertex>();
                    float hand=left?-1:1;
                    for(int j=0;j<n;j++){
                        verts[j]=new Vertex{
                            p=new Vector3(hand*reader.ReadInt16(),reader.ReadInt16(),reader.ReadInt16())*.00001f,
                            normal=new Vector3(hand*reader.ReadSByte(),reader.ReadSByte(),reader.ReadSByte())/127f,
                            finish=new Color32(reader.ReadByte(),reader.ReadByte(),reader.ReadByte(),reader.ReadByte()),
                            surface=new Vector2(reader.ReadByte(),reader.ReadByte()/255f)
                        };
                    }
                    var indices=data.GetIndexData<ushort>();
                    for(int j=0;j<m;j++){
                        var index=reader.ReadUInt16();
                        if(index>=n)throw new InvalidDataException("R155 wheel triangle");
                        indices[left?m-1-j:j]=index;
                    }
                    data.subMeshCount=1;
                    data.SetSubMesh(0,new SubMeshDescriptor(0,m,MeshTopology.Triangles));
                    var result=new Mesh{name="R155 "+style+(caliper?" fixed caliper":" rim and rotor")+(left?" L":" R")+(level==0?"":" LOD "+level)};
                    Mesh.ApplyAndDisposeWritableMeshData(buffers,result);
                    applied=true;
                    result.RecalculateBounds();
                    result.UploadMeshData(true);
                    return result;
                }finally{
                    if(!applied)buffers.Dispose();
                }
            }
        }
    }
}
