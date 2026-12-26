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
        static readonly int[] Slots={0,1,5};
        static readonly string[] Packs={"R162Pack","R163Fastback","R163Rally"};
        static readonly string[] Names={"812 GTS","V8 FASTBACK","RALLY HATCH"};
        // Half-track, axle position, wheel radius, chassis lift.
        static readonly Vector4[] Front={
            new Vector4(.830f,1.358f,.36f,.036f),
            new Vector4(.795f,1.45f,.35f,0),
            new Vector4(.775f,1.32f,.325f,0)};
        static readonly Vector4[] Rear={
            new Vector4(.850f,-1.353f,.36f,.036f),
            new Vector4(.800f,-1.34f,.36f,0),
            new Vector4(.775f,-1.28f,.325f,0)};
        static readonly Vector2[] Envelopes={
            new Vector2(1.065f,2.382f),new Vector2(1.055f,2.46f),new Vector2(1.05f,2.247f)};
        int id;
        bool shared;
        readonly Mesh[] levels=new Mesh[2];
        MeshFilter filter;
        public int Slot=>Slots[id];
        public string ModelName=>Names[id];
        public float Radius=>(Front[id].z+Rear[id].z)*.5f;
        public float HalfWidth=>Envelopes[id].x;
        public float HalfLength=>Envelopes[id].y;
        public float FrontZ=>Front[id].y;
        public float RearZ=>Rear[id].y;
        public bool Near {get; private set;}
        public MeshRenderer Body {get; private set;}
        public Material Finish {get; private set;}

        public static R163Models Fit(Transform root,int driver,R163Models template=null){
            int index=driver<3?driver:driver-2;
            if(!root||(uint)index>=Slots.Length)return null;
            if(root.TryGetComponent<R163Models>(out var current))return current;
            var source=template?null:Resources.Load<TextAsset>(Packs[index]);
            var shader=Resources.Load<Shader>("R162Rival");
            var bank=Resources.Load<R09AudioBank>("R09Mix");
            if((!source&&!template)||!shader||!shader.isSupported||!bank||bank.liveries.Length<=index){
                if(source)Resources.UnloadAsset(source);
                Debug.LogError("R163 missing model "+Packs[index]);
                return null;
            }
            var m=root.gameObject.AddComponent<R163Models>();
            m.id=index;
            if(template){
                m.shared=true;
                m.levels[0]=template.levels[0];m.levels[1]=template.levels[1];
            }else try{
                using(var b=new BinaryReader(new MemoryStream(source.bytes,false))){
                    for(int j=0;j<2;j++)m.levels[j]=R10Fleet.Decode(b,"R163 "+Names[index]+" LOD "+j);
                }
            }finally{Resources.UnloadAsset(source);}
            m.Finish=new Material(shader){name="R163 "+Names[index]};
            var colour=driver==3?new Color(1.0f,.39f,.016f):driver==4?new Color(.012f,.58f,.37f):bank.liveries[index].GetColor("_Tint");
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
            return m;
        }
        public void Pose(float spin,float steer,float brake,float suspension,float distanceSq){
            float limit=R160Quality.Tier==0?19:R160Quality.Tier==1?42:65;
            if(Near)limit+=6;
            bool near=distanceSq<limit*limit;
            if(near!=Near){
                Near=near;
                filter.sharedMesh=levels[near?0:1];
            }
            Finish.SetVector(Gear,new Vector4(spin,steer,Mathf.Clamp01(brake),suspension));
        }
        void OnDestroy(){
            if(!shared)foreach(var m in levels)if(m)Destroy(m);
            if(Finish)Destroy(Finish);
        }
    }
}
