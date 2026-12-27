// NEW R14.34. Offline fitted 812 body panels. R10Kit remains the fallback.
// The caller owns the returned mesh. No shared prefab or collider is edited.
using System;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace VRRacing.Desktop
{
    public static class R174Body
    {
        public const string StudioKey="R174Studio";
        public const string DriverKey="R174Driver";
        static readonly VertexAttributeDescriptor[] Layout={
            new VertexAttributeDescriptor(VertexAttribute.Position,VertexAttributeFormat.Float32,3),
            new VertexAttributeDescriptor(VertexAttribute.Normal,VertexAttributeFormat.Float32,3),
            // The kit's second component was zero. A one-component input
            // expands to (x,0) in the enamel / showroom pass.
            new VertexAttributeDescriptor(VertexAttribute.TexCoord0,VertexAttributeFormat.Float32,1)
        };

        public static Mesh Load(bool studio,string meshName)
        {
            if(!SystemInfo.supports32bitsIndexBuffer||!BitConverter.IsLittleEndian)return null;
            var key=studio?StudioKey:DriverKey;
            var asset=Resources.Load<TextAsset>(key);
            if(!asset)return null;
            Mesh mesh=null;
            try
            {
                // Both buffers start at four-byte-aligned offsets. Upload the
                // original packed words without allocating a second byte[].
                var data=asset.GetData<int>();
                if(data.Length<2)throw new InvalidDataException(key);
                int nv=data[0],ni=data[1];
                if(nv<65536||nv>110000||ni<354552||ni>622800||ni%3!=0||
                   data.Length!=2+nv*7+ni)throw new InvalidDataException(key+" layout");
                int firstIndex=2+nv*7;
                mesh=new Mesh{name=meshName};
                mesh.SetVertexBufferParams(nv,Layout);
                mesh.SetVertexBufferData(data,2,0,nv*7);
                mesh.SetIndexBufferParams(ni,IndexFormat.UInt32);
                mesh.SetIndexBufferData(data,firstIndex,0,ni);
                mesh.subMeshCount=1;
                mesh.SetSubMesh(0,new SubMeshDescriptor(0,ni,MeshTopology.Triangles));
                mesh.RecalculateBounds();
                mesh.UploadMeshData(true);
                Debug.Log("R174 812 "+key+" vertices="+nv+" triangles="+ni/3);
                return mesh;
            }
            catch(Exception e)
            {
                if(mesh)UnityEngine.Object.Destroy(mesh);
                Debug.LogWarning("R174 keeping R10Kit "+key+": "+e.Message);
                return null;
            }
            finally { Resources.UnloadAsset(asset); }
        }
    }
}
