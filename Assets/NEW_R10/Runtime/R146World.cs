using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace VRRacing.Desktop
{
    // One static map serves the route, both eyes and the mirrors. No camera or per-frame mesh search.
    [DefaultExecutionOrder(1940)]
    public sealed class R146World : MonoBehaviour
    {
        static readonly int Solar=Shader.PropertyToID("_R146Sun");
        static readonly int State=Shader.PropertyToID("_R146Atlas");
        static readonly int Rain=Shader.PropertyToID("_R11Wet");
        readonly Dictionary<(Material,int),Material> finishes=new Dictionary<(Material,int),Material>();
        public int ShopWindows {get; private set;}
        public int CityFaces {get; private set;}
        static int CityType(string key,string parent,Material m,int slot){
            if(key=="NEW_R05_City"){
                if(slot==3 && parent.StartsWith("Shop",System.StringComparison.Ordinal))return 1;
                if(slot==3 && (parent.StartsWith("Arcade",System.StringComparison.Ordinal)||
                    parent.StartsWith("Block",System.StringComparison.Ordinal)))return 2;
                if(slot==2 && parent.StartsWith("Skyline",System.StringComparison.Ordinal))return 2;
            }
            if(key=="CitySite_Buildings_Random"||key=="Sixpercentstreet"){
                string n=m.name;
                if(n.Contains("Building")||n.Contains("Wall_"))return 3;
                if(n.Contains("Sidewalk")||n.Contains("Pavement"))return 4;
            }
            return key=="CitySite_Deck" && m.name.Contains("Pavement")?4:0;
        }
        Texture2D atlas;
        Shader wall;
        Vector4 settings;


        void Start(){

            var asset=Resources.Load<TextAsset>("R146Sun");
            if(!asset||!SystemInfo.SupportsTextureFormat(TextureFormat.R16)){
                if(asset)Resources.UnloadAsset(asset);
                return;
            }
            using(var reader=new BinaryReader(new MemoryStream(asset.bytes,false))){
                settings.x=reader.ReadSingle();settings.y=reader.ReadSingle();
                int w=reader.ReadInt32(),h=reader.ReadInt32();
                if(w!=2048||h!=3584)throw new InvalidDataException("R146 atlas dimensions");
                atlas=new Texture2D(w,h,TextureFormat.R16,false,true){
                    name="R146 Sun",filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
                using(var data=new DeflateStream(reader.BaseStream,CompressionMode.Decompress)){
                    byte[] raw=new byte[w*h*2];
                    for(int i=0;i<raw.Length;){
                        int n=data.Read(raw,i,raw.Length-i);
                        if(n==0)throw new EndOfStreamException("R146 sunlight");
                        i+=n;
                    }
                    atlas.LoadRawTextureData(raw);
                }
                atlas.Apply(false,true);
            }
            Resources.UnloadAsset(asset);
            Shader.SetGlobalTexture(Solar,atlas);
            wall=Resources.Load<Shader>("R146Facade");
            if(wall&&wall.isSupported){
                for(int i=0;i<SceneManager.sceneCount;i++)Dress(SceneManager.GetSceneAt(i),LoadSceneMode.Additive);
                SceneManager.sceneLoaded+=Dress;
            }
            Debug.Log("R146 sunlight ready materials="+finishes.Count+" R160 windows="+ShopWindows+" facades="+CityFaces);
        }

        void Dress(Scene scene,LoadSceneMode mode){
            if(!scene.isLoaded)return;
            bool delay=scene.name=="Bridge_Standalone";
            var job=AssignSurfaces(scene,delay);
            if(delay)StartCoroutine(job);
            else while(job.MoveNext()){}
        }
        System.Collections.IEnumerator AssignSurfaces(Scene scene,bool delay){
            if(delay)yield return null;
            if(!scene.isLoaded)yield break;
            int remaining=48;
            foreach(var root in scene.GetRootGameObjects()){
                string key=root.name;
                if(key!="CitySite_Buildings_Random"&&key!="Sixpercentstreet"&&key!="NEW_R05_City"
                    &&key!="CitySite_Deck"&&key!="CitySite_Seawall"&&key!="NEW_R05_Bridge")continue;
                if(root.TryGetComponent<VRRacing.Desktop.R164Span>(out var spanLoad)){
                    while(spanLoad&&spanLoad.isActiveAndEnabled&&!spanLoad.Complete)yield return null;
                    if(!root)continue;
                }
                foreach(var r in root.GetComponentsInChildren<MeshRenderer>(true)){
                    if(delay&&--remaining<=0){
                        remaining=48;yield return null;
                        if(!scene.isLoaded)yield break;
                    }
                    if(!r)continue;
                    var slots=r.sharedMaterials;
                    string parent=r.transform.parent?r.transform.parent.name:string.Empty;
                    bool dirty=false;
                    for(int i=0;i<slots.Length;i++){
                        Material m=slots[i];
                        if(!m||m.shader.name!="Universal Render Pipeline/Lit"||m.renderQueue>2450
                            ||m.GetFloat("_Surface")>.5f||m.GetFloat("_AlphaClip")>.5f)continue;
                        int type=CityType(key,parent,m,i);
                        if(type==1)ShopWindows++;
                        if(type!=0)CityFaces++;
                        if(!finishes.TryGetValue((m,type),out var copy)){
                            copy=new Material(m){shader=wall,name=m.name+" R146"};
                            // Opaque only. _Cutoff is unused, and already occupies a slot in
                            // URP LitInput's fixed UnityPerMaterial layout.
                            if(type!=0)copy.SetFloat("_Cutoff",-type);
                            finishes.Add((m,type),copy);
                        }
                        slots[i]=copy;
                        dirty=true;
                    }
                    if(dirty)r.sharedMaterials=slots;
                }
            }
        }

        void LateUpdate(){
            if(!atlas)return;
            settings.z=R160Quality.Tier==0?1:2;
            settings.w=Shader.GetGlobalVector(Rain).x;
            Shader.SetGlobalVector(State,settings);
        }
        void OnDestroy(){
            SceneManager.sceneLoaded-=Dress;
            Shader.SetGlobalVector(State,Vector4.zero);
            Shader.SetGlobalTexture(Solar,null);
            if(atlas)Destroy(atlas);
            foreach(var m in finishes.Values)if(m)Destroy(m);
        }
    }
}
