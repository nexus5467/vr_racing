using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace VRRacing.Desktop
{
    // NEW R14.30. Only committed boarding can enqueue Single. An additive
    // request must never be activated in the hall or block the Single gate.
    public static class R170Transit
    {
        const string Bridge="Bridge_Standalone",Ocean="Ocean_Tunnel_Track";
        static AsyncOperation bridge,sea;
        static ResourceRequest[] pages;
        static float began,maskStart;
        static bool handoff;
        // Let distant ocean preparation overlap the ignition sequence.
        // XR tracking remains independently gated in R148Drive.
        // Only the local seat needs to be ready to start the sequence. Do not
        // make a loaded cockpit wait for scenery kilometres down the road.
        static int firstFrame;
        public static bool HoldCover {
            get {
                if(!handoff) return false;
                var fleet=R10Fleet.Instance;
                bool ready=fleet && R164Course.Ready && Time.frameCount-firstFrame>=3;
                if(!ready && Time.realtimeSinceStartup-maskStart<2.6f)return true;
                handoff=false;
                Debug.Log($"R190 COVER seat={ready} wait={Time.realtimeSinceStartup-maskStart:F3}");
                return false;
            }
        }

        // The exhibit and the ray-query worker only read the kit. Pass its
        // immutable byte buffer on to the race, then drop the shared reference.
        static byte[] kit;
        static ResourceRequest reflections;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ClearKit(){kit=null;reflections=null;primed=false;prepared192=false;}
        internal static byte[] Kit(bool consume=false){
            if(kit==null){
                var source=Resources.Load<TextAsset>("R10Kit");
                if(!source)return null;
                kit=source.bytes;Resources.UnloadAsset(source);
            }
            var data=kit;
            if(consume)kit=null;
            return data;
        }
        internal static TextAsset TakeReflections(){
            var request=reflections;reflections=null;
            return request!=null && request.isDone && request.asset
                ? (TextAsset)request.asset : Resources.Load<TextAsset>("R10Reflections");
        }
        static ReadAhead work;
        sealed class ReadAhead
        {
            public string root;
            public int first,last;
            public volatile bool stop;
            public volatile int bytes;
            // Only ordinary file reads here. Use the OS file cache, bounded
            // memory and a low-priority single worker. No Unity API calls.
            public void Fill(){
                var buffer=new byte[256*1024];
                for(int n=first;n<=last&&!stop;n++){
                    foreach(var file in new[]{"level"+n,"level"+n+".resS","sharedassets"+n+".assets","sharedassets"+n+".assets.resS"}){
                        if(stop||bytes>=400*1024*1024)return;
                        try{
                            using(var input=new FileStream(Path.Combine(root,file),FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete,4096,FileOptions.None)){
                                while(!stop&&bytes<400*1024*1024){
                                    int got=input.Read(buffer,0,buffer.Length);
                                    if(got<=0)break;
                                    bytes+=got;
                                    if((bytes&0x3fffff)==0)System.Threading.Thread.Sleep(2);
                                }
                            }
                        }catch(IOException){}catch(System.UnauthorizedAccessException){}
                    }
                }
            }
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset(){
            if(work!=null)work.stop=true;
            handoff=false;work=null;pages=null;bridge=sea=null;
            SceneManager.sceneLoaded-=Observe;
        }
        // Prime the desktop pipeline once at the first gallery, while the
        // showroom kit and shaders are being read. The target never presents
        // and never renders a scene or hijacks a tracked camera.
        static bool primed;
        internal static void PrepareDisplay(){
            try{PrepareDisplay203();}
            catch(System.Exception e){Debug.LogWarning("R203 optional display warmup skipped "+e.GetType().Name);}
        }
        static void PrepareDisplay203(){
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            if(primed || UnityEngine.XR.XRSettings.isDeviceActive ||
               UnityEngine.Rendering.RenderPipelineManager.currentPipeline!=null ||
               SystemInfo.graphicsDeviceType!=UnityEngine.Rendering.GraphicsDeviceType.Direct3D11 ||
               !UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline)return;
            primed=true;
            double start=Time.realtimeSinceStartupAsDouble;
            Resources.LoadAsync<TextAsset>("R10Kit");
            Resources.LoadAsync<TextAsset>("R174Studio");
            Resources.LoadAsync<Shader>("R10Enamel");
            Resources.LoadAsync<Shader>("R10Trim");
            Resources.LoadAsync<Shader>("R11Cabins");
            Resources.LoadAsync<TextAsset>("R175CrystalData");
            var prior=RenderTexture.active;
            var card=new GameObject("Initial render pipeline") {hideFlags=HideFlags.HideAndDontSave};
            RenderTexture tile=null;
            try{
                var camera=card.AddComponent<Camera>();
                camera.enabled=false;
                camera.cullingMask=0;
                camera.clearFlags=CameraClearFlags.SolidColor;
                camera.backgroundColor=Color.black;
                camera.allowHDR=false;
                camera.allowMSAA=false;
                camera.allowDynamicResolution=false;
                camera.useOcclusionCulling=false;
                camera.stereoTargetEye=StereoTargetEyeMask.None;
                var extra=card.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
                extra.allowXRRendering=false;
                extra.allowDeepLearningSuperSampling=false;
                extra.renderPostProcessing=false;
                extra.renderShadows=false;
                extra.volumeLayerMask=0;
                tile=RenderTexture.GetTemporary(64,64,16,RenderTextureFormat.ARGB32);
                camera.targetTexture=tile;
                camera.Render();
                camera.targetTexture=null;
            }finally{
                RenderTexture.active=prior;
                card.SetActive(false);
                Object.Destroy(card);
                if(tile)RenderTexture.ReleaseTemporary(tile);
            }
            Debug.Log($"R192 DISPLAY start={start:F4} seconds={Time.realtimeSinceStartupAsDouble-start:F4}");
#endif
        }

        static bool prepared192;
        // Bring forward only immutable assets; the single scene load
        // still starts on commit. A visitor can change cars freely.
        internal static void PrepareSeat192(){
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            if(prepared192 || UnityEngine.XR.XRSettings.isDeviceActive)return;
            prepared192=true;
            if(reflections==null)reflections=Resources.LoadAsync<TextAsset>("R10Reflections");
            Resources.LoadAsync<TextAsset>("R174Driver");
            Resources.LoadAsync<Shader>("R170Mist");
            Resources.LoadAsync<Shader>("R171Glow");
#endif
        }

        // NEW RC1. Neither optional warmup nor diagnostics may lock the
        // async scene queue behind a permanently closed activation gate.
        internal static AsyncOperation QueueRace203(bool quick){
            try{
                if(Application.CanStreamedLevelBeLoaded(R147Showroom.Race)){
                    Board(quick);
                    var op=SceneManager.LoadSceneAsync(R147Showroom.Race,LoadSceneMode.Single);
                    if(op!=null){op.allowSceneActivation=false;return op;}
                }
            }catch(System.Exception e){Debug.LogWarning("R203 race load "+e.GetType().Name);}
            Reset();
            Debug.LogWarning("R203 赛道加载失败，已留在展厅");
            return null;
        }
        public static void Board(bool quick){
            Reset();
            try{Warm203(quick);}
            catch(System.Exception e){
                Reset();
                Debug.LogWarning("R203 optional preload skipped "+e.GetType().Name);
            }
        }
        static void Warm203(bool quick){
            began=Time.realtimeSinceStartup;
            if(!quick && reflections==null)reflections=Resources.LoadAsync<TextAsset>("R10Reflections");
            pages=new ResourceRequest[]{Resources.LoadAsync<Shader>("R11Cloud"),Resources.LoadAsync<Shader>("R11Rain"),
                Resources.LoadAsync<AudioClip>("R11Drizzle"),Resources.LoadAsync<Shader>("R170Mist"),
                Resources.LoadAsync<Shader>("R171Glow"),Resources.LoadAsync<Shader>("R171Wiper")};
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            int a=SceneUtility.GetBuildIndexByScenePath("Assets/Scenes/Bridge_Standalone.unity");
            int b=SceneUtility.GetBuildIndexByScenePath("Assets/Scenes/Ocean_Tunnel_Track.unity");
            if(!quick&&a>0&&b==a+1){
                work=new ReadAhead{root=Application.dataPath,first=a,last=b};
                var t=new System.Threading.Thread(work.Fill){IsBackground=true,Name="R170 read ahead",Priority=System.Threading.ThreadPriority.BelowNormal};
                t.Start();
            }
#endif
            Debug.Log($"R170 BOARD quick={quick} warm={work!=null}");
        }
        public static void Enter(AsyncOperation track){
            if(work!=null)work.stop=true;
            try{
                int ready=0;
                if(pages!=null)foreach(var request in pages)if(request!=null&&request.isDone&&request.asset)ready++;
                Debug.Log($"R170 ENTER seconds={Time.realtimeSinceStartup-began:F3} resources={ready} read={work?.bytes??0}");
            }catch(System.Exception e){Debug.LogWarning("R203 warmup report "+e.GetType().Name);}
            finally{
                work=null;
                SceneManager.sceneLoaded-=Observe;
                SceneManager.sceneLoaded+=Observe;
                track.allowSceneActivation=true;
            }
        }
        static void Observe(Scene scene,LoadSceneMode mode){
            if(mode==LoadSceneMode.Single){
                if(scene.name!=R147Showroom.Race){Reset();return;}
                firstFrame=Time.frameCount;
                maskStart=Time.realtimeSinceStartup;
                handoff=R148Drive.Starting;
                if(Application.CanStreamedLevelBeLoaded(Bridge)&&!SceneManager.GetSceneByName(Bridge).isLoaded)
                    bridge=SceneManager.LoadSceneAsync(Bridge,LoadSceneMode.Additive);
                return;
            }
            if(scene.name!=Bridge&&scene.name!=Ocean)return;
            Debug.Log($"R170 STREAM scene={scene.name} ignition={R148Drive.Starting} clock={R148Drive.Clock:F3} sinceBoard={Time.realtimeSinceStartup-began:F3}");
            if(scene.name==Bridge){
                if(handoff){
                    handoff=false;
                    Debug.Log($"R190 COVER bridge ready wait={Time.realtimeSinceStartup-maskStart:F3}");
                }
                // Queue exactly once. The regular streamers still own the scene
                // setup and the upload budget. No alternate scene hierarchy.
                if(Application.CanStreamedLevelBeLoaded(Ocean)&&!SceneManager.GetSceneByName(Ocean).isLoaded)
                    sea=SceneManager.LoadSceneAsync(Ocean,LoadSceneMode.Additive);
            }else{
                handoff=false;pages=null;
                SceneManager.sceneLoaded-=Observe;
            }
        }
        public static bool Pending(string name)=>name==Bridge?bridge!=null:name==Ocean&&sea!=null;
        public static AsyncOperation Join(string name){
            AsyncOperation op=null;
            if(name==Bridge){op=bridge;bridge=null;}
            if(name==Ocean){op=sea;sea=null;}
            if(op!=null&&(!op.isDone||SceneManager.GetSceneByName(name).isLoaded))return op;
            return SceneManager.LoadSceneAsync(name,LoadSceneMode.Additive);
        }
    }
}
