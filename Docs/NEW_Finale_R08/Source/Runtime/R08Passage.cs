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
        void OnEnable(){SceneManager.sceneLoaded+=Loaded;}
        void Loaded(Scene s,LoadSceneMode m){if(Inside&&hideEarlierScenery)Hide(s);}
        void Hide(Scene s)
        {
            if(s.name!="Ocean_Tunnel_Track"&&s.name!="Bridge_Standalone")return;
            foreach(var root in s.GetRootGameObjects()){
                foreach(var r in root.GetComponentsInChildren<Renderer>(true)){
                    if(!r||r.forceRenderingOff)continue;
                    r.forceRenderingOff=true;hidden.Add(r);
                }
                foreach(var a in root.GetComponentsInChildren<AudioSource>(true)){
                    if(!a||a.mute)continue;
                    a.mute=true;muted.Add(a);
                }
            }
        }
        void Restore()
        {
            foreach(var r in hidden)if(r)r.forceRenderingOff=false;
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
            if(!wasRunning||inRange!=Inside){
                wasRunning=true;Inside=inRange;
                foreach(var r in local)if(r)r.forceRenderingOff=!Inside;
                if(!Inside){Restore();return;}
                last=q;
                if(hideEarlierScenery)for(int i=0;i<SceneManager.sceneCount;i++)Hide(SceneManager.GetSceneAt(i));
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
