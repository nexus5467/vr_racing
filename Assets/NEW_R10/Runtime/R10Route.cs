using UnityEngine;
using UnityEngine.Rendering;
using System.Collections.Generic;
using System.IO;
using VRRacing.Finale;

namespace VRRacing.Desktop
{
    [DefaultExecutionOrder(1930)]
    public sealed class R10Route:MonoBehaviour
    {
        class Block{
            public int kind;
            public MeshRenderer render;
            public Vector3 center;
            public float reach;
        }
        readonly List<Block> blocks=new List<Block>();
        readonly List<Mesh> meshes=new List<Mesh>();
        Transform cabin,rail;
        Material shader;
        R08Passage port;
        XrViewDirector cameras;
        public int Visible{get;private set;}
        void Start(){
            port=FindObjectOfType<R08Passage>();cameras=FindObjectOfType<XrViewDirector>();
            shader=new Material(Resources.Load<Shader>("R10Street"));
            var src=Resources.Load<TextAsset>("R10Places");
            using(var stream=new BinaryReader(new MemoryStream(src.bytes))){
                while(stream.BaseStream.Position<stream.BaseStream.Length){
                    int kind=stream.ReadInt32();
                    var mesh=R10Fleet.Decode(stream,"R10 Streetscape "+kind);
                    meshes.Add(mesh);
                    var g=new GameObject(mesh.name);var t=g.transform;t.SetParent(transform,false);
                    g.AddComponent<MeshFilter>().sharedMesh=mesh;
                    var mr=g.AddComponent<MeshRenderer>();mr.sharedMaterial=shader;
                    mr.shadowCastingMode=ShadowCastingMode.Off;
                    mr.lightProbeUsage=LightProbeUsage.Off;mr.reflectionProbeUsage=ReflectionProbeUsage.Off;
                    mr.enabled=false;
                    if(kind==2)cabin=t;
                    if(kind==3)rail=t;
                    blocks.Add(new Block{kind=kind,render=mr,center=mesh.bounds.center,reach=mesh.bounds.extents.magnitude});
                }
            }
            Resources.UnloadAsset(src);
            Debug.Log("R10 street groups "+blocks.Count);
        }
        void LateUpdate(){
            if(!cameras||!cameras.ActiveCamera)return;
            bool inside=port&&port.Inside;
            var pos=cameras.ActiveCamera.transform.position;
            if(inside&&cabin&&rail){
                float t=Mathf.Sin(Time.time*.106f);
                var anchor=port.transform;
                rail.SetPositionAndRotation(anchor.TransformPoint(new Vector3(529.53f,161,3644)),anchor.rotation);
                cabin.SetPositionAndRotation(anchor.TransformPoint(new Vector3(529.53f+326*t,157.21f,3644)),anchor.rotation);
            }
            bool low=R10Fleet.Instance&&R10Fleet.Instance.Mode==0;
            Visible=0;
            foreach(var b in blocks){
                float range=b.reach+(b.kind==0?198:497)*(low?.72f:1);
                bool show=b.kind>1?inside:(!inside&&(pos-b.center).sqrMagnitude<range*range);
                if(b.render.enabled!=show)b.render.enabled=show;
                if(show)Visible++;
            }
        }
        void OnDestroy(){foreach(var m in meshes)if(m)Destroy(m);if(shader)Destroy(shader);}
    }
}
