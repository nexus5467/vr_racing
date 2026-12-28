using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace VRRacing.Finale
{
    [DisallowMultipleComponent,DefaultExecutionOrder(1700)]
    public sealed class R08Passage : MonoBehaviour
    {
        public AudioClip ridge,deck,cable,arrival;
        [Range(0,1)] public float volume=.65f;
        public Transform listenerOverride;
        public bool hideEarlierScenery=true;
        public bool Inside {get;private set;}
        public int Chimes {get;private set;}
        Renderer[] local;
        readonly List<Renderer> hidden=new List<Renderer>();
        readonly List<AudioSource> muted=new List<AudioSource>();
        AudioSource air,road,tram,bell;
        AudioListener ears;
        Camera cam;
        float before,checkTime;
        bool wasRunning;
        Vector3 last;
        float speed;
        AudioSource Make(string label, AudioClip clip,Vector3 at,bool spatial=false,bool loop=true)
        {
            var go=new GameObject("R08 "+label);
            go.transform.SetParent(transform,false);
            go.transform.localPosition=at;
            var a=go.AddComponent<AudioSource>();
            a.playOnAwake=false;
            a.volume=0;
            a.clip=clip;
            a.loop=loop;
            a.spatialBlend=spatial?.91f:0;
            a.dopplerLevel=0;
            if(spatial){a.minDistance=18;a.maxDistance=206;a.rolloffMode=AudioRolloffMode.Linear;}
            return a;
        }
        void Awake()
        {
            local=transform.parent.GetComponentsInChildren<Renderer>(true);
            air=Make("Ridge air",ridge,Vector3.zero);
            road=Make("Road",deck,Vector3.zero);
            tram=Make("Tram",cable,new Vector3(555,138,3808),true);
            bell=Make("Arrival signal",arrival,new Vector3(530,139,3430),true,false);
        }
        // NEW R14.23. Cache additive scene membership during the long approach.
        // Test rendering/mute flags only on crossing, so a culling decision or an
        // already-muted voice never becomes ours to restore.
        sealed class Sector {
            public readonly List<Renderer> render=new List<Renderer>(2048);
            public readonly List<AudioSource> sound=new List<AudioSource>(16);
            public bool ready;
        }
        readonly Dictionary<int,Sector> sectors=new Dictionary<int,Sector>(2);
        void OnEnable(){
            SceneManager.sceneLoaded+=Loaded;
            SceneManager.sceneUnloaded+=Forget;
        }
        void Forget(Scene s){sectors.Remove(s.handle);}
        static bool Earlier(Scene s)=>s.name=="Ocean_Tunnel_Track"||s.name=="Bridge_Standalone";
        void Loaded(Scene s,LoadSceneMode m){
            if(!hideEarlierScenery||!Earlier(s))return;
            var sector=new Sector();
            sectors[s.handle]=sector;
            if(Inside)Hide(s);
            else StartCoroutine(Index(s,sector));
        }
        System.Collections.IEnumerator Index(Scene s,Sector sector){
            // Allow the streamer and encounter to create their dynamic children.
            for(int i=0;i<26;i++)yield return null;
            if(!s.isLoaded||sector.ready)yield break;
            var roots=s.GetRootGameObjects();
            var draw=new List<Renderer>(1024);
            var audioItems=new List<AudioSource>(16);
            int limit=0;
            foreach(var root in roots){
                if(!root)continue;
                if(root.TryGetComponent<VRRacing.Desktop.R164Span>(out var span)){
                    while(span && span.enabled && !span.Complete && !sector.ready)yield return null;
                    if(!s.isLoaded||sector.ready||!root)yield break;
                }
                root.GetComponentsInChildren(true,draw);
                root.GetComponentsInChildren(true,audioItems);
                sector.render.AddRange(draw);sector.sound.AddRange(audioItems);
                if(++limit>=5||draw.Count>=64){
                    limit=0;
                    yield return null;
                    if(!s.isLoaded||sector.ready)yield break;
                }
            }
            sector.ready=true;
            int needed=0;
            foreach(var item in sectors.Values)needed+=item.render.Count;
            if(hidden.Capacity<needed)hidden.Capacity=needed;
        }
        // During the last deep tunnel the bridge is already hidden by
        // OceanTunnelStreamer. Claim its force flags in small batches while
        // the renderer is disabled. Restore on a reverse seek as well as on exit.
        Sector stagedBridge;
        int stageCursor;
        // NEW R14.42. Only retire remote, static bridge meshes on the deep
        // approach. Leave active exceptions, moving renderers and audio for
        // the exact gate frame. A seek back discards both the cursor and list.
        readonly List<Renderer> bridgeCheck=new List<Renderer>(512);
        Vector3 deepEye,firstEye;
        int skipped;
        bool CanUseBridgeIndex(Sector sector,Vector3 entry){
            return sector==stagedBridge && stageCursor>0 &&
                   (entry-deepEye).sqrMagnitude<512f*512f;
        }
        void Coast(Vector3 at){
            if(!hideEarlierScenery||at.x>-8020 || at.y>-38 || at.x< -8920 || Mathf.Abs(at.z+760)>400 || at.y< -280){
                if(stagedBridge!=null)ReleaseStaged();
                return;
            }
            if(stagedBridge==null){
                var bridge=SceneManager.GetSceneByName("Bridge_Standalone");
                if(!bridge.IsValid()||!sectors.TryGetValue(bridge.handle,out var target)||!target.ready)return;
                stagedBridge=target;
                stageCursor=0;firstEye=at;
            }
            if((firstEye-at).sqrMagnitude>1100f*1100f){ReleaseStaged();return;}
            var list=stagedBridge.render;
            deepEye=at;
            int end=Mathf.Min(list.Count,stageCursor+52);
            for(;stageCursor<end;stageCursor++){
                var r=list[stageCursor];
                if(!r)continue;
                if(!r.enabled&&!r.forceRenderingOff){
                    r.forceRenderingOff=true;
                    hidden.Add(r);
                    continue;
                }
                // R09Detail cannot unhide a static piece beyond its largest
                // 1.1 * (1050 + 138 + 25) m range. Allow the rest of the
                // approach, including the portal displacement, before skipping.
                if(r is MeshRenderer && r.forceRenderingOff &&
                   r.bounds.SqrDistance(firstEye)>3100f*3100f){
                    skipped++;
                    continue;
                }
                bridgeCheck.Add(r);
            }
        }
        void ReleaseStaged(){
            stagedBridge=null;stageCursor=skipped=0;bridgeCheck.Clear();
            foreach(var r in hidden)if(r)r.forceRenderingOff=false;
            hidden.Clear();
        }
        void Mask(Renderer r){
            if(!r||r.forceRenderingOff)return;
            r.forceRenderingOff=true;hidden.Add(r);
        }
        void Hide(Scene s,Vector3 entry=default)
        {
            if(!Earlier(s))return;
            if(!sectors.TryGetValue(s.handle,out var sector))
                sectors[s.handle]=sector=new Sector();
            if(!sector.ready){
                sector.render.Clear();sector.sound.Clear();
                foreach(var root in s.GetRootGameObjects()){
                    sector.render.AddRange(root.GetComponentsInChildren<Renderer>(true));
                    sector.sound.AddRange(root.GetComponentsInChildren<AudioSource>(true));
                }
                sector.ready=true;
            }
            // Keep the check for enabled exceptions and late arrivals.
            bool staged=CanUseBridgeIndex(sector,entry);
            if(staged){
                foreach(var r in bridgeCheck)Mask(r);
                VRRacing.Desktop.R161Trace.End("finale.prechecked",VRRacing.Desktop.R161Trace.Now,skipped);
            }
            for(int i=staged?stageCursor:0;i<sector.render.Count;i++)Mask(sector.render[i]);
            foreach(var a in sector.sound){
                if(!a||a.mute)continue;
                a.mute=true;muted.Add(a);
            }
        }
        void Restore()
        {
            ReleaseStaged();
            foreach(var a in muted)if(a)a.mute=false;
            hidden.Clear();muted.Clear();
            if(cam&&Mathf.Approximately(cam.farClipPlane,7400))cam.farClipPlane=before;
            cam=null;
            foreach(var a in new[]{air,road,tram,bell})if(a)a.Stop();
            speed=0;
        }
        void OnDisable()
        {
            SceneManager.sceneLoaded-=Loaded;
            SceneManager.sceneUnloaded-=Forget;
            StopAllCoroutines();sectors.Clear();
            Restore();
            if(local!=null)foreach(var r in local)if(r)r.forceRenderingOff=false;
            wasRunning=Inside=false;
        }
        static void Loop(AudioSource a,float gain)
        {
            a.volume=Mathf.MoveTowards(a.volume,gain,Time.deltaTime*1.4f);
            if(a.volume>.0001f){if(!a.isPlaying&&a.clip)a.Play();}
            else if(a.isPlaying)a.Stop();
        }
        void LateUpdate()
        {
            if(!listenerOverride&&(!ears||!ears.isActiveAndEnabled)&&Time.unscaledTime>=checkTime){
                checkTime=Time.unscaledTime+.75f;
                ears=null;
                foreach(var a in FindObjectsOfType<AudioListener>())if(a.isActiveAndEnabled){ears=a;break;}
            }
            Transform t=listenerOverride?listenerOverride:ears&&ears.isActiveAndEnabled?ears.transform:Camera.main?Camera.main.transform:null;
            if(!t)return;
            Vector3 q=transform.InverseTransformPoint(t.position);
            bool inRange=q.z>28&&q.z<4490&&Mathf.Abs(q.x)<1780&&q.y>-130&&q.y<1750;
            if(!Inside&&!inRange)Coast(t.position);
            if(!wasRunning||inRange!=Inside){
                double t0=VRRacing.Desktop.R161Trace.Now;
                wasRunning=true;Inside=inRange;
                foreach(var r in local)if(r)r.forceRenderingOff=!Inside;
                if(!Inside){Restore();return;}
                VRRacing.Desktop.R161Trace.End("finale.prepared",t0,hidden.Count);
                last=q;
                if(hideEarlierScenery)for(int i=0;i<SceneManager.sceneCount;i++)Hide(SceneManager.GetSceneAt(i),t.position);
                VRRacing.Desktop.R161Trace.End("finale.switch",t0,hidden.Count);
            }
            if(!Inside)return;
            if(!cam||!cam.isActiveAndEnabled){
                if(cam&&Mathf.Approximately(cam.farClipPlane,7400))cam.farClipPlane=before;
                cam=t.GetComponentInParent<Camera>();
                if(!cam)cam=Camera.main;
                if(cam){before=cam.farClipPlane;cam.farClipPlane=Mathf.Max(before,7400);}
            }
            if(Time.deltaTime<=0)return;
            float v=Vector3.Distance(q,last)/Time.deltaTime;
            speed=Mathf.Lerp(speed,v<122?v:0,1-Mathf.Exp(-Time.deltaTime*4));
            float u=Mathf.Clamp01(speed/62);
            Loop(air,volume*(.24f+u*.22f));
            road.pitch=.71f+u*.64f;
            Loop(road,volume*.51f*u);
            Loop(tram,volume*.62f*Mathf.InverseLerp(3570,3740,q.z));
            if(last.z<3345.376f&&q.z>=3345.376f&&Mathf.Abs(q.x-529.534f)<15&&Mathf.Abs(q.y-126)<7&&v<150&&bell.clip){
                bell.volume=.86f*volume;bell.Play();Chimes++;
            }
            last=q;
        }
    }
}
