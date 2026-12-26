using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using UnityEngine;
using UnityEngine.Rendering;

namespace VRRacing.Desktop
{
    public sealed class R152Front : MonoBehaviour
    {
        readonly List<Object> owned = new List<Object>();
        public void Setup(R147Catalogue book, Transform eye)
        {
            var source = Resources.Load<TextAsset>("R152FrontOptics");
            var shader = Resources.Load<Shader>("R152Front");
            if (!source || !shader) { Debug.LogWarning("R152 missing headlamp resources"); return; }
            var finish = new Material(shader) { name = "Cut reflectors and projector glass" };
            owned.Add(finish);
            using (var stream = new DeflateStream(new MemoryStream(source.bytes, false), CompressionMode.Decompress))
            using (var reader = new BinaryReader(stream))
            {
                int count = reader.ReadInt32();
                for (int i = 0; i < count && i < book.cars.Length; i++)
                {
                    int n = reader.ReadInt32(), m = reader.ReadInt32();
                    var p = new Vector3[n];
                    var uv = new Vector4[n];
                    var indices = new int[m];
                    for (int j = 0; j < n; j++)
                    {
                        p[j] = new Vector3(reader.ReadInt16(), reader.ReadInt16(), reader.ReadInt16()) * .0001f;
                        uv[j] = new Vector4(reader.ReadSByte()/127f, reader.ReadSByte()/127f, reader.ReadByte(), i);
                    }
                    for (int j = 0; j < m; j++) indices[j] = reader.ReadUInt16();
                    var mesh = new Mesh { name = "R152 front optics " + i, vertices = p };
                    mesh.SetUVs(0, uv);
                    mesh.triangles = indices;
                    mesh.RecalculateNormals();
                    mesh.UploadMeshData(i!=R154Rally.Slot);
                    owned.Add(mesh);
                    var go = new GameObject(mesh.name);
                    go.transform.SetParent(book.cars[i].root, false);
                    go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var r = go.AddComponent<MeshRenderer>();
                    r.sharedMaterial = finish;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    r.lightProbeUsage = LightProbeUsage.Off;
                    r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                    if(i==R154Rally.Slot)R154Rally.Fit(book.cars[i].root,r);
                }
            }
            Resources.UnloadAsset(source);
        }
        void OnDestroy() { foreach (var item in owned) if (item) Destroy(item); }
    }
}
