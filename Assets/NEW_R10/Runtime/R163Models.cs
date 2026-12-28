using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace VRRacing.Desktop
{
    // One material and one active mesh per car. Geometry uses the source
    // chassis axes, with y=0 on the road instead of the chassis pivot.
    [DisallowMultipleComponent]
    public sealed class R163Models : MonoBehaviour
    {
        static readonly int Gear=Shader.PropertyToID("_Gear");
        static readonly int[] Slots={0,1,5,9,10};
        static readonly string[] Packs={"R162Pack","R163Fastback","R163Rally","R166PG86","R166S34"};
        static readonly string[] Names={"812 GTS","V8 FASTBACK","RALLY HATCH","PG86","S34"};
        // Half-track, axle position, wheel radius, chassis lift.
        static readonly Vector4[] Front={
            new Vector4(.830f,1.358f,.36f,.036f),
            new Vector4(.795f,1.45f,.35f,0),
            new Vector4(.775f,1.32f,.325f,0),
            new Vector4(.695f,1.264f,.32f,0),
            new Vector4(.820f,1.353f,.34f,0)};
        static readonly Vector4[] Rear={
            new Vector4(.850f,-1.353f,.36f,.036f),
            new Vector4(.800f,-1.34f,.36f,0),
            new Vector4(.775f,-1.28f,.325f,0),
            new Vector4(.685f,-1.133f,.32f,0),
            new Vector4(.820f,-1.311f,.34f,0)};
        static readonly Vector2[] Envelopes={
            new Vector2(1.065f,2.382f),new Vector2(1.055f,2.46f),new Vector2(1.05f,2.247f),
            new Vector2(.91f,2.12f),new Vector2(1.01f,2.32f)};
        int id;
        bool shared;
        readonly Mesh[] levels=new Mesh[3];
        MeshFilter filter;
        public int Slot=>Slots[id];
        public string ModelName=>Names[id];
        public float Brake {get;private set;}
        public float Spring {get;private set;}
        public float Radius=>(Front[id].z+Rear[id].z)*.5f;
        public float HalfWidth=>Envelopes[id].x;
        public float HalfLength=>Envelopes[id].y;
        public float FrontZ=>Front[id].y;
        public float RearZ=>Rear[id].y;
        internal Vector4 RearAxle=>Rear[id];
        public bool Near=>Detail==0;
        public int Detail{get;private set;}=1;
        internal int MountedFaces=>R174Detail.Faces(filter);
        public int Triangles(int lod)=>lod>=0&&lod<3&&levels[lod]?(int)levels[lod].GetIndexCount(0)/3:0;
        internal Mesh RoadMesh=>levels[1];
        internal Mesh CloseRoadMesh=>levels[0];
        internal int RoadPass{get;private set;}=-1;
        public MeshRenderer Body {get; private set;}
        public Material Finish {get; private set;}

        public static R163Models Fit(Transform root,int driver,R163Models template=null){
            int index=driver<3?driver:driver-2;
            if(!root||(uint)index>=Slots.Length)return null;
            if(root.TryGetComponent<R163Models>(out var current))return current;
            // A team-mate may borrow a mesh only for the same chassis.
            if(template&&template.id!=index)template=null;
            var source=template?null:Resources.Load<TextAsset>(Packs[index]);
            var shader=Resources.Load<Shader>("R162Rival");
            var bank=Resources.Load<R09AudioBank>("R09Mix");
            if((!source&&!template)||!shader||!shader.isSupported||(index<3&&(!bank||bank.liveries.Length<=index))){
                if(source)Resources.UnloadAsset(source);
                Debug.LogError("R163 missing model "+Packs[index]);
                return null;
            }
            var m=root.gameObject.AddComponent<R163Models>();
            m.id=index;
            if(template){
                m.shared=true;
                for(int j=0;j<3;j++)m.levels[j]=template.levels[j];
            }else try{
                using(var b=new BinaryReader(new MemoryStream(source.bytes,false))){
                    for(int j=0;j<2;j++)m.levels[j]=R10Fleet.Decode(b,"R163 "+Names[index]+" LOD "+j);
                }
            }finally{Resources.UnloadAsset(source);}
            if(!template){
                var horizon=Resources.Load<TextAsset>("R174Horizon"+index);
                if(horizon)try{
                    using(var b=new BinaryReader(new MemoryStream(horizon.bytes,false)))
                        m.levels[2]=R10Fleet.Decode(b,"R174 "+Names[index]+" distant");
                }finally{Resources.UnloadAsset(horizon);}
            }
            m.Finish=new Material(shader){name="R163 "+Names[index]};
            m.RoadPass=m.Finish.FindPass("R172Road");
            var colour=driver==5?new Color(.856f,.871f,.85f):driver==6?new Color(.335f,.067f,.745f):
                       driver==3?new Color(1.0f,.39f,.016f):driver==4?new Color(.012f,.58f,.37f):bank.liveries[index].GetColor("_Tint");
            m.Finish.SetVector("_Pigment",colour);
            int number=R162Rivals.NumberFor(driver);
            m.Finish.SetVector("_Entry",new Vector4(number/10,number%10,driver,driver==3||driver==4?1:0));
            m.Finish.SetVector("_FrontHub",Front[index]);
            m.Finish.SetVector("_RearHub",Rear[index]);
            m.Finish.SetFloat("_Model",Slots[index]);
            m.filter=root.gameObject.AddComponent<MeshFilter>();
            m.filter.sharedMesh=m.levels[1];
            m.Body=root.gameObject.AddComponent<MeshRenderer>();
            m.Body.sharedMaterial=m.Finish;
            m.Body.shadowCastingMode=ShadowCastingMode.Off;
            m.Body.receiveShadows=false;
            m.Body.lightProbeUsage=LightProbeUsage.Off;
            m.Body.reflectionProbeUsage=ReflectionProbeUsage.Off;
            var bounds=m.levels[0].bounds;
            bounds.Expand(new Vector3(.19f,.22f,.08f));
            m.Body.localBounds=bounds;
            R174Detail.Competitor(driver,m);
            return m;
        }
        internal bool SelectDetail(int level){
            if(!levels[level])level=1;
            if(Detail==level)return false;
            filter.sharedMesh=levels[level];Detail=level;
            return true;
        }
        public void Pose(float spin,float steer,float brake,float suspension,float distanceSq){
            // The whole active grid is distance-sorted once, after the movers.
            // Preserve a cheap fallback for standalone previews without R10Fleet.
            if(!R10Fleet.Instance)SelectDetail(distanceSq<625?0:distanceSq<10000?1:2);
            Brake=Mathf.Clamp01(brake);Spring=suspension;
            Finish.SetVector(Gear,new Vector4(spin,steer,Mathf.Clamp01(brake),suspension));
        }
        void OnDestroy(){
            if(!shared)foreach(var m in levels)if(m)Destroy(m);
            if(Finish)Destroy(Finish);
        }
    }
}
