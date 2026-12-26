using System;
using UnityEngine;

namespace VRRacing.Desktop
{
    // A dedicated stereo carrier, independent of the listener, engine and wheel sounds.
    // The control thread publishes target levels and event counters only.
    [DisallowMultipleComponent]
    public sealed class R161FlightAudio:MonoBehaviour
    {
        public int Launches {get;private set;}
        public int Landings {get;private set;}
        public float Wind=>synth.envelope;
        public float Peak=>synth.peak;
        public AudioSource Source {get;private set;}
        AudioClip carrier;
        readonly R161FlightNoise synth=new R161FlightNoise();
        float remaining;
        bool inFlight,paused;
        public static R161FlightAudio Fit(Transform host)
        {
            if(!host)return null;
            var old=host.GetComponentInChildren<R161FlightAudio>(true);
            if(old)return old;
            var go=new GameObject("R161 Air and suspension");
            go.transform.SetParent(host,false);
            var s=go.AddComponent<AudioSource>();
            s.playOnAwake=false;s.loop=true;s.volume=1;s.priority=56;
            s.spatialBlend=0;s.dopplerLevel=0;s.reverbZoneMix=0;
            var a=go.AddComponent<R161FlightAudio>();
            a.Source=s;
            a.Configure(false);
            return a;
        }
        void Configure(bool changed)
        {
            if(!Source)return;
            Source.Stop();if(carrier)Destroy(carrier);
            synth.rate=Mathf.Clamp(AudioSettings.outputSampleRate,8000,192000);
            carrier=AudioClip.Create("R161 wind carrier",2048,2,synth.rate,false);
            Source.clip=carrier;
            if(remaining>0&&!paused)Source.Play();
        }
        void OnEnable(){AudioSettings.OnAudioConfigurationChanged+=Configure;}
        void OnDisable(){AudioSettings.OnAudioConfigurationChanged-=Configure;ResetFlight();}
        void OnDestroy(){if(carrier)Destroy(carrier);}
        static float Level(float v)=>Mathf.Clamp01(Mathf.Abs(v)*.02f);
        public void Launch(float speedMps)
        {
            if(inFlight||!isActiveAndEnabled)return;
            inFlight=true;Launches++;
            synth.release=.5f+.5f*Level(speedMps);synth.launch++;
            SetFlight(1,speedMps);
        }
        public void SetFlight(float air01,float speedMps)
        {
            synth.target=Mathf.Clamp01(air01)*(.23f+.77f*Level(speedMps));
            if(synth.target<=0||!isActiveAndEnabled)return;
            remaining=1.3f;
            if(!paused&&!Source.isPlaying)Source.Play();
        }
        public void Land(float impactMps)
        {
            if(!inFlight)return;
            Landings++;inFlight=false;remaining=1.3f;
            synth.target=0;synth.hit=.34f+.66f*Mathf.Clamp01(Mathf.Abs(impactMps)/6f);
            synth.land++;
            if(!paused&&!Source.isPlaying)Source.Play();
        }
        public void ResetFlight()
        {
            inFlight=false;remaining=0;paused=false;
            synth.target=synth.peak=synth.envelope=0;synth.reset++;
            if(Source)Source.Stop();
        }
        void Update()
        {
            if(remaining<=0)return;
            bool freeze=Time.timeScale<=0;
            if(freeze!=paused){
                paused=freeze;
                if(freeze)Source.Pause();else if(!Source.isPlaying)Source.UnPause();
            }
            if(!paused&&(remaining-=Time.deltaTime)<=0)ResetFlight();
        }
        void OnAudioFilterRead(float[] samples,int channels){synth.Render(samples,channels);}
    }

    internal sealed class R161FlightNoise
    {
        internal volatile int rate=48000,launch,land,reset;
        internal volatile float target,hit,release,peak,envelope;
        int lastReset,lastLaunch,lastLand;
        uint rng=0x4ba11e;
        float rumble,air,whistle,side,sideLow,wind,hiss,tire,panel,spring,second,ph,ph2;
        float Noise(){
            unchecked{rng=rng*1664525u+1013904223u;}
            return (rng>>8)*(1f/8388608)-1f;
        }
        static float Fall(float dt,float k)=>(float)Math.Exp(-dt*k);
        internal void Render(float[] data,int channels)
        {
            if(channels<=0||data.Length==0)return;
            int hz=rate,r=reset;
            if(lastReset!=r){
                lastReset=r;
                rumble=air=whistle=side=sideLow=wind=hiss=tire=panel=spring=second=ph=ph2=0;
            }
            if(lastLaunch!=launch){lastLaunch=launch;hiss=release;}
            if(lastLand!=land){lastLand=land;tire=panel=spring=hit;second=0;ph=ph2=0;}
            float dt=1f/hz,goal=target;
            float rise=1-Fall(dt,goal>wind?16:22);
            float a=1-Fall(dt,640),b=1-Fall(dt,4700),c=1-Fall(dt,19300);
            float bleed=Fall(dt,10),quick=Fall(dt,63),decay=Fall(dt,14);
            float ring=Fall(dt,23),high=0;
            for(int i=0;i+channels<=data.Length;i+=channels){
                float rnd=Noise(),lr=Noise();
                wind+=rise*(goal-wind);
                rumble+=a*(rnd-rumble);air+=b*(rnd-air);whistle+=c*(rnd-whistle);
                side+=b*(lr-side);sideLow+=a*(lr-sideLow);
                // A wide pressure wash, a short extension noise, then the two
                // damped modes of the tyre and undertray on compression.
                float mono=wind*(.29f*rumble+.095f*(air-rumble))+.088f*hiss*(whistle-air);
                float spread=(.044f*wind+.024f*hiss)*(side-sideLow);
                if(spring>.00005f){
                    ph+=dt*(359+145*spring);ph2+=dt*(713+182*panel);
                    float bump=(float)Math.Sin(ph)*spring;
                    float chassis=(float)Math.Sin(ph2)*panel;
                    second+=dt*31*(spring-second);
                    mono+=.169f*bump+.061f*chassis+.074f*tire*(rnd-air)+.081f*second*air;
                }
                tire*=quick;panel*=ring;spring*=decay;hiss*=bleed;
                float l=mono+spread,rr=mono-spread;
                high=Math.Max(high,Math.Max(Math.Abs(l),Math.Abs(rr)));
                data[i]=channels>1?l:mono;
                if(channels>1)data[i+1]=rr;
                for(int j=2;j<channels;j++)data[i+j]=0;
            }
            peak=high;envelope=wind;
        }
    }
}
