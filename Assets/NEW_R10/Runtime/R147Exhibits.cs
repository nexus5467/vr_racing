using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace VRRacing.Desktop
{
    public sealed class R147Exhibits : MonoBehaviour
    {
        readonly List<Object> owned=new List<Object>();
        readonly Dictionary<Material,Material> replacements=new Dictionary<Material,Material>();
        readonly List<Renderer> details=new List<Renderer>();
        Shader finish;
        Transform eye;
        float next;

        Material Make(Color paint,float coat,float metal,float glow=0,bool kit=false, Texture tex=null){
            var m=new Material(finish){name="Gallery finish"};
            m.SetColor("_Tint",paint);m.SetVector("_Pack",new Vector4(coat,metal,glow,kit?1:0));
            if(tex)m.SetTexture("_BaseMap",tex);
            if(paint.a<.99f){
                m.SetFloat("_Depth",0);m.SetFloat("_Blend",5);m.SetFloat("_Back",10);
                m.renderQueue=3000;
            }
            owned.Add(m);return m;
        }
        Material Adapt(Material from){
            if(!from)return null;
            if(replacements.TryGetValue(from,out var m))return m;
            string id=from.name;
            bool original=from.HasProperty("_BaseColor");
            Color dye=original?from.GetColor("_BaseColor"):from.HasProperty("_Tint")?from.GetColor("_Tint"):Color.gray;
            Texture map=original&&from.HasProperty("_BaseMap")?from.GetTexture("_BaseMap"):null;
            dye.a=1;
            if(id.Contains("Glass")||id.Contains("Opacity"))m=Make(new Color(.023f,.047f,.073f,.35f),1,.12f);
            else if(id=="Tail")m=Make(new Color(.53f,.009f,.006f),.85f,.07f,.34f);
            else if(id=="Projector"||id=="M_Light")m=Make(new Color(.68f,.83f,.96f),.89f,.43f,.4f);
            else if(id=="Pearl"||id=="Nickel"||id=="M_Chrome")m=Make(new Color(.37f,.407f,.47f),.79f,.76f);
            else if(id=="Grip"||id=="Black"||id=="Leather")m=Make(new Color(.027f,.034f,.046f),.052f,.025f);
            else if(id.StartsWith("Paint_"))m=Make(dye,.98f,.21f);
            else m=Make(dye,map?.55f:.185f,.09f,0,false,map);
            replacements.Add(from,m);return m;
        }
        public void Setup(R147Catalogue book,Transform camera){
            finish=Resources.Load<Shader>("R147Finish");eye=camera;
            int[] dash={-1,10,14,10,11,12,12,10,11,-1,-1,-1};
            var neutral=Make(new Color(.042f,.055f,.069f),.13f,.025f);
            var saddle=Make(new Color(.139f,.059f,.026f),.117f,.017f);
            var suede=Make(new Color(.026f,.031f,.039f),.067f,.039f);
            for(int k=0;k<book.cars.Length;k++){
                var entry=book.cars[k];
                var skin=k==1||k==6?saddle:neutral;
                foreach(var mr in entry.root.GetComponentsInChildren<MeshRenderer>()){
                    var mats=mr.sharedMaterials;
                    for(int j=0;j<mats.Length;j++)mats[j]=Adapt(mats[j]);
                    if(dash[k]>=0){
                        if(mr.name=="Body"&&mats.Length>dash[k]){
                            int panel=dash[k];
                            mats[panel]=skin;
                            if(mats.Length>panel+3){
                                var mesh=mr.GetComponent<MeshFilter>().sharedMesh;
                                if(mesh&&mesh.subMeshCount>panel+3){
                                    uint inside=mesh.GetIndexCount(panel+3)/3;
                                    if(inside==1296||inside==2448||inside==3024){
                                        mats[panel+2]=skin;mats[panel+3]=skin;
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
            Material metal=Make(new Color(.019f,.025f,.035f),.64f,.235f,0,true);
            Material rubber=Make(new Color(.024f,.027f,.034f),.035f,.03f);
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
            Add(7,rubber,Vector3.zero,Vector3.one);
            foreach(var hub in first.wheels){
                var axis=new Vector3(Mathf.Sign(hub.x),1,1);
                Add(2,metal,hub,axis);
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
