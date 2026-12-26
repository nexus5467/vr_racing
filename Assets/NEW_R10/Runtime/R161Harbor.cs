using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using VRRacing.Finale;

namespace VRRacing.Desktop
{
    // All positions are in the R08Passage frame. The route's original sky,
    // finish landmark and trigger volumes are untouched.
    [DefaultExecutionOrder(1911),DisallowMultipleComponent]
    public sealed class R161Harbor:MonoBehaviour
    {
        public int MeshCount{get;private set;}
        public int Triangles{get;private set;}
        public int Visible{get;private set;}
        public int VisibleTriangles{get;private set;}
        Material material;
        readonly Mesh[] geo=new Mesh[3];
        readonly MeshRenderer[] parts=new MeshRenderer[3];
        readonly int[] counts=new int[3];
        R08Passage passage;
        XrViewDirector viewer;
        public static R161Harbor Fit(Transform frame)
        {
            if(!frame)return null;
            var old=frame.GetComponent<R161Harbor>();
            if(old)return old;
            var h=frame.gameObject.AddComponent<R161Harbor>();
            h.Prepare();
            return h;
        }
        void Prepare()
        {
            passage=GetComponent<R08Passage>();
            viewer=FindObjectOfType<XrViewDirector>();
            var shader=Resources.Load<Shader>("R161Harbor");
            var asset=Resources.Load<TextAsset>("R161Cliffs");
            if(!shader||!shader.isSupported||!asset){
                if(asset)Resources.UnloadAsset(asset);
                Debug.LogWarning("R161 harbor resource unavailable");
                enabled=false;
                return;
            }
            material=new Material(shader){name="R161 night harbour"};
            try{
                using(var b=new BinaryReader(new MemoryStream(asset.bytes,false))){
                    for(int i=0;i<parts.Length;i++){
                        var m=R10Fleet.Decode(b,"R161 cliff district "+i);
                        geo[i]=m;
                        var go=new GameObject(m.name){layer=gameObject.layer};
                        go.transform.SetParent(transform,false);
                        go.AddComponent<MeshFilter>().sharedMesh=m;
                        var mr=parts[i]=go.AddComponent<MeshRenderer>();
                        mr.enabled=false;mr.sharedMaterial=material;
                        mr.shadowCastingMode=ShadowCastingMode.Off;
                        mr.receiveShadows=false;
                        mr.lightProbeUsage=LightProbeUsage.Off;
                        mr.reflectionProbeUsage=ReflectionProbeUsage.Off;
                        MeshCount++;
                        counts[i]=(int)m.GetIndexCount(0)/3;Triangles+=counts[i];
                    }
                    if(b.BaseStream.Position!=b.BaseStream.Length)throw new InvalidDataException("R161 harbour trailing data");
                }
            }finally{Resources.UnloadAsset(asset);}
            Debug.Log($"R161 harbour ready groups={MeshCount} triangles={Triangles}");
        }
        void LateUpdate()
        {
            int tier=R160Quality.Tier;
            var cam=viewer?viewer.ActiveCamera:null;
            Transform eye=passage&&passage.listenerOverride?passage.listenerOverride:cam?cam.transform:null;
            bool live=eye&&(!passage||passage.Inside);
            float distance=live?Mathf.Abs(transform.InverseTransformPoint(eye.position).z-3115):3000;
            Visible=0;VisibleTriangles=0;
            for(int k=0;k<parts.Length;k++){
                var r=parts[k];if(!r)continue;
                float range=k==0?(tier==0?1280:2010):k==1?555:222;
                bool on=live&&tier>=k&&distance<range+(r.enabled?40:0);
                if(r.enabled!=on)r.enabled=on;
                if(on){Visible++;VisibleTriangles+=counts[k];}
            }
        }
        void OnDisable(){
            foreach(var part in parts)if(part)part.enabled=false;
            Visible=VisibleTriangles=0;
        }
        void OnDestroy(){
            foreach(var part in parts)if(part)Destroy(part.gameObject);
            foreach(var m in geo)if(m)Destroy(m);
            if(material)Destroy(material);
        }
    }
}
