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
        readonly Dictionary<Material,Material> finishes=new Dictionary<Material,Material>();
        Texture2D atlas;
        Shader wall;
        Vector4 settings;
        XrViewDirector view;

        void Start(){
            view=FindObjectOfType<XrViewDirector>();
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
            Debug.Log("R146 sunlight ready materials="+finishes.Count);
        }

        void Dress(Scene scene,LoadSceneMode mode){
            if(!scene.isLoaded)return;
            foreach(var root in scene.GetRootGameObjects()){
                string key=root.name;
                if(key!="CitySite_Buildings_Random"&&key!="Sixpercentstreet"&&key!="NEW_R05_City"
                    &&key!="CitySite_Deck"&&key!="CitySite_Seawall"&&key!="NEW_R05_Bridge")continue;
                foreach(var r in root.GetComponentsInChildren<MeshRenderer>(true)){
                    var slots=r.sharedMaterials;
                    bool dirty=false;
                    for(int i=0;i<slots.Length;i++){
                        Material m=slots[i];
                        if(!m||m.shader.name!="Universal Render Pipeline/Lit"||m.renderQueue>2450
                            ||m.GetFloat("_Surface")>.5f||m.GetFloat("_AlphaClip")>.5f)continue;
                        if(!finishes.TryGetValue(m,out var copy)){
                            copy=new Material(m){shader=wall,name=m.name+" R146"};
                            finishes.Add(m,copy);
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
            settings.z=R10Fleet.Instance&&R10Fleet.Instance.Mode==0&&view&&!view.XrActive?1:2;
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
