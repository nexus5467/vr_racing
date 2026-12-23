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
        Material shader,harbourMaterial;
        R08Passage port;
        R08LightField sky;
        bool originalEconomy;
        XrViewDirector cameras;
        public int Visible{get;private set;}
        void Start(){
            port=FindObjectOfType<R08Passage>();cameras=FindObjectOfType<XrViewDirector>();
            shader=new Material(Resources.Load<Shader>("R10Street"));
            harbourMaterial=new Material(shader);
            harbourMaterial.SetFloat("_R11Harbour",1);
            var mountainRoot=GameObject.Find("MountainWhitebox");
            var peak=mountainRoot?mountainRoot.transform.Find("Mountain"):null;
            var peakRenderer=peak?peak.GetComponent<MeshRenderer>():null;
            Material strata=peakRenderer?peakRenderer.sharedMaterial:null;
            if(strata&&(!strata.shader||strata.shader.name!="VRRacing/NewR08/Highland"))strata=null;
            var src=Resources.Load<TextAsset>("R10Places");
            using(var stream=new BinaryReader(new MemoryStream(src.bytes))){
                while(stream.BaseStream.Position<stream.BaseStream.Length){
                    int kind=stream.ReadInt32();
                    var mesh=R10Fleet.Decode(stream,"R11 Streetscape "+kind);
                    meshes.Add(mesh);
                    var g=new GameObject(mesh.name);var t=g.transform;t.SetParent(transform,false);
                    g.AddComponent<MeshFilter>().sharedMesh=mesh;
                    var mr=g.AddComponent<MeshRenderer>();
                    mr.sharedMaterial=kind==2||kind==3 ? harbourMaterial : (kind==4||kind==6)&&strata ? strata : shader;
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
            if(inside&&!sky){sky=port.GetComponentInChildren<R08LightField>(true);if(sky)originalEconomy=sky.economy;}
            bool low=R10Fleet.Instance&&!cameras.XrActive&&R10Fleet.Instance.Mode==0;
            if(sky)sky.economy=originalEconomy||low;
            var pos=cameras.ActiveCamera.transform.position;
            if(inside&&cabin&&rail){
                // A shuttle decelerates into both platforms, holds, then departs on the same cable.
                float phase=Mathf.PingPong(Time.time*.064f+.62f,1f);
                float t=Mathf.SmoothStep(-1,1,Mathf.InverseLerp(.052f,.948f,phase));
                var anchor=port.transform;
                rail.SetPositionAndRotation(anchor.TransformPoint(new Vector3(529.53f,161,3644)),anchor.rotation);
                cabin.SetPositionAndRotation(anchor.TransformPoint(new Vector3(529.53f+326*t,157.21f,3644)),anchor.rotation);
            }

            Visible=0;
            foreach(var b in blocks){
                float far=b.kind==8?930:b.kind==5?181:b.kind==6?298:b.kind==7?234:b.kind==0?212:520;
                float range=b.reach+far*(low?.72f:1)+(b.kind>=5&&b.render.enabled?16:0);
                bool harbour=b.kind==2||b.kind==3;
                bool show=harbour?inside:(!inside&&(pos-b.center).sqrMagnitude<range*range);
                if(b.render.enabled!=show)b.render.enabled=show;
                if(show)Visible++;
            }
        }
        void OnDestroy()
        {
            if(sky)sky.economy=originalEconomy;
            foreach(var m in meshes)if(m)Destroy(m);
            if(shader)Destroy(shader);
            if(harbourMaterial)Destroy(harbourMaterial);
        }
    }
}
