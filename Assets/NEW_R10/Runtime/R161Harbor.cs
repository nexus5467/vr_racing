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
        // One shared upload per visible frame. Cabin centres are in the
        // R08Passage frame and use the same displacements as the vertices.
        public Vector3 CabinA {get;private set;}
        public Vector3 CabinB {get;private set;}
        public Vector3 Cargo {get;private set;}
        public float RoutePhase {get;private set;}
        public float HoistHeight {get;private set;}
        public int MovingParts=>Visible>0?3:0;
        static readonly int Travel=Shader.PropertyToID("_R162Travel");
        public int MistTriangles{get;private set;}
        public bool MistVisible=>veilPart&&veilPart.enabled;
        public int TotalVisibleTriangles=>VisibleTriangles+(MistVisible?MistTriangles:0);
        public int VisibleBatches=>Visible+(MistVisible?1:0);
        Mesh veil;
        MeshRenderer veilPart;
        Material mist;
        Material material;
        void PrepareVeil()
        {
            var shader=Resources.Load<Shader>("R163HarborMist");
            if(!shader||!shader.isSupported)return;
            var source=Resources.Load<TextAsset>("R163HarborVeil");
            if(!source)return;
            try{
                using(var b=new BinaryReader(new MemoryStream(source.bytes,false))){
                    veil=R10Fleet.Decode(b,"R163 mist shelves");
                    if(b.BaseStream.Position!=b.BaseStream.Length)throw new InvalidDataException("R163 veil trailing data");
                }
            }finally{Resources.UnloadAsset(source);}
            MistTriangles=(int)veil.GetIndexCount(0)/3;
            mist=new Material(shader){name="R163 drifting spray"};
            var go=new GameObject(veil.name){layer=gameObject.layer};
            go.transform.SetParent(transform,false);
            go.AddComponent<MeshFilter>().sharedMesh=veil;
            veilPart=go.AddComponent<MeshRenderer>();
            veilPart.enabled=false;
            veilPart.sharedMaterial=mist;
            veilPart.shadowCastingMode=ShadowCastingMode.Off;
            veilPart.receiveShadows=false;
            veilPart.lightProbeUsage=LightProbeUsage.Off;
            veilPart.reflectionProbeUsage=ReflectionProbeUsage.Off;
        }
        float clock;
        static float Ease(float x){x=Mathf.Clamp01(x);return x*x*(3-2*x);}
        internal static Vector4 Motion(float seconds)
        {
            // Counterbalanced cars meet at mid-span with 4.8 m between tracks.
            // A level seat apron at either end precedes the free cable sag.
            float leg=Mathf.PingPong((seconds+0.86f)/15f,1);
            float u=Ease((leg-.07f)/.86f);
            float t=Mathf.Clamp01((u-.09f)/.82f);
            float sag=-11.2f*t*(1-t);
            // Lift first, run the trolley only after the load is high,
            // then lower onto the opposite pad before changing direction.
            float q=Mathf.PingPong((seconds+1.9f)/13f,1);
            float hoist=Ease((q-.065f)/.24f)*(1-Ease((q-.695f)/.24f));
            float stroke=Ease((q-.31f)/.38f);
            return new Vector4(85*u,sag,16*stroke-8,10.9f*hoist);
        }
        void Drive(float dt){
            clock=Mathf.Repeat(clock+dt,390f);
            Vector4 m=Motion(clock);
            RoutePhase=m.x/85;
            HoistHeight=m.w;
            CabinA=new Vector3(487+m.x,154.4f+m.y,3068.3f);
            CabinB=new Vector3(572-m.x,154.4f+m.y,3073.1f);
            Cargo=new Vector3(574,129.55f+m.w,3112+m.z);
            material.SetVector(Travel,m);
        }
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
            PrepareVeil();
            Drive(0);
            WarmDraws();
            Debug.Log($"R161 harbour ready groups={MeshCount} triangles={Triangles} mist={MistTriangles}");
        }
        // Compile the actual port passes with their actual vertex streams once
        // during loading. No second camera, scene copy, or live-eye render target.
        void WarmDraws(){
            if(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null||!material||!geo[0])return;
            var target=RenderTexture.GetTemporary(8,8,16,RenderTextureFormat.ARGB32);
            var previous=RenderTexture.active;
            var commands=new CommandBuffer {name="R163 first port draw"};
            try{
                commands.SetRenderTarget(target);
                commands.ClearRenderTarget(true,true,Color.clear);
                commands.DrawMesh(geo[0],transform.localToWorldMatrix,material,0,0);
                if(mist&&veil)commands.DrawMesh(veil,transform.localToWorldMatrix,mist,0,0);
                Graphics.ExecuteCommandBuffer(commands);
            }finally{
                RenderTexture.active=previous;
                commands.Release();
                RenderTexture.ReleaseTemporary(target);
            }
        }
        void LateUpdate()
        {
            int tier=R160Quality.Tier;
            var cam=viewer?viewer.ActiveCamera:null;
            Transform eye=passage&&passage.listenerOverride?passage.listenerOverride:cam?cam.transform:null;
            bool live=eye&&(!passage||passage.Inside);
            float distance=live?Mathf.Abs(transform.InverseTransformPoint(eye.position).z-3115):3000;
            if(live&&distance<2050)Drive(Time.deltaTime);
            if(veilPart){
                // Bounds cover 3015..3227. The material fades the last metre
                // of opacity before reaching either end of this interval.
                bool show=live&&tier>0&&distance<(tier==2?590:460)+(veilPart.enabled?24:0);
                if(veilPart.enabled!=show)veilPart.enabled=show;
            }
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
            if(veilPart)veilPart.enabled=false;
            Visible=VisibleTriangles=0;
        }
        void OnDestroy(){
            foreach(var part in parts)if(part)Destroy(part.gameObject);
            foreach(var m in geo)if(m)Destroy(m);
            if(material)Destroy(material);
            if(veilPart)Destroy(veilPart.gameObject);
            if(mist)Destroy(mist);
            if(veil)Destroy(veil);
        }
    }
}
