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
        public static bool HoldCover=>handoff && Time.realtimeSinceStartup-maskStart<2.6f;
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
        public static void Board(bool quick){
            Reset();
            began=Time.realtimeSinceStartup;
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
            int ready=0;
            if(pages!=null)foreach(var request in pages)if(request.isDone&&request.asset)ready++;
            Debug.Log($"R170 ENTER seconds={Time.realtimeSinceStartup-began:F3} resources={ready} read={work?.bytes??0}");
            work=null;
            SceneManager.sceneLoaded+=Observe;
            track.allowSceneActivation=true;
        }
        static void Observe(Scene scene,LoadSceneMode mode){
            if(mode==LoadSceneMode.Single){
                if(scene.name!=R147Showroom.Race){Reset();return;}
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
                    Debug.Log($"R189 COVER bridge ready wait={Time.realtimeSinceStartup-maskStart:F3}");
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
