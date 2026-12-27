using UnityEngine;

namespace VRRacing.Desktop
{
    // NEW R14.31. The selected car already samples all four contact patches
    // at physics cadence. Keep valve state there; only sound is frame based.
    // Rear handbrake, start lock, air and relocation never enter this loop.
    [DisallowMultipleComponent]
    public sealed class R171ABS : MonoBehaviour
    {
        struct Channel
        {
            public float film,cap,hold,cooldown,ratio,lockRatio;
            public bool reducing;
            public void Open(){
                cap=hold=cooldown=lockRatio=0;
                reducing=false;ratio=1;
            }
        }
        static readonly Channel[] circuit=new Channel[4];
        static PG.CarController owner;
        static bool skimming;
        static float level;
        public static float Pulse {get;private set;}
        public static float Hydro {get;private set;}
        public static float PeakHydro {get;private set;}
        public static float PeakPulse {get;private set;}
        public static int Releases {get;private set;}
        public static int Skims {get;private set;}
        public static int Clicks {get;private set;}
        public static float Kick {get;private set;}
        public static float HydroAt(int i)=>(uint)i<4?circuit[i].film:0;
        // Ratio of brake torque after pressure limiting to the incoming
        // PG torque this tick. One = no trimming, including pedal released.
        public static float PressureAt(int i)=>(uint)i<4?circuit[i].ratio:1;
        public static float LockAt(int i)=>(uint)i<4?circuit[i].lockRatio:0;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Boot(){Select(null);}
        internal static void Select(PG.CarController vehicle){
            owner=vehicle;
            PeakPulse=PeakHydro=0;Releases=Skims=Clicks=0;
            ResetContact();
        }
        static void ResetContact(){
            for(int i=0;i<4;i++){circuit[i].Open();circuit[i].film=0;}
            skimming=false;Pulse=Hydro=Kick=level=0;
        }
        internal static bool Owns(PG.CarController c){
            return owner==c&&c.CurrentSpeed>=4f&&!c.FlightHold&&!c.InHandBrake&&
                !R164Course.Relocated&&c.CurrentGear>=0&&!c.BlockControl;
        }

        // Pure per-wheel state. The ramp is a gameplay calibration in m/s.
        // Lower load and poorer tread evacuation bring the onset forward.
        internal static float Film(int i,float speed,float pump,float depth,float load,float dt){
            ref var w=ref circuit[i];
            float threshold=pump*Mathf.Clamp(.84f+.16f*load,.85f,1.12f);
            float v=speed/threshold;
            float target=R169Thermal.Ramp(21f,39f,v)*R169Thermal.Ramp(.235f,.88f,depth);
            // Short water wedge build-up; the tread needs longer to reattach.
            float tau=target>w.film?.038f:.105f;
            w.film+=(target-w.film)*(dt/(tau+dt));
            if(w.film<.0001f)w.film=0;
            return w.film;
        }
        internal static void ClearFilm(int i){circuit[i].film=0;}
        internal static bool Begin(PG.CarController car,bool cut,float dt){
            if(cut){ResetContact();return false;}
            level=0;
            Pulse=Mathf.Max(0,Pulse-4.8f*dt);
            Kick=Mathf.Max(0,Kick-18f*dt);
            return car.CurrentBrake>.045f&&Owns(car);
        }
        internal static void Free(int i){circuit[i].Open();}
        // Lock estimate uses the projected local speed of this contact, not
        // vehicle centre speed. An accelerating/spinning wheel cannot trigger ABS.
        internal static float Limit(int i,float incoming,float nominal,float roll,float tread,
                                    float normalizedSlip,float load,bool soft,float dt){
            ref var w=ref circuit[i];
            if(roll<4f||incoming<=0||nominal<=1||load<.035f){w.Open();return incoming;}
            float slip=w.lockRatio=Mathf.Clamp01((roll-tread)/roll);
            float risk=slip/(.185f-.052f*w.film);
            // UVCP's WheelCollider slip convention varies with its friction
            // curve. Require a real tread speed deficit before using it.
            if(slip>.047f)risk=Mathf.Max(risk,normalizedSlip/(1.09f-.11f*w.film));
            w.cooldown=Mathf.Max(0,w.cooldown-dt);
            w.hold=Mathf.Max(0,w.hold-dt);
            if(risk>1&&incoming>.075f*nominal&&w.cooldown<=0){
                float amount=Mathf.Clamp01((risk-1)*.65f);
                float relief=Mathf.Lerp(.09f,soft?.36f:.44f,amount);
                w.cap=incoming*(1-relief);
                w.hold=.017f+.012f*amount;
                w.cooldown=Mathf.Lerp(.073f,.042f,amount);
                w.reducing=true;
                Releases++;
                float pulse=.34f+.66f*amount;
                Kick=Mathf.Max(Kick,pulse);
                Pulse=Mathf.Max(Pulse,pulse);
                PeakPulse=Mathf.Max(PeakPulse,Pulse);
            }
            else if(w.reducing&&w.hold<=0){
                if(risk<.98f)w.cap+=nominal*dt*(risk<.72f?1.84f:.78f);
                if(w.cap>=incoming)w.reducing=false;
            }
            float torque=w.reducing?Mathf.Min(w.cap,incoming):incoming;
            w.ratio=torque/incoming;
            return torque;
        }
        internal static void End(){
            for(int i=0;i<4;i++)level=Mathf.Max(level,circuit[i].film);
            Hydro=level;PeakHydro=Mathf.Max(PeakHydro,level);
            if(!skimming&&level>.14f){skimming=true;Skims++;}
            if(level<.055f)skimming=false;
        }

        // Solenoid contact followed by a short damped return. No camera
        // oscillation, controller vibration, per-axle audio object or music.
        AudioSource valve;
        R09Soundscape mix;
        XrViewDirector view;
        PG.CarController car;
        float next;
        int last;
        void Start(){
            car=GetComponent<PG.CarController>();
            mix=FindObjectOfType<R09Soundscape>();
            view=FindObjectOfType<XrViewDirector>();
            var root=new GameObject("R171 ABS modulator");
            root.transform.SetParent(transform,false);
            root.transform.localPosition=new Vector3(0,.37f,.6f);
            valve=root.AddComponent<AudioSource>();
            valve.playOnAwake=false;valve.loop=false;valve.spatialBlend=.64f;
            valve.priority=103;valve.dopplerLevel=0;valve.spread=56;valve.minDistance=1.6f;
            valve.maxDistance=9;
            var clip=AudioClip.Create("R171 valve",1320,1,24000,false);
            var pcm=new float[1320];
            uint seed=3931u;
            float s=0;
            for(int n=0;n<pcm.Length;n++){
                seed=unchecked(1664525u*seed+1013904223u);
                s+=.29f*((seed>>8)*(1f/8388608f)-1-s);
                float t=n/24000f;
                float ring=.37f*Mathf.Sin(1060*t)+.24f*Mathf.Sin(2621*t);
                float ret=t-.018f;
                pcm[n]=(ring+.5f*s)*Mathf.Exp(-117*t)*Mathf.Min(1,n/20f)+
                    (ret>0?.29f*Mathf.Sin(1474*ret)*Mathf.Exp(-149*ret):0);
            }
            clip.SetData(pcm,0);valve.clip=clip;
        }
        void LateUpdate(){
            if(!valve||owner!=car||Releases==last)return;
            last=Releases;
            if(Pulse<.03f||Time.time<next||AudioListener.pause||Time.timeScale<=0)return;
            next=Time.time+.055f;
            float gain=mix?mix.FXLevel:.55f;
            valve.volume=gain*(.13f+.11f*Pulse)*(mix&&mix.Cabin?1:.48f)*(view&&view.XrActive?.78f:1);
            valve.pitch=.94f+.13f*Pulse;valve.Play();Clicks++;
        }
        void OnDisable(){
            if(valve)valve.Stop();
            last=0;next=0;
        }
        void OnDestroy(){if(valve&&valve.clip)Destroy(valve.clip);}
    }
}
