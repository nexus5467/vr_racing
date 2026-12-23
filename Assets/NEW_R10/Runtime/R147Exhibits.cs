using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace VRRacing.Desktop
{
    public sealed class R147Exhibits : MonoBehaviour
    {
        readonly List<Object> owned=new List<Object>();
        // The same source material can be shared by meshes with and without tangents.
        readonly Dictionary<(Material,bool),Material> replacements=new Dictionary<(Material,bool),Material>();
        readonly List<Renderer> details=new List<Renderer>();
        Shader finish;
        Transform eye;
        float next;

        // Matches _Pack.w in R147Finish. Zero is also used by the hinged door trim.
        enum Surface { Standard, Kit, Alloy, Tyre, Upholstery, Mapped, Forged }
        Material Make(Color paint,float coat,float metal,float glow=0,Surface surface=Surface.Standard,Texture tex=null){
            var m=new Material(finish){name="Gallery finish"};
            m.SetColor("_Tint",paint);m.SetVector("_Pack",new Vector4(coat,metal,glow,(float)surface));
            if(tex)m.SetTexture("_BaseMap",tex);
            if(paint.a<.99f){
                m.SetFloat("_Depth",0);m.SetFloat("_Blend",5);m.SetFloat("_Back",10);
                m.renderQueue=3000;
            }
            owned.Add(m);return m;
        }
        static bool HasTangentFrame(MeshRenderer renderer){
            if(!renderer.TryGetComponent<MeshFilter>(out var filter))return false;
            var mesh=filter.sharedMesh;
            return mesh&&mesh.HasVertexAttribute(VertexAttribute.Normal)&&
                mesh.HasVertexAttribute(VertexAttribute.TexCoord0)&&
                mesh.HasVertexAttribute(VertexAttribute.Tangent)&&
                mesh.GetVertexAttributeDimension(VertexAttribute.Tangent)==4;
        }
        Material Adapt(Material from,bool tangents){
            if(!from)return null;
            bool normal=tangents&&from.IsKeywordEnabled("_NORMALMAP")&&from.HasProperty("_BumpMap");
            var key=(from,normal);
            if(replacements.TryGetValue(key,out var m))return m;
            string id=from.name;
            bool original=from.HasProperty("_BaseColor");
            Color dye=original?from.GetColor("_BaseColor"):from.HasProperty("_Tint")?from.GetColor("_Tint"):Color.gray;
            Texture map=original&&from.HasProperty("_BaseMap")?from.GetTexture("_BaseMap"):null;
            dye.a=1;
            if(id.Contains("Glass")||id.Contains("Opacity"))m=Make(new Color(.023f,.047f,.073f,.29f),.94f,.035f);
            else if(id=="Tail")m=Make(new Color(.53f,.009f,.006f),.85f,.07f,.34f);
            else if(id=="Projector"||id=="M_Light")m=Make(new Color(.68f,.83f,.96f),.89f,.43f,.4f);
            else if(id=="Pearl"||id=="M_Chrome")m=Make(new Color(.38f,.41f,.45f),.75f,.77f);
            else if(id=="Nickel")m=Make(new Color(.245f,.264f,.29f),.61f,.69f);
            else if(id=="Grip")m=Make(new Color(.029f,.033f,.038f),.075f,.01f);
            else if(id=="Black")m=Make(new Color(.017f,.021f,.029f),.19f,.065f);
            else if(id=="Leather")m=Make(new Color(.062f,.054f,.049f),.16f,.01f,surface:Surface.Upholstery);
            else if(id.StartsWith("Paint_"))m=Make(dye,.96f,.16f);
            else if(map){
                // URP Lit shares the base transform between albedo, normal and metal.
                // PG86 has a stale metal texture reference. Use its scalar settings.
                var mask=from.HasProperty("_MetallicGlossMap")&&from.IsKeywordEnabled("_METALLICSPECGLOSSMAP")
                    ?from.GetTexture("_MetallicGlossMap"):null;
                float coat=from.HasProperty("_Smoothness")?Mathf.Clamp01(from.GetFloat("_Smoothness")):.52f;
                float metal=from.HasProperty("_Metallic")?Mathf.Clamp01(from.GetFloat("_Metallic")):.09f;
                m=Make(dye,coat,metal,0,mask?Surface.Mapped:Surface.Standard,map);
                m.SetTextureScale("_BaseMap",from.GetTextureScale("_BaseMap"));
                m.SetTextureOffset("_BaseMap",from.GetTextureOffset("_BaseMap"));
                if(mask)m.SetTexture("_MetallicGlossMap",mask);
                var bump=normal?from.GetTexture("_BumpMap"):null;
                float scale=from.HasProperty("_BumpScale")?from.GetFloat("_BumpScale"):1;
                if(bump&&Mathf.Abs(scale)>.0001f){
                    m.SetTexture("_BumpMap",bump);
                    m.SetFloat("_BumpScale",scale);
                    m.EnableKeyword("_R147_NORMAL_MAP");
                }
            }else m=Make(dye,.185f,.09f);
            replacements.Add(key,m);return m;
        }
        public void Setup(R147Catalogue book,Transform camera){
            finish=Resources.Load<Shader>("R147Finish");eye=camera;
            int[] dash={-1,10,14,10,11,12,12,10,11,-1,-1,-1};
            var neutral=Make(new Color(.064f,.075f,.09f),.16f,.015f,surface:Surface.Upholstery);
            var saddle=Make(new Color(.152f,.068f,.032f),.16f,.015f,surface:Surface.Upholstery);
            var suede=Make(new Color(.034f,.039f,.048f),.064f,.005f,surface:Surface.Upholstery);
            var satin=Make(new Color(.245f,.263f,.29f),.575f,.72f);
            var graphite=Make(new Color(.143f,.166f,.194f),.69f,.78f,surface:Surface.Alloy);
            var bright=Make(new Color(.316f,.34f,.374f),.715f,.82f,surface:Surface.Alloy);
            var tread=Make(new Color(.018f,.02f,.024f),.043f,0,surface:Surface.Tyre);
            var lettering=Make(new Color(.045f,.048f,.052f),.079f,0,surface:Surface.Tyre);
            for(int k=0;k<book.cars.Length;k++){
                var entry=book.cars[k];
                var skin=k==1||k==6?saddle:neutral;
                Material sidewall=null;
                foreach(var mr in entry.root.GetComponentsInChildren<MeshRenderer>()){
                    var mats=mr.sharedMaterials;
                    bool tangents=k>=9&&HasTangentFrame(mr);
                    for(int j=0;j<mats.Length;j++)mats[j]=Adapt(mats[j],tangents);
                    if(k==0){
                        if(mr.name=="interior_car"&&mats.Length==10){
                            mats[0]=neutral;mats[1]=suede;mats[6]=suede;
                        }else if(mr.name.EndsWith("_Cushions")&&mats.Length==3){
                            mats[0]=satin;mats[1]=suede;mats[2]=neutral;
                        }else if(mr.name=="Wheel_Rim"&&mats.Length==2)mats[0]=neutral;
                    }else if(mr.name.StartsWith("Wheel_")&&mats.Length==4){
                        // R08 wheels use metres in the local YZ plane. Their radii
                        // vary by model. Share the measured profile across four tyres.
                        if(!sidewall){
                            sidewall=Make(new Color(.028f,.031f,.035f),.083f,0,surface:Surface.Tyre);
                            sidewall.SetFloat("_WheelRadius",mr.GetComponent<MeshFilter>().sharedMesh.bounds.extents.y);
                        }
                        mats[0]=k==3||k==5||k==7||k==8?graphite:bright;
                        mats[1]=sidewall;mats[2]=tread;mats[3]=lettering;
                    }else if(dash[k]>=0){
                        if(mr.name=="Body"&&mats.Length>dash[k]){
                            int panel=dash[k];
                            mats[panel]=skin;
                            if(mats.Length>panel+3){
                                var mesh=mr.GetComponent<MeshFilter>().sharedMesh;
                                if(mesh&&mesh.subMeshCount>panel+3){
                                    uint inside=mesh.GetIndexCount(panel+3)/3;
                                    if(inside==1296||inside==2448||inside==3024){
                                        mats[panel+2]=suede;mats[panel+3]=skin;
                                    }
                                }
                            }
                        }else if(mr.name.EndsWith("_Cabin")||mr.name=="Near"||mr.name=="Steering_Wheel"){
                            if(mats.Length>0)mats[0]=skin;
                            if(mats.Length>1)mats[1]=suede;
                        }
                    }
                    mr.sharedMaterials=mats;
                    if(mr.bounds.size.magnitude<1.12f&&!mr.name.Contains("Wheel")&&!mr.name.Contains("Disk"))
                        details.Add(mr);
                }
            }
            var first=book.cars[0];
            var chassis=first.root.GetChild(0);
            var shell=System.Array.Find(chassis.GetComponentsInChildren<MeshFilter>(),m=>m.name=="body_car");
            if(!shell||!shell.sharedMesh.isReadable)return;
            var trim=Instantiate(shell.sharedMesh);owned.Add(trim);
            trim.SetTriangles(System.Array.Empty<int>(),0,false);trim.UploadMeshData(true);
            shell.sharedMesh=trim;
            var src=Resources.Load<TextAsset>("R10Kit");
            var pieces=new Mesh[10];
            using(var data=new BinaryReader(new MemoryStream(src.bytes,false))){
                for(int i=0;i<pieces.Length;i++){
                    pieces[i]=R10Fleet.Decode(data,"Exhibit "+i);
                    owned.Add(pieces[i]);
                }
            }
            Resources.UnloadAsset(src);
            Material metal=Make(new Color(.019f,.025f,.035f),.64f,.235f,surface:Surface.Kit);
            Material forged=Make(new Color(.048f,.056f,.07f),.69f,.59f,surface:Surface.Forged);
            Material rubber=Make(new Color(.025f,.028f,.032f),.079f,0,surface:Surface.Tyre);
            rubber.SetFloat("_WheelRadius",pieces[5].bounds.extents.y);
            void Add(int index,Material material,Vector3 local,Vector3 scale){
                var g=new GameObject(pieces[index].name);
                g.transform.SetParent(chassis,false);
                g.transform.localPosition=local;g.transform.localScale=scale;
                g.AddComponent<MeshFilter>().sharedMesh=pieces[index];
                var r=g.AddComponent<MeshRenderer>();r.sharedMaterial=material;
                r.shadowCastingMode=ShadowCastingMode.Off;r.lightProbeUsage=LightProbeUsage.Off;
                r.reflectionProbeUsage=ReflectionProbeUsage.Off;
            }
            Add(0,Make(new Color(.73f,.014f,.025f),1,.14f),Vector3.zero,Vector3.one);
            foreach(int k in new[]{1,4,6,8,9})Add(k,metal,Vector3.zero,Vector3.one);
            Add(7,Make(new Color(.012f,.014f,.018f),.033f,0),Vector3.zero,Vector3.one);
            foreach(var hub in first.wheels){
                var axis=new Vector3(Mathf.Sign(hub.x),1,1);
                Add(2,forged,hub,axis);
                Add(3,metal,hub,new Vector3(axis.x,1,hub.z>0?-1:1));
                Add(5,rubber,hub,new Vector3(axis.x*(hub.z<0?1.03f:1),1,1));
            }
        }
        void LateUpdate(){
            if(!eye||Time.unscaledTime<next)return;
            next=Time.unscaledTime+.2f;
            foreach(var r in details){
                float limit=r.enabled?16:14;
                r.enabled=(r.bounds.center-eye.position).sqrMagnitude<limit*limit;
            }
        }
        void OnDestroy(){foreach(var item in owned)if(item)Destroy(item);}
    }
}
