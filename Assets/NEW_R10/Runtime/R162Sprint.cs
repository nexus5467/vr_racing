using UnityEngine;

namespace VRRacing.Desktop
{
    // NEW R14.26: five distinct engine recordings from the player banks.
    // Source positions follow the individual cars, including vertical movement.
    [DefaultExecutionOrder(1978)]
    public sealed class R162Sprint : MonoBehaviour
    {
        const float Line=3345.376f;
        readonly AudioSource[] voices=new AudioSource[7];
        readonly float[] distance=new float[7];
        R09Soundscape mix;
        R160Quality display;
        PlayerVehicleSwitcher roster;
        readonly AudioClip[] tones=new AudioClip[5];
        // Impacts, including light rubs, are now owned by R166Impact.
        public int BrushSounds=>0;
        public int VoiceCount=>voices.Length;
        public AudioClip Recording(int i)=>(uint)i<voices.Length&&voices[i]?voices[i].clip:null;
        public int Banks {get;private set;}
        bool live;
        int heat=-1;
        float lastZ;
        public int Position {get;private set;}
        public int Crossings {get;private set;}
        public int Audible {get;private set;}
        public float FinishTime {get;private set;}
        public float Gap {get;private set;}
        void Start(){
            display=GetComponent<R160Quality>();
            roster=FindObjectOfType<PlayerVehicleSwitcher>();
            mix=FindObjectOfType<R09Soundscape>();
            for(int i=0;i<voices.Length;i++){
                var go=new GameObject("R162 pass "+i);
                go.transform.SetParent(transform,false);
                var s=voices[i]=go.AddComponent<AudioSource>();
                int slot=R162Rivals.SlotFor(i);
                if(i==3||i==4)s.clip=tones[i-2];
                else{
                    var bank=R158Samples.Fetch(slot);
                    if(bank!=null){s.clip=tones[i<3?i:i-2]=bank.RivalClip(slot);Banks++;}
                }
                s.playOnAwake=false;s.loop=true;s.volume=0;s.priority=142;
                s.spatialBlend=1;s.rolloffMode=AudioRolloffMode.Linear;
                s.minDistance=3;s.maxDistance=72;s.dopplerLevel=0;
            }
        }
        void Silence(){
            if(!live)return;
            foreach(var v in voices)if(v){v.Stop();v.volume=0;}
            Audible=0;live=false;
        }
        void LateUpdate(){
            var rivals=R162Rivals.Current;
            var ride=R161Flight.Current;
            if(!roster||!roster.CurrentCar||!rivals||!rivals.Running||!ride||!ride.Frame){
                Silence();return;
            }
            float dt=Time.deltaTime;
            if(dt<=0 || AudioListener.pause)return;
            var root=ride.Frame;
            Vector3 p=root.InverseTransformPoint(roster.CurrentCar.transform.position);
            bool entered=!live||heat!=rivals.RaceNumber;
            if(entered){
                Position=0;Gap=0;FinishTime=-1;
                heat=rivals.RaceNumber;lastZ=p.z;live=true;
            }
            float fx=mix?mix.FXLevel:.53f;
            float reach=R160Quality.Tier==0?36:65;
            float fieldGain=rivals.Count>5?.704f:rivals.Count>3?.82f:1;
            Audible=0;
            for(int i=0;i<voices.Length;i++){
                var s=voices[i];
                if(i>=rivals.Count||!rivals.Visible(i)||!s.clip){
                    if(s.isPlaying){s.Stop();s.volume=0;}
                    distance[i]=0;continue;
                }
                Vector3 car=rivals.LocalPosition(i);
                float d=Vector3.Distance(car,p);
                float close=(distance[i]<=0||entered||R164Course.Relocated)?0:Mathf.Clamp((distance[i]-d)/dt,-38,38);
                distance[i]=d;
                if(d>=reach+3||fx<=0){
                    if(s.isPlaying){s.Stop();s.volume=0;}
                    continue;
                }
                float speed=rivals.Speed(i);
                s.transform.position=rivals.WorldPosition(i)+Vector3.up*.47f;
                int action=rivals.ActionCode(i);
                float voice=i==0?1.02f:i==1?.91f:i==3?.98f:i==4?1.13f:i==5?1.044f:i==6?.948f:1.07f;
                float pitch=(.62f+speed*.0103f)*voice*(1+close*.0023f);
                if(action==1)pitch*=1.055f;
                if(action==3||action==5)pitch*=.93f;
                if(rivals.Airborne(i))pitch*=1.12f;
                s.pitch=Mathf.Lerp(s.pitch,pitch,Mathf.Min(1,dt*12));
                float gain=(1-Mathf.SmoothStep(0,1,Mathf.Clamp01((d-5)/(reach-5))))*
                    (mix&&mix.Cabin?.18f:.25f)*fx*Mathf.Clamp01(speed/12)*fieldGain;
                s.volume=Mathf.MoveTowards(s.volume,gain,dt*.82f);
                if(gain<=.0005f&&s.volume<=.0005f){if(s.isPlaying)s.Stop();continue;}
                if(!s.isPlaying&&gain>.0005f){s.timeSamples=(7919*i+913)%s.clip.samples;s.Play();}
                if(s.isPlaying&&s.volume>.0005f)Audible++;
            }
            if(Position==0 && lastZ<Line && p.z>=Line && p.z-lastZ<8 && Mathf.Abs(p.x-529.534f)<15 && Mathf.Abs(p.y-126)<7){
                FinishTime=Time.time-dt*(p.z-Line)/(p.z-lastZ);
                Position=1;Crossings++;
                float leading=FinishTime;
                for(int i=0;i<rivals.Count;i++){
                    float crossing=rivals.FinishTime(i);
                    if(crossing>=0&&crossing<FinishTime){Position++;leading=Mathf.Min(leading,crossing);}
                }
                Gap=FinishTime-leading;
                if(display&&!R164Race.Current)display.Notify("ISLAND   /   P"+Position+" of "+(rivals.Count+1)+(Position==1?"   WIN":$"   +{Gap:F2} s"));
            }
            lastZ=p.z;
        }
        void OnDisable(){Silence();}
        void OnDestroy(){
            foreach(var t in tones)if(t)Destroy(t);
        }
    }
}
