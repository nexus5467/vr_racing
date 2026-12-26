using System.Collections.Generic;
using UnityEngine;

namespace VRRacing.Desktop
{
    // One kit per physical car. Install after the original finishes and
    // livery, before the door or instrument system copies renderer slots.
    [DisallowMultipleComponent]
    public sealed class R155Paint : MonoBehaviour
    {
        public static readonly string[] Names={"原色","钴蓝","金属红","松绿","钛银","琥珀橙","曜黑","紫晶"};
        // Linear base coat plus metallic weight. Zero leaves the original
        // shader path intact, including its texture, tint and metal mask.
        static readonly Vector4[] Palette={
            Vector4.zero,
            new Vector4(.016f,.185f,.887f,.34f),
            new Vector4(.728f,.017f,.035f,.48f),
            new Vector4(.013f,.329f,.148f,.32f),
            new Vector4(.532f,.588f,.654f,.63f),
            new Vector4(.953f,.269f,.019f,.26f),
            new Vector4(.018f,.022f,.033f,.39f),
            new Vector4(.333f,.056f,.647f,.39f)
        };
        // Body paint only. The remaining Paint_* slots are stripes, roofs
        // and caps. Gallery finish names do not carry the donor identifiers.
        static readonly int[] Primary={0,15,1,15,16,0,1,15,16};
        static readonly int Pigment=Shader.PropertyToID("_R155Pigment");
        static readonly int Layer=Shader.PropertyToID("_R155Layer");
        readonly List<Material> targets=new List<Material>();
        readonly List<Material> owned=new List<Material>();
        public int Index {get;private set;}
        public int Count=>targets.Count;

        public static R155Paint Fit(Transform root,int slot,bool gallery){
            if(!root||slot<0||slot>11)return null;
            if(root.TryGetComponent<R155Paint>(out var previous))return previous;
            var kit=root.gameObject.AddComponent<R155Paint>();
            var copies=new Dictionary<Material,Material>();
            foreach(var r in root.GetComponentsInChildren<MeshRenderer>()){
                if(slot==0&&r.name!=(gallery?"Exhibit 0":"R10_Enamel"))continue;
                if(slot>=1&&slot<=8&&r.name!="Body")continue;
                var slots=r.sharedMaterials;
                bool changed=false;
                for(int j=0;j<slots.Length;j++){
                    if(slot<Primary.Length&&j!=Primary[slot])continue;
                    var src=slots[j];
                    if(!src||!src.HasProperty(Pigment))continue;
                    if(gallery){
                        if(!src.HasProperty("_Pack"))continue;
                        float surface=src.GetVector("_Pack").w;
                        if(surface!=8&&surface!=11)continue;
                    }else{
                        if(!src.HasProperty("_Finish"))continue;
                        var finish=src.GetVector("_Finish");
                        if(finish.z>2.5f||(slot>=9&&finish.z<.5f))continue;
                    }
                    if(!copies.TryGetValue(src,out var m)){
                        // PG86 soft switches restore their cached array, so
                        // retain the two private lid instances owned by R153.
                        // All gallery materials and the fleet's reused 812
                        // material must stay untouched.
                        bool lid=!gallery&&slot==9&&j==0&&root.GetComponent<R153Paint>()&&
                            r.name.StartsWith("PG86_Body_Light_F_",System.StringComparison.Ordinal)&&
                            r.TryGetComponent<PG.LightObject>(out var light)&&light.GlassMaterialIndex==2;
                        m=lid?src:new Material(src){name=src.name};
                        if(!lid)kit.owned.Add(m);
                        m.SetFloat(Layer,slot<9?1:slot-7);
                        m.SetVector(Pigment,Vector4.zero);
                        copies.Add(src,m);
                        kit.targets.Add(m);
                    }
                    if(src!=m){slots[j]=m;changed=true;}
                }
                if(changed)r.sharedMaterials=slots;
            }
            if(kit.Count==0)Debug.LogWarning("R155 missing paint for slot "+slot,root);
            return kit;
        }

        public void Apply(int index){
            Index=index>=0&&index<Palette.Length?index:0;
            foreach(var m in targets)if(m)m.SetVector(Pigment,Palette[Index]);
        }

        void OnDestroy(){
            foreach(var m in owned)if(m)Destroy(m);
        }
    }
}
