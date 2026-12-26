using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace VRRacing.Desktop
{
    // Fit before R11Cabins snapshots the Body materials for its two camera modes.
    // Only the selected player instance owns these copies. The fleet owns the 812.
    [DisallowMultipleComponent]
    public sealed class R153Paint : MonoBehaviour
    {
        readonly Dictionary<(Material,bool),Material> copies=new Dictionary<(Material,bool),Material>();

        static bool Tangents(MeshRenderer part){
            if(!part.TryGetComponent<MeshFilter>(out var filter))return false;
            var mesh=filter.sharedMesh;
            return mesh&&mesh.HasVertexAttribute(VertexAttribute.Normal)&&
                mesh.HasVertexAttribute(VertexAttribute.TexCoord0)&&
                mesh.HasVertexAttribute(VertexAttribute.Tangent)&&
                mesh.GetVertexAttributeDimension(VertexAttribute.Tangent)==4;
        }

        static bool Match(string name,string id)=>name==id||
            (name.Length==id.Length+11&&name.StartsWith(id,System.StringComparison.Ordinal)&&
             name.EndsWith(" (Instance)",System.StringComparison.Ordinal));

        internal static void Fit(PG.CarController car,Material enamel){
            if(!car||!enamel||car.GetComponent<R153Paint>())return;
            enamel.SetColor("_BaseColor",new Color(.73f,.014f,.025f));
            var slots=new List<Material>(24);
            R153Paint owner=null;
            int count=0,wheels=0;
            foreach(var part in car.GetComponentsInChildren<MeshRenderer>()){
                if(!part.enabled)continue;
                part.GetSharedMaterials(slots);
                bool changed=false;
                for(int j=0;j<slots.Count;j++){
                    var src=slots[j];
                    if(!src||src.shader==enamel.shader)continue;
                    string id=src.name;
                    bool solid=id.StartsWith("Paint_",System.StringComparison.Ordinal)&&src.HasProperty("_Tint");
                    // Only R08 Body carries solid colours. The 812's original
                    // body_car slot is removed from its mesh by R10Fleet.
                    if(solid&&part.name!="Body")continue;
                    bool wheel=Match(id,"Wheel_02")||Match(id,"Wheel_03");
                    if(!solid&&!wheel&&!(Match(id,"M_PG86_2")||Match(id,"M_S34_2")||
                        Match(id,"M_GMS_4x4_MainMtl_Red")||Match(id,"M_GMS_4x4_MainMtl_White")))continue;
                    if(!solid&&(!src.HasProperty("_BaseMap")||!src.GetTexture("_BaseMap")))continue;
                    if(!owner)owner=car.gameObject.AddComponent<R153Paint>();
                    bool normal=!solid&&src.IsKeywordEnabled("_NORMALMAP")&&src.GetTexture("_BumpMap")&&Tangents(part);
                    var key=(src,normal);
                    if(!owner.copies.TryGetValue(key,out var m)){
                        // Preserve the livery identifier used by R11Heritage. Never
                        // replace the opacity/lighting atlas or the extra trim slot.
                        m=new Material(enamel.shader){name=id};
                        m.SetColor("_BaseColor",src.GetColor(solid?"_Tint":"_BaseColor"));
                        if(solid){
                            m.SetVector("_Finish",new Vector4(.96f,.16f,0,0));
                            m.SetFloat("_Cull",(float)CullMode.Off);
                            m.SetShaderPassEnabled("ShadowCaster",false);
                        }else{
                            m.SetTexture("_BaseMap",src.GetTexture("_BaseMap"));
                            m.SetTextureScale("_BaseMap",src.GetTextureScale("_BaseMap"));
                            m.SetTextureOffset("_BaseMap",src.GetTextureOffset("_BaseMap"));
                            // PG86 has a stale map reference. Trust the keywords
                            // for the separate wheel atlases and 4x4 bodywork.
                            var mask=src.IsKeywordEnabled("_METALLICSPECGLOSSMAP")?src.GetTexture("_MetallicGlossMap"):null;
                            m.SetVector("_Finish",new Vector4(src.GetFloat("_Smoothness"),src.GetFloat("_Metallic"),wheel?3:mask?2:1,0));
                            if(mask){
                                m.SetTexture("_MetallicGlossMap",mask);
                                if(src.IsKeywordEnabled("_OCCLUSIONMAP")){
                                    m.SetTexture("_OcclusionMap",src.GetTexture("_OcclusionMap"));
                                    m.SetFloat("_OcclusionStrength",src.GetFloat("_OcclusionStrength"));
                                }
                            }
                            if(normal){
                                m.SetTexture("_BumpMap",src.GetTexture("_BumpMap"));
                                m.SetFloat("_BumpScale",src.GetFloat("_BumpScale"));
                                m.EnableKeyword("_R153_NORMAL_MAP");
                            }
                            // PG86's pop-up light caches Renderer.materials and
                            // writes all three slots back when switching its lens.
                            // Keep its private slot-zero instance alive in that
                            // array. Leave the reflector and active lens untouched.
                            if(j==0&&part.name.StartsWith("PG86_Body_Light_F_",System.StringComparison.Ordinal)&&
                               part.TryGetComponent<PG.LightObject>(out var light)&&light.GlassMaterialIndex==2){
                                var lid=part.material;
                                lid.shader=m.shader;
                                lid.CopyPropertiesFromMaterial(m);
                                Destroy(m);
                                m=lid;
                            }
                        }
                        owner.copies.Add(key,m);
                    }
                    slots[j]=m;changed=true;
                    if(wheel)wheels++;else count++;
                }
                if(changed)part.sharedMaterials=slots.ToArray();
            }
            if(owner)Debug.Log($"R153 paint slots={count} wheel atlases={wheels} finishes={owner.copies.Count}");
        }

        void OnDestroy(){
            foreach(var m in copies.Values)if(m)Destroy(m);
        }
    }
}
