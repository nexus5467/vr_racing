using UnityEngine;

namespace VRRacing.Desktop
{
    // The gallery and the race each own a short-lived emitter pool. Only the
    // boarding cues are audible while the regular listener is paused.
    [DisallowMultipleComponent]
    public sealed class R148Foley : MonoBehaviour
    {
        static readonly string[] ids={
            "Unlock","Handle","Open","Close","Belt","Sweep","Radio",
            "Step1","Step2","Step3","Electric","Twelve","Eight","Four","Six"
        };
        // Catalogue slots, in the showroom order rather than the legacy IDs.
        static readonly int[] starter={11,12,10,11,13,13,14,12,14,13,14,12};
        static readonly float[] gains={
            .32f,.37f,.40f,.54f,.39f,.109f,.198f,
            .22f,.22f,.22f,.305f,.39f,.39f,.39f,.39f
        };
        readonly AudioClip[] clips=new AudioClip[ids.Length];
        readonly AudioSource[] emitters=new AudioSource[5];
        int head,step;
        R09Soundscape mix;
        float level;
        const string Pref="VRRacing.R09.";

        void Awake()
        {
            mix=FindObjectOfType<R09Soundscape>();
            level=Mathf.Clamp01(PlayerPrefs.GetFloat(Pref+"accents",.53f));
            for(int i=0;i<clips.Length;i++){
                var clip=Resources.Load<AudioClip>("R148"+ids[i]);
                clips[i]=clip;
                if(!clip){Debug.LogWarning("R148 missing sound "+ids[i]);continue;}
                if(clip.loadState==AudioDataLoadState.Unloaded)clip.LoadAudioData();
            }
            for(int i=0;i<emitters.Length;i++){
                var obj=new GameObject("R148 boarding "+i);
                obj.transform.SetParent(transform,false);
                var s=emitters[i]=obj.AddComponent<AudioSource>();
                s.playOnAwake=false;
                s.loop=false;
                s.priority=56;
                s.dopplerLevel=0;
                s.rolloffMode=AudioRolloffMode.Linear;
                s.minDistance=1.45f;
                s.maxDistance=12f;
                s.reverbZoneMix=0;
                s.ignoreListenerPause=true;
            }
        }

        public void Play(string cue,int slot,Vector3 world)
        {
            int id;
            switch(cue){
                case "unlock":id=0;break;
                case "handle":id=1;break;
                case "open":id=2;break;
                case "close":id=3;break;
                case "belt":id=4;break;
                case "sweep":id=5;break;
                case "radio":
                    if(mix?!mix.MusicOn:PlayerPrefs.GetInt(Pref+"on",1)==0)return;
                    id=6;break;
                case "step":id=7+step;step=(step+1)%3;break;
                case "ignition":id=slot>=0&&slot<starter.Length?starter[slot]:11;break;
                default:return;
            }
            var clip=clips[id];
            float fx=mix?mix.FXLevel:level;
            if(!clip||fx<=.001f)return;
            var s=emitters[head];
            head=(head+1)%emitters.Length;
            s.Stop();
            s.transform.position=world;
            s.clip=clip;
            s.pitch=1f;
            s.spatialBlend=id<=3?.79f:id>=7&&id<=9?.51f:.24f;
            s.spread=id==3?53:28;
            // Match the default FX slider. Above default keep some headroom
            // for the original engine bed when it comes in under the starter.
            s.volume=gains[id]*Mathf.Lerp(0,1.38f,Mathf.Pow(fx,.5f));
            s.Play();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            Debug.Log(System.FormattableString.Invariant($"R148 foley cue={cue} slot={slot} name={clip.name} t={Time.unscaledTime:F3} real={Time.realtimeSinceStartup:F3} seconds={clip.length:F3} gain={s.volume:F4} paused={AudioListener.pause}"));
#endif
        }

        void OnDisable()
        {
            foreach(var s in emitters)if(s)s.Stop();
        }

        void OnDestroy()
        {
            foreach(var s in emitters)if(s)Destroy(s.gameObject);
        }
    }
}
