using UnityEngine;
using PG;

namespace VRRacing.Desktop
{
    // The player owns one stereo powertrain. AI, rolling, collision, starting
    // cues, radio and the surrounding environment retain their existing buses.
    [DefaultExecutionOrder(1930),DisallowMultipleComponent]
    public sealed class R146Motor : MonoBehaviour
    {
        static readonly float[] Trim={.63f,.47f,.58f,.61f,.39f,.40f,.46f,.52f,.45f,.39f,.44f,.47f};
        public int Model {get;private set;}=-1;
        public string Voice=>Model>=0?R157Synth.Voices[Model].name:"";
        public bool Electric=>Model==2;
        public float Rpm {get;private set;}
        public float Load {get;private set;}
        public float Tunnel {get;private set;}
        public int Gear {get;private set;}
        public int Shifts {get;private set;}
        public int Backfires {get;private set;}
        public AudioSource Source {get;private set;}
        public int Sources=>Source&&Model>=0?1:0;
        public int Blocks=>synth==null?0:synth.Blocks;
        public float Peak=>synth==null?0:synth.Peak;
        public float Rms=>synth==null?0:synth.Rms;
        public bool Recorded=>synth!=null&&synth.Bank!=null;
        public float SampleRms=>synth==null?0:synth.SampleRms;
        // Before the final fader. The EV channels are rolling, whine, drive,
        // and regeneration respectively. Read only for diagnostics.
        public Vector4 LayerRms=>synth==null?Vector4.zero:new Vector4(synth.IdleRms,synth.AirRms,synth.PipeRms,synth.CoastRms);
        public float GroundRms=>synth==null?0:synth.GroundRms;
        // NEW R14.46. Wind and shift are pre-fader RMS for the last
        // audio block. Compression is the greatest stereo gain reduction.
        public float WindRms=>synth==null?0:synth.WindRms;
        public float ShiftRms=>synth==null?0:synth.ShiftRms;
        public float LoadRise=>synth==null?0:synth.LoadRise;
        public float DriveCompression=>synth==null?0:synth.DriveCompression;
        R157Ride road;
        CarController driver;
        CarSFX factory;
        PlayerVehicleSwitcher roster;
        XrViewDirector view;
        R09Soundscape mix;
        R157Synth synth;
        AudioClip carrier;
        int previous;
        bool paused,fire;
        float throttle,nextShift,nextFire;
        Vector3 last;

        void OnEnable(){
            PlayerVehicleSwitcher.PlayerVehicleChanged+=Select;
            AudioSettings.OnAudioConfigurationChanged+=Rebind;
            roster=FindObjectOfType<PlayerVehicleSwitcher>();
            view=FindObjectOfType<XrViewDirector>();
            if(roster&&roster.CurrentCar)Select(roster.CurrentCar);
        }
        void Start(){
            if(!driver&&roster)Select(roster.CurrentCar);
        }
        void OnDisable(){
            PlayerVehicleSwitcher.PlayerVehicleChanged-=Select;
            AudioSettings.OnAudioConfigurationChanged-=Rebind;
            Release();
        }
        void OnDestroy(){
            if(carrier)Destroy(carrier);
            if(Source)Destroy(Source.gameObject);
        }
        void Release(){
            if(driver)driver.BackFireAction-=EnginePop;
            if(factory)factory.ExternalMotor(false,false);
            if(mix)mix.CustomMotor=null;
            if(Source)Source.Stop();
            if(synth!=null)synth.Gain=0;
            driver=null;road=null;factory=null;Model=-1;
        }
        void EnginePop(){fire=true;}
        void Rebind(bool changed){
            if(!Source)return;
            if(carrier)Destroy(carrier);
            Source.Stop();carrier=null;
            Prepare();
            if(driver){synth.Epoch++;Play();}
        }
        void Prepare(){
            if(!Source){
                var node=new GameObject("R157 stereo powertrain");
                node.transform.SetParent(transform,false);
                Source=node.AddComponent<AudioSource>();
                Source.playOnAwake=false;Source.loop=true;
                Source.dopplerLevel=0;Source.spatialBlend=0;Source.priority=42;
                Source.reverbZoneMix=0;Source.volume=1;
                synth=node.AddComponent<R157Powertrain>().Motor;
            }
            if(!carrier){
                int hz=Mathf.Max(8000,AudioSettings.outputSampleRate);
                synth.Rate=hz;
                carrier=AudioClip.Create("R157 stereo carrier",4096,2,hz,false);
                Source.clip=carrier;
            }
        }
        void Play(){
            paused=Time.timeScale<=0;
            Source.Play();
            if(paused)Source.Pause();
        }
        void Select(CarController next){
            if(!next){Release();return;}
            if(!roster)roster=FindObjectOfType<PlayerVehicleSwitcher>();
            if(!roster||roster.CurrentCar!=next){Release();return;}
            int id=roster.CurrentIndex;
            if(id<0||id>=Trim.Length){Release();return;}
            if(driver==next&&Model==id)return;
            Release();
            Prepare();
            if(!mix)mix=FindObjectOfType<R09Soundscape>();
            driver=next;Model=id;
            road=next.GetComponent<R157Ride>();
            synth.Bank=R158Samples.Fetch(id);
            synth.Track=synth.Impact=synth.Width=synth.Material=0;
            factory=driver.GetComponentInChildren<CarSFX>();
            if(factory)factory.ExternalMotor(true,Electric);
            if(mix)mix.CustomMotor=this;
            driver.BackFireAction+=EnginePop;
            Gear=driver.CurrentGear;previous=Gear;
            nextShift=Time.time+.15f;nextFire=Time.time+.43f;
            Shifts=Backfires=0;throttle=Load=Rpm=0;fire=false;
            last=driver.transform.position;Tunnel=Enclosure(last);
            synth.Model=id;synth.Rpm=driver.EngineRPM;synth.Speed=driver.CurrentSpeed;
            synth.Shift=synth.Pop=0;synth.Gain=0;synth.Tunnel=Tunnel;
            synth.ShiftStrength=0;synth.RoadSpeed=Mathf.Clamp(Mathf.Abs(driver.CurrentSpeed),0,155);
            synth.Load=synth.Rev=synth.Boost=synth.Brake=0;
            synth.Epoch++;
            Play();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            Debug.Log(Describe());
#endif
        }
        public string Describe()=>$"R157 motor slot={Model} {Voice} rpm={Rpm:F0} gear={Gear} load={Load:F2} tunnel={Tunnel:F2} shifts={Shifts} pops={Backfires} blocks={Blocks} peak={Peak:F3}";

        // World-space portals measured from Arch_1205/1375, Arch_2035/2235,
        // ExitBore and the centreline survey in R144Light. Distance to a finite
        // 3D segment separates adjacent decks on the stacked mountain turns.
        static float Tube(Vector3 p,Vector3 a,Vector3 b,float radius,float fade){
            Vector3 axis=b-a;
            float t=Vector3.Dot(p-a,axis)/axis.sqrMagnitude;
            if(t<=0||t>=1||(p-(a+axis*t)).sqrMagnitude>radius*radius)return 0;
            return Mathf.SmoothStep(0,1,Mathf.Clamp01(Mathf.Min(t,1-t)/fade));
        }
        public static float Enclosure(Vector3 p){
            if(p.x< -4500){
                // Both branches of the glass canopy share these longitudinal
                // limits. The short rock bore adds a second, stronger return.
                if(p.y>32||p.y< -126||p.z> -250||p.z< -875)return 0;
                float x=-p.x;
                float glass=Mathf.Clamp01(Mathf.Min(x-4599,8675-x)/32);
                float rock=Mathf.Clamp01(Mathf.Min(x-7556,7859-x)/20);
                return .58f*glass+.42f*rock;
            }
            if(p.x< -750)return Tube(p,new Vector3(-812,46.5f,-86.3f),new Vector3(-1060,44.1f,-107.9f),28,.068f);
            if(p.y>400)return Tube(p,new Vector3(-159,442,687),new Vector3(-84,426,535),32,.078f);
            if(p.y>320)return Tube(p,new Vector3(494,367,510),new Vector3(578,349,689),34,.08f);
            if(p.y>222)return .87f*Tube(p,new Vector3(-25,265,876),new Vector3(-39,253,744),30,.12f);
            if(p.y>99)return .62f*Tube(p,new Vector3(191,145,966),new Vector3(153,141,950),19,.25f);
            return .72f*Tube(p,new Vector3(-259,59,41),new Vector3(-280,55,6),20,.23f);
        }
        void LateUpdate(){
            if(!driver||!Source)return;
            if(Time.timeScale<=0){if(!paused){Source.Pause();paused=true;}return;}
            if(paused){Source.UnPause();paused=false;}
            if(AudioListener.pause)return;
            if(!mix){
                mix=FindObjectOfType<R09Soundscape>();
                if(mix)mix.CustomMotor=this;
            }
            float dt=Mathf.Min(.12f,Time.deltaTime);
            Vector3 p=driver.transform.position;
            bool jump=(p-last).sqrMagnitude>2500;last=p;
            float target=Enclosure(p);
            Tunnel=jump?target:Mathf.Lerp(Tunnel,target,1-Mathf.Exp(-dt*(target>Tunnel?11:5.8f)));
            Rpm=Mathf.Clamp(driver.EngineRPM,0,12000);
            float rev=Mathf.InverseLerp(driver.MinRPM,driver.MaxRPM,Rpm);
            float speed=Mathf.Abs(driver.CurrentSpeed);
            float pedal=driver.CarControl!=null?Mathf.Clamp01(driver.CarControl.Acceleration):0;
            float demand=Mathf.Clamp01(driver.CurrentAcceleration);
            float force=Mathf.Clamp01(.81f*demand+.19f*Mathf.Max(0,driver.EngineLoad));
            float coast=driver.FlightUnload;
            force*=1-coast*(Electric?.91f:.75f);
            Load=Mathf.Lerp(Load,force,1-Mathf.Exp(-dt*(coast>.01f?25:force>Load?19:9)));
            Gear=driver.CurrentGear;
            bool live=driver.EngineIsOn&&!R148Drive.Starting&&!jump;
            bool change=Gear>0&&previous>0&&Gear!=previous;
            if(!Electric&&live&&speed>3){
                if(change&&Time.time>=nextShift){
                    // Publish intensity before incrementing the event counter.
                    // Gear engagements at a crawl never sound like hard launches.
                    float impact=.35f+.39f*Load+.15f*rev+(Gear<previous?.10f:0);
                    synth.ShiftStrength=impact*Mathf.SmoothStep(.33f,1,Mathf.InverseLerp(3,12,speed));
                    synth.Shift=++Shifts;
                    nextShift=Time.time+.115f;
                }
                bool lifted=throttle>.46f&&pedal<.16f&&rev>.28f;
                if((lifted||(fire&&rev>.38f))&&speed>6&&Time.time>=nextFire){
                    synth.Pop=++Backfires;
                    nextFire=Time.time+(Model==5?.32f:.64f);
                }
            }
            if(Gear!=0||speed<2)previous=Gear;
            fire=false;
            throttle=Mathf.Lerp(throttle,pedal,1-Mathf.Exp(-dt*14));
            bool cabin=mix&&mix.Cabin;
            float pan=0;
            if(view&&view.ActiveCamera){
                Transform eye=view.ActiveCamera.transform;
                pan=Vector3.Dot(eye.right,driver.transform.forward);
            }
            float fx=mix?mix.FXLevel:.53f;
            synth.Gear=Gear;synth.Cabin=cabin?1:0;synth.Pan=pan;
            if(road){
                synth.Track=road.RollNoise*(1-coast);synth.Impact=road.Thump;
                synth.Width=road.Balance;synth.Material=road.Texture;
            }
            synth.Tunnel=Tunnel;synth.Load=Load;synth.Rpm=Rpm;synth.Rev=rev;
            // Airspeed follows chassis motion, even on an unloaded axle.
            synth.RoadSpeed=Mathf.Clamp(speed,0,155);
            synth.Speed=Mathf.Clamp(Electric?Mathf.Lerp(speed,driver.ShaftSpeed,coast):speed,0,155);
            synth.Brake=Mathf.Clamp01(driver.CurrentBrake);
            synth.Boost=(1-.86f*coast)*Mathf.Clamp01(Mathf.Max(driver.CurrentTurbo,rev*Load)+(driver.InBoost?.2f:0));
            // Reserve headroom on long pulls without losing the quieter idle,
            // coast and downshift tails. The motor smooths this target per sample.
            float pull=Mathf.SmoothStep(0,1,Load*.80f+rev*.46f);
            float trim=1-pull*(Electric?.10f:cabin?.17f:.28f);
            synth.Gain=driver.EngineIsOn?trim*Trim[Model]*fx*(mix?1-.19f*mix.Duck:1):0;
        }
    }
}
