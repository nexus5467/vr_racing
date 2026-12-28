using UnityEngine;
using UnityEngine.Rendering;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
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
            public Bounds box;
            public bool shown;
            public float range;
        }
        readonly List<Block> blocks=new List<Block>();
        // NEW R14.41. The tile renderers are private to this component.
        // The shortlist omits only disabled tiles that cannot enter range
        // until the next search. It never culls by one eye's frustum.
        const float SearchStep=36;
        Block[] nearby;
        Vector3 searchPoint;
        int searchTier=-1,nearbyCount;
        bool searchHarbour;
        readonly List<Mesh> meshes=new List<Mesh>();
        Transform cabin,rail;
        Material shader,harbourMaterial;
        R08Passage port;
        R08LightField sky;
        bool originalEconomy;
        XrViewDirector cameras;
        Texture2D contact;
        R172City city;
        public int Visible{get;private set;}
        void BindWaterline(){
            if(!SystemInfo.SupportsTextureFormat(TextureFormat.R8))return;
            var source=Resources.Load<TextAsset>("R160Shore");
            if(!source)return;
            try{
                using(var bytes=new MemoryStream(source.bytes,false))
                using(var packed=new DeflateStream(bytes,CompressionMode.Decompress)){
                    byte[] field=new byte[1024*1024];
                    for(int offset=0;offset<field.Length;){
                        int size=packed.Read(field,offset,field.Length-offset);
                        if(size<=0)return;
                        offset+=size;
                    }
                    contact=new Texture2D(1024,1024,TextureFormat.R8,false,true){
                        name="R160 karst waterline",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
                    contact.LoadRawTextureData(field);contact.Apply(false,true);
                    Shader.SetGlobalTexture("_R160Bank",contact);
                    Shader.SetGlobalFloat("_R160Shore",1);
                }
            }finally{Resources.UnloadAsset(source);}
        }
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
            city=new R172City();
            LoadTiles("R10Places",strata);
            city.Build(transform);
            LoadTiles("R160Highlands",strata);
            nearby=new Block[blocks.Count];
            BindWaterline();
            Debug.Log("R10 street groups "+blocks.Count);
        }
        void LoadTiles(string key, Material strata){
            var src=Resources.Load<TextAsset>(key);
            if(!src)return;
            int first=blocks.Count;
            using(var stream=new BinaryReader(new MemoryStream(src.bytes))){
                while(stream.BaseStream.Position<stream.BaseStream.Length){
                    int kind=stream.ReadInt32();
                    System.Action<Mesh,Vector3[],Vector3[],Vector2[]> decorate=null;
                    if(kind==0)decorate=city.UpperWindows;
                    if(kind==5)decorate=city.Stores;
                    var mesh=R10Fleet.Decode(stream,"R11 Streetscape "+kind,false,decorate);
                    meshes.Add(mesh);
                    var g=new GameObject(mesh.name);var t=g.transform;t.SetParent(transform,false);
                    g.AddComponent<MeshFilter>().sharedMesh=mesh;
                    var mr=g.AddComponent<MeshRenderer>();
                    mr.sharedMaterial=kind==2||kind==3 ? harbourMaterial : (kind==4||kind==6||kind==9||kind==11)&&strata ? strata : shader;
                    mr.shadowCastingMode=ShadowCastingMode.Off;
                    mr.lightProbeUsage=LightProbeUsage.Off;mr.reflectionProbeUsage=ReflectionProbeUsage.Off;
                    mr.enabled=false;
                    if(kind==2)cabin=t;
                    if(kind==3)rail=t;
                    blocks.Add(new Block{kind=kind,render=mr,center=mesh.bounds.center,reach=mesh.bounds.extents.magnitude,box=mesh.bounds});
                }
            }
            Resources.UnloadAsset(src);
            if(first>0)Debug.Log("R160 highland groups "+(blocks.Count-first));
        }
        // Bounds are in world coordinates, as are all static R10Places tiles.
        // Use one camera-centre decision for both eyes and for mirror rendering.
        static float Cutoff(int kind,int tier){
            if(kind==9)return tier==0?230:tier==1?340:465;
            if(kind==10)return tier==0?145:tier==1?219:322;
            if(kind==11)return tier==0?674:tier==1?890:1120;
            return tier==0?93:tier==1?147:214;
        }
        // NEW R14.42. Long storefronts and upper window strips wrap corners.
        // A sphere pays for their diagonal again at the short end. Use the
        // actual box for the short-range trims, never the road or skyline.
        static bool MeasureBox(int kind)=>kind==0||kind==5||(kind>=9&&kind<=12);
        void RefreshTiles(Vector3 pos,int tier,bool inside){
            searchPoint=pos;searchTier=tier;searchHarbour=inside;nearbyCount=0;
            foreach(var b in blocks){
                bool boat=b.kind==2||b.kind==3;
                // Keep visible entries even after a teleport. They must be
                // retired by the ordinary test this frame, in the same order.
                if(boat||inside){
                    if(b.shown||boat)nearby[nearbyCount++]=b;
                    continue;
                }
                bool box=MeasureBox(b.kind);
                float far=b.kind==8?930:b.kind==5?181:b.kind==6?298:b.kind==7?234:b.kind==0?212:520;
                b.range=b.kind>=9&&b.kind<=12?Cutoff(b.kind,tier):(box?0:b.reach)+far*(tier==0?.72f:1);
                // Enclose the box in its existing bounding sphere. The extra
                // metre covers floating-point roundoff at world-scale offsets.
                float span=b.range+(box?b.reach:0)+SearchStep+1;
                if(b.shown||(pos-b.center).sqrMagnitude<=span*span)
                    nearby[nearbyCount++]=b;
            }
        }
        void LateUpdate(){
            if(!cameras||!cameras.ActiveCamera)return;
            city?.Update(cameras.XrActive);
            bool inside=port&&port.Inside;
            if(inside&&!sky){sky=port.GetComponentInChildren<R08LightField>(true);if(sky)originalEconomy=sky.economy;}
            bool low=R160Quality.Tier==0;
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
            int tier=R160Quality.Tier;
            if(tier!=searchTier||inside!=searchHarbour||(pos-searchPoint).sqrMagnitude>=SearchStep*SearchStep)
                RefreshTiles(pos,tier,inside);
            for(int i=0;i<nearbyCount;i++){
                var b=nearby[i];
                bool show;
                if(b.kind==2||b.kind==3)show=inside;
                else if(inside)show=false;
                else{
                    float radius=b.range+(b.kind>=5&&b.shown?16:0);
                    float distance=MeasureBox(b.kind)?b.box.SqrDistance(pos):(pos-b.center).sqrMagnitude;
                    show=distance<radius*radius;
                }
                if(show!=b.shown){
                    b.render.enabled=show;
                    b.shown=show;
                }
                if(show)Visible++;
            }
        }
        void OnDestroy()
        {
            city?.Release();
            if(contact){
                Shader.SetGlobalFloat("_R160Shore",0);
                Shader.SetGlobalTexture("_R160Bank",null);
                Destroy(contact);
            }
            if(sky)sky.economy=originalEconomy;
            foreach(var m in meshes)if(m)Destroy(m);
            if(shader)Destroy(shader);
            if(harbourMaterial)Destroy(harbourMaterial);
        }
    }
}
