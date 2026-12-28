using UnityEngine;

namespace VRRacing.Desktop
{
    // The three escort calls and the main call share a single vocal space.
    // A separate pressure wash follows the primary across the driver's roof.
    internal sealed class R145Calls
    {
        sealed class Voice
        {
            public AudioSource source;
            public float left, logAt, baseSpread, range, rate, nominal, age, body, weight;
            public string name;
        }

        readonly Voice escort=new Voice(), trench=new Voice(), wake=new Voice();
        readonly AudioClip[] clips=new AudioClip[5];
        readonly string[] names={"R145Reef","R145Answer","R145Arc","R145Trench","R145Wake"};
        int fired;
        readonly AudioClip[] staged=new AudioClip[5];
        ResourceRequest request;
        int next;
        // Single-flight I/O well before the ocean scene loads. Do not start
        // simultaneous decompression jobs or create any audio sources early.
        public void Prepare()
        {
            if(next>=staged.Length)return;
            if(request==null){
                request=Resources.LoadAsync<AudioClip>(names[next]);
                request.priority=-10;
                return;
            }
            if(!request.isDone)return;
            var c=request.asset as AudioClip;
            staged[next++]=c;
            request=null;
            if(c&&c.loadState==AudioDataLoadState.Unloaded)c.LoadAudioData();
        }
        float route, previous, speed, proximityA, proximityB;
        bool entered;
        public int Count {get;private set;}
        public float CabinMix {get;private set;}
        public float CallBearing {get;private set;}
        public float CallLevel {get;private set;}
        public float Envelope {get;private set;}
        public float CallDistance {get;private set;}
        float enclosure;
        Vector3 earRight,earPoint;
        void Measure(Voice v)
        {
            var source=v.source;
            if(!source||v.left<=0||source.volume<=CallLevel)return;
            var ray=source.transform.position-earPoint;
            CallLevel=source.volume;Envelope=v.weight;
            CallDistance=ray.magnitude;
            CallBearing=Vector3.Dot(earRight,ray)/Mathf.Max(CallDistance,.01f);
        }

        static void Place(Voice voice,Transform host,float spread,int priority)
        {
            if(!host)return;
            var s=host.gameObject.AddComponent<AudioSource>();
            s.playOnAwake=false;
            s.loop=false;
            s.spatialBlend=.96f;
            s.spread=spread; voice.baseSpread=spread;
            s.priority=priority;
            s.dopplerLevel=0;
            // Proximity and attenuation are applied once in Tick. Keep the
            // engine's linear curve flat across the whole audible range.
            s.rolloffMode=AudioRolloffMode.Linear;
            s.minDistance=880;
            s.maxDistance=1000;
            s.volume=0;
            s.reverbZoneMix=0;
            voice.source=s;
        }

        public void Bind(Transform companion,Transform primary)
        {
            Clear();
            for(int i=0;i<clips.Length;i++){
                var c=staged[i]?staged[i]:Resources.Load<AudioClip>(names[i]);
                clips[i]=c;
                if(!c){Debug.LogWarning("R145 missing "+names[i]);continue;}
                if(c.loadState==AudioDataLoadState.Unloaded)c.LoadAudioData();
            }
            Place(escort,companion,29,67);
            Place(trench,primary,38,57);
            Place(wake,primary,24,73);
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        AudioListener listener;
        float nextListener;
#endif

        void Log(Voice voice,bool start)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if(!listener||!listener.isActiveAndEnabled){
                if(Time.time>=nextListener){
                    nextListener=Time.time+.75f;
                    listener=Object.FindObjectOfType<AudioListener>();
                }
            }
            var s=voice.source;
            float pan=0;
            if(listener){
                var ear=listener.transform;
                var ray=s.transform.position-ear.position;
                pan=Vector3.Dot(ear.right,ray.normalized)*s.spatialBlend;
            }
            string kind=start?"call":"voice";
            Debug.Log(System.FormattableString.Invariant($"R145 {kind} name={voice.name} x={route:F2} world={Time.time:F3} gain={s.volume:F4} pan={pan:F3} pitch={s.pitch:F3}"));
#else
            if(start)Debug.Log("R145 call "+voice.name);
#endif
        }

        void End(Voice v)
        {
            if(v.source&&v.left>0){
                v.source.volume=0;
                Log(v,false);
                v.source.Stop();
            }
            v.left=v.age=v.body=v.weight=0;
        }

        void Trigger(int index,Voice v,float pitch,float gain)
        {
            fired|=1<<index;
            var clip=clips[index];
            if(!clip||!v.source||!v.source.isActiveAndEnabled)return;
            End(v);
            v.name=names[index];
            var s=v.source;
            s.clip=clip;
            // NEW R14.46. Keep the five existing waveforms. A restrained
            // throat descent develops as the call unfolds. The wash has
            // its own transient and keeps its original pitch.
            pitch*=v==trench?.967f:v==escort?.981f:1f;
            s.pitch=pitch;v.nominal=pitch;v.range=-1;v.rate=0;
            v.age=v.weight=0;v.body=gain;
            s.volume=0;
            s.spread=v.baseSpread;
            v.left=clip.length/pitch;
            v.logAt=Time.time+.10f;
            s.Play();
            Log(v,true);
            Count++;
        }

        void Follow(Voice v,float gain,float dt,Vector3 listener)
        {
            if(!v.source||v.left<=0)return;
            if(v.left<=dt){End(v);return;}
            // NEW R14.39. Estimate the closing speed in the listener frame.
            // Keep the voice anchored to the creature. Let the built-in 3D
            // panner resolve both ears, without applying a second Doppler shift.
            float range=Vector3.Distance(listener,v.source.transform.position);
            float rate=v.range<0 ? 0 : (v.range-range)/dt;
            if(Mathf.Abs(rate)>160)rate=0;
            v.range=range;
            v.rate=Mathf.Lerp(v.rate,rate,1-Mathf.Exp(-dt*4.2f));
            float close=1-Ease(36,216,range);
            // A distant call has a narrow bearing. Near the roof the rush
            // occupies more of the field than the throat of either animal.
            float width=v.baseSpread-10f+close*(v==wake?51f:23f)+enclosure*11f;
            if(Mathf.Abs(width-v.source.spread)>.42f)v.source.spread=width;
            v.age+=dt;
            float descent=v==wake?0:Ease(.12f,1.24f,v.age)*(v==trench?.023f:.013f);
            float breath=v==wake?0:Mathf.Sin(v.age*(v==trench?2.16f:2.57f));
            float shift=1+Mathf.Clamp(v.rate/1490f,-.026f,.026f)-descent+.003f*breath;
            if(Mathf.Abs(v.nominal*shift-v.source.pitch)>.0005f)v.source.pitch=v.nominal*shift;
            v.left-=dt*shift;
            var s=v.source;
            float attack=Ease(0,v==wake?.23f:v==trench?.49f:.35f,v.age);
            float release=Ease(0,v==wake?.34f:.53f,v.left);
            v.weight=attack*release*(v==wake?1:.956f+.044f*breath);
            // Body transmission favours the low pressure wash. Leave the
            // spatial path on the animal even when listening from the cabin.
            gain*=1-enclosure*(v==wake?.08f:v==trench?.17f:.24f);
            gain*=.80f+.20f*close;
            // Filter the gain before the envelope. A long frame cannot
            // turn a single sample of a quiet voice into a full-level peak.
            v.body=Mathf.Lerp(v.body,gain,1-Mathf.Exp(-dt*9f));
            float goal=v.body*v.weight;
            s.volume=Mathf.Min(goal,s.volume+Mathf.Min(.077f,dt*1.55f));
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if(Time.time>=v.logAt){
                v.logAt+=.10f;
                Log(v,false);
            }
#endif
        }

        // A passed window is retired, even if the car entered the ocean late.
        // Reversing across its threshold cannot retrigger a stationary roar.
        bool Window(int index,float from,float until)
        {
            int bit=1<<index;
            if((fired&bit)!=0||route<from)return false;
            if(route>until){fired|=bit;return false;}
            return speed>.7f;
        }

        static float Ease(float a,float b,float x)
        {
            return Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,x));
        }

        static float Range(Voice v,Vector3 driver)
        {
            return v.source?1-Ease(240,820,Vector3.Distance(v.source.transform.position,driver)):0;
        }

        public void Tick(Vector3 driver,float dt,float nearA,float nearB,float mix,
                         Transform ear,bool inside,bool open)
        {
            if(dt<=0)return;
            float x=-driver.x;
            if(x<4360||x>8690){
                if(entered)ResetRun();
                return;
            }
            if(entered&&Mathf.Abs(x-previous)>395)ResetRun();
            route=x;
            earPoint=ear.position;earRight=ear.right;
            CabinMix=Mathf.Lerp(CabinMix,inside?1:0,entered?1-Mathf.Exp(-dt*7):1);
            enclosure=CabinMix*(open?.48f:1f);
            float blend=1-Mathf.Exp(-dt*5f);
            speed=entered?Mathf.Lerp(speed,Mathf.Clamp((x-previous)/dt,-90,150),blend):0;
            previous=x;
            entered=true;
            proximityA=Mathf.Lerp(proximityA,Mathf.Clamp01(nearA),blend);
            proximityB=Mathf.Lerp(proximityB,Mathf.Clamp01(nearB),blend);
            float gate=Mathf.Clamp01(mix)*(1-Ease(8520,8680,x));
            float farA=Range(escort,earPoint),farB=Range(trench,earPoint);
            float a=gate*(.29f+.24f*proximityA)*farA*(1-Ease(7490,7660,x));
            float b=gate*(.39f+.24f*proximityB)*farB;
            float c=gate*(.18f+.19f*proximityB)*farB;
            // Leave headroom for the engine and ease the bellow under the rush.
            if(wake.left>0)b*=.68f;
            Follow(escort,a,dt,earPoint);
            Follow(trench,b,dt,earPoint);
            Follow(wake,c,dt,earPoint);
            if(x>=7660)End(escort);
            if(Window(0,5340-60*proximityA,5620))Trigger(0,escort,1.013f,a);
            if(Window(1,6290-70*proximityA,6560))Trigger(1,escort,.97f,a);
            if(Window(2,7180-70*proximityA,7360))Trigger(2,escort,.99f,a);
            if(Window(3,7820-65*proximityB,8120))Trigger(3,trench,.981f,b);
            if(Window(4,8485-55*proximityB,8540))Trigger(4,wake,1.02f,c);
            Envelope=CallLevel=CallBearing=CallDistance=0;
            Measure(escort);Measure(trench);Measure(wake);
        }

        public void ResetRun()
        {
            End(escort);End(trench);End(wake);
            entered=false;
            Count=fired=0;
            CabinMix=enclosure=Envelope=CallLevel=CallBearing=CallDistance=0;
            route=previous=speed=proximityA=proximityB=0;
        }

        static void Release(Voice v)
        {
            if(v.source)Object.Destroy(v.source);
            v.source=null;
        }

        public void Clear()
        {
            ResetRun();
            Release(escort);Release(trench);Release(wake);
            for(int i=0;i<clips.Length;i++)clips[i]=null;
        }
    }
}
