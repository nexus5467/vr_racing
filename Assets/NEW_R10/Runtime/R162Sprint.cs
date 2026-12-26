using UnityEngine;

namespace VRRacing.Desktop
{
    // Three mono engine beds share a short, seamless, generated exhaust loop.
    // Source positions follow the individual cars, including vertical movement.
    [DefaultExecutionOrder(1978)]
    public sealed class R162Sprint : MonoBehaviour
    {
        const float Line=3345.376f;
        readonly AudioSource[] voices=new AudioSource[3];
        readonly float[] distance=new float[3];
        R09Soundscape mix;
        R160Quality display;
        PlayerVehicleSwitcher roster;
        AudioClip tone;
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
            const int hz=24000;
            var pcm=new float[hz];
            uint state=61438;
            float diffuse=0;
            for(int j=0;j<pcm.Length;j++){
                state=unchecked(1664525u*state+1013904223u);
                float a=j*(2*Mathf.PI/hz);
                diffuse+=(state*(2f/uint.MaxValue)-1-diffuse)*.198f;
                float phase=126*a+.08f*Mathf.Sin(a*3)+.04f*Mathf.Sin(a*5);
                float exhaust=.34f*Mathf.Sin(phase)+.21f*Mathf.Sin(phase*2+.73f)+
                    .114f*Mathf.Sin(phase*3)-.048f*Mathf.Sin(phase*5);
                pcm[j]=exhaust*(.84f+.11f*Mathf.Sin(21*a))+diffuse*.26f*Mathf.Min(1,Mathf.Min(j,hz-j)*.006f);
            }
            tone=AudioClip.Create("R162 rival exhaust",hz,1,hz,false);
            tone.SetData(pcm,0);
            for(int i=0;i<voices.Length;i++){
                var go=new GameObject("R162 pass "+i);
                go.transform.SetParent(transform,false);
                var s=voices[i]=go.AddComponent<AudioSource>();
                s.clip=tone;s.playOnAwake=false;s.loop=true;s.volume=0;s.priority=142;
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
            Audible=0;
            for(int i=0;i<3;i++){
                var s=voices[i];
                Vector3 car=rivals.LocalPosition(i);
                float d=Vector3.Distance(car,p);
                float close=entered?0:Mathf.Clamp((distance[i]-d)/dt,-38,38);
                distance[i]=d;
                if(d>=reach+3||fx<=0){
                    if(s.isPlaying){s.Stop();s.volume=0;}
                    continue;
                }
                float speed=rivals.Speed(i);
                s.transform.position=root.TransformPoint(car+new Vector3(0,.47f,-1.4f));
                float pitch=(.74f+speed*.0173f)*(1+i*.063f)*(1+close*.0022f);
                if(rivals.Airborne(i))pitch*=1.12f;
                s.pitch=Mathf.Lerp(s.pitch,pitch,Mathf.Min(1,dt*12));
                float gain=(1-Mathf.SmoothStep(0,1,Mathf.Clamp01((d-5)/(reach-5))))*
                    (mix&&mix.Cabin?.18f:.25f)*fx*Mathf.Clamp01(speed/12);
                s.volume=Mathf.MoveTowards(s.volume,gain,dt*.82f);
                if(!s.isPlaying&&gain>.0005f){s.timeSamples=(7919*i+913)%tone.samples;s.Play();}
                if(s.isPlaying&&s.volume>.0005f)Audible++;
            }
            if(Position==0 && lastZ<Line && p.z>=Line && p.z-lastZ<8 && Mathf.Abs(p.x-529.534f)<15 && Mathf.Abs(p.y-126)<7){
                FinishTime=Time.time-dt*(p.z-Line)/(p.z-lastZ);
                Position=1;Crossings++;
                float leading=FinishTime;
                for(int i=0;i<3;i++){
                    float crossing=rivals.FinishTime(i);
                    if(crossing>=0&&crossing<FinishTime){Position++;leading=Mathf.Min(leading,crossing);}
                }
                Gap=FinishTime-leading;
                if(display)display.Notify("ISLAND   /   P"+Position+" of 4"+(Position==1?"   WIN":$"   +{Gap:F2} s"));
            }
            lastZ=p.z;
        }
        void OnDisable(){Silence();}
        void OnDestroy(){if(tone)Destroy(tone);}
    }
}
