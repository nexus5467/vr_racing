using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using VRRacing.Finale;
using System;

namespace VRRacing.Desktop
{
    public enum R09Zone { City, Ridge, Karst, Bridge, Ocean, Summit, Harbour }

    [DefaultExecutionOrder(1810), DisallowMultipleComponent]
    public sealed class R09Soundscape : MonoBehaviour
    {
        const string Race="RaceTest_NewTrack_2500", Pref="VRRacing.R09.";
        public R09Zone Zone { get; private set; }
        public bool Cabin { get; private set; }
        public float Speed { get; private set; }
        public int Events { get; private set; }
        public bool MusicOn { get; private set; }
        public string Timbre => tone && tone.clip ? tone.clip.name : "";
        public AudioSource[] Score { get; private set; }
        public AudioSource[] Beds { get; private set; }
        public AudioSource Tone => tone;
        public float MusicLevel => music;
        public float AmbientLevel => ambience;
        public float FXLevel => accents;
        public float Duck { get; private set; }
        R09AudioBank bank;
        PG.CarController car;
        VehicleTelemetry telemetry;
        Rigidbody body;
        ArcadeDriftController drift;
        XrViewDirector view;
        R08Passage finale;
        R09Detail detail;
        AudioSource tone;
        AudioSource[] shots;
        AudioLowPassFilter[] filters;
        int next,gear;
        float music,ambience,accents,previousSpeed,lastGearTime,slideCooldown,cableCooldown,muteUntil;
        int joint=-1;
        Vector4 exposureColour;
        static readonly int ColourId=Shader.PropertyToID("_R09Environment");
        void OnDestroy()=>Shader.SetGlobalVector(ColourId,Vector4.zero);
        bool wasDrifting,boost,started,panel;
        Vector3 previous;
        readonly float[] gains = new float[3];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register()
        {
            SceneManager.sceneLoaded-=OnRaceLoaded;
            SceneManager.sceneLoaded+=OnRaceLoaded;
        }

        static void OnRaceLoaded(Scene scene,LoadSceneMode mode)
        {
            if(scene.name!=Race||FindObjectOfType<R09Soundscape>())return;
            var bank=Resources.Load<R09AudioBank>("R09Mix");
            if(!bank){Debug.LogError("NEW R09 sound bank was not built");return;}
            var go=new GameObject("NEW_R09_Desktop");
            SceneManager.MoveGameObjectToScene(go,scene);
            var s=go.AddComponent<R09Soundscape>();
            s.bank=bank;
        }

        void OnEnable() => PlayerVehicleSwitcher.PlayerVehicleChanged+=Bind;
        void OnDisable() => PlayerVehicleSwitcher.PlayerVehicleChanged-=Bind;
        void Start()
        {
            view=FindObjectOfType<XrViewDirector>();
            finale=FindObjectOfType<R08Passage>();
            ReadPreferences();
            Score=new AudioSource[3];Beds=new AudioSource[7];shots=new AudioSource[4];filters=new AudioLowPassFilter[7];
            for(int i=0;i<3;i++)Score[i]=Source(bank.score[i],true,40);
            for(int i=0;i<7;i++){
                Beds[i]=Source(bank.ambient[i],true,110);
                filters[i]=Beds[i].gameObject.AddComponent<AudioLowPassFilter>();
                filters[i].cutoffFrequency=15000;
            }
            for(int i=0;i<shots.Length;i++)shots[i]=Source(null,false,48);
            tone=Source(null,true,56);
            detail=gameObject.AddComponent<R09Detail>();detail.Prepare(bank,view);
            if(!car){var p=GameObject.Find("Player Car");if(p)Bind(p.GetComponent<PG.CarController>());}
            else Bind(car);
            double when=AudioSettings.dspTime+.25;
            foreach(var s in Score)s.PlayScheduled(when);
            started=true;
            Debug.Log("R09 desktop mix active, "+Score.Length+" score layers, "+Beds.Length+" regions, "+Timbre);
        }
        AudioSource Source(AudioClip clip,bool loop,int priority)
        {
            var o=new GameObject(clip?clip.name:"Transient");
            o.transform.SetParent(transform,false);
            var s=o.AddComponent<AudioSource>();
            s.playOnAwake=false;s.spatialBlend=0;s.dopplerLevel=0;s.loop=loop;
            s.priority=priority;s.volume=0;s.clip=clip;
            return s;
        }
        void Bind(PG.CarController c)
        {
            if(!c)return;
            car=c;body=c.GetComponent<Rigidbody>();telemetry=c.GetComponent<VehicleTelemetry>();
            drift=c.GetComponent<ArcadeDriftController>();
            previous=car.transform.position;previousSpeed=Speed=0;gear=car.CurrentGear;
            wasDrifting=boost=false;joint=-1;muteUntil=Time.time+.58f;
            if(!tone)return;
            var rig=c.GetComponent<R08WheelRig>();
            var model=rig?rig.steering.parent.name:"";
            int voice=0;
            if(model.Contains("Electric"))voice=3;
            else if(model.Contains("Classic")||model.Contains("Drag")||model.Contains("SuperSaloon"))voice=1;
            else if(model.Contains("Hatch")||model.Contains("TrackDay"))voice=2;
            else if(model.Contains("Drift")||model.Contains("Targa")||model.Contains("MidEngine"))voice=4;
            else if(!rig&&!c.transform.Find("Fer_Visual"))voice=c.GetComponentsInChildren<WheelCollider>().Length==2?2:4;
            tone.Stop();tone.clip=bank.engines[voice];tone.volume=0;
            if(detail)detail.Bind(c);
        }
        public static R09Zone Region(Vector3 p, R08Passage destination)
        {
            if(destination&&destination.Inside){
                var q=destination.transform.InverseTransformPoint(p);
                return q.z>3470?R09Zone.Harbour:R09Zone.Summit;
            }
            if(p.x < -4370)return R09Zone.Ocean;
            if(p.x < -1450)return R09Zone.Bridge;
            if(p.x > 980&&p.y<120)return R09Zone.City;
            if(p.y>88||p.z>438)return R09Zone.Ridge;
            return R09Zone.Karst;
        }
        void Strike(int id,float gain,float pan=0,float pitch=1)
        {
            if(Time.time<muteUntil||accents<.002f)return;
            var s=shots[next++%shots.Length];s.Stop();s.clip=bank.accents[id];
            s.pitch=pitch;s.panStereo=pan;s.volume=gain*accents*(Cabin?.78f:1f);s.Play();Events++;
        }
        static void Level(AudioSource s,float target,float dt,float rate)
        {
            s.volume=Mathf.Lerp(s.volume,target,1-Mathf.Exp(-dt*rate));
            if(s.volume<.001f&&target<.001f){s.volume=0;if(s.isPlaying)s.Stop();}
            else if(!s.isPlaying&&target>.001f)s.Play();
        }
        void Update()
        {
            if(!started)return;
            var k=Keyboard.current;
            if(k!=null&&k.mKey.wasPressedThisFrame)SetMusic(!MusicOn);
            if(k!=null&&k.f6Key.wasPressedThisFrame&&view&&!view.XrActive)panel=!panel;
            if(view&&view.XrActive)panel=false;
        }
        public void SetMusic(bool on){MusicOn=on;PlayerPrefs.SetInt(Pref+"on",on?1:0);}
        void LateUpdate()
        {
            if(!started||!car||Time.deltaTime<=0)return;
            float dt=Mathf.Min(Time.deltaTime,.12f);
            var p=car.transform.position;
            float delta=(p-previous).magnitude;
            if(delta>54||(finale&&finale.Inside&&Zone==R09Zone.Ocean))Strike(1,.71f);
            previous=p;
            var region=Region(p,finale);
            if(Zone!=region)joint=-1;
            Zone=region;
            Cabin=view&&(view.XrActive||view.DesktopCockpit);
            float v=body?body.velocity.magnitude:car.CurrentSpeed;
            Speed=Mathf.Lerp(Speed,v,1-Mathf.Exp(-dt*5));
            float fast=Mathf.SmoothStep(0,1,Mathf.InverseLerp(5,51,Speed));
            bool deep=Zone==R09Zone.Ocean;
            float exposure=deep?Mathf.SmoothStep(0,1,Mathf.InverseLerp(-7550,-7780,p.x))*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(-8240,-8550,p.x))):0;
            Duck=Mathf.Lerp(Duck,exposure,1-Mathf.Exp(-dt*3));
            bool end=Zone==R09Zone.Harbour;
            bool peak=Zone==R09Zone.Summit;
            var colour=new Vector4(deep?1:0,peak||end?1:0,Zone==R09Zone.Bridge?1:0,end?1:0);
            exposureColour=Vector4.Lerp(exposureColour,colour,1-Mathf.Exp(-dt*2));
            Shader.SetGlobalVector(ColourId,exposureColour);
            gains[0]=peak||end?.95f:deep?.68f:.55f;
            gains[1]=deep?.12f:peak?.25f:end?.085f:Mathf.Lerp(.41f,Zone==R09Zone.Bridge?1f:.82f,fast);
            gains[2]=deep?.09f:peak||end?.93f:Zone==R09Zone.Bridge?.76f:Zone==R09Zone.Ridge?.35f:.51f;
            for(int i=0;i<3;i++){
                float target=MusicOn?music*(1-Duck*.84f)*gains[i]:0;
                Score[i].volume=Mathf.Lerp(Score[i].volume,target,1-Mathf.Exp(-dt*(MusicOn?1.6f:8)));
            }
            for(int i=0;i<7;i++){
                var a=Beds[i];
                float weight=i==(int)Zone?1:0;
                float vol=weight*ambience*(Cabin?.64f:1)*(1-.52f*Duck)*(end||peak?.66f:.91f);
                Level(a,vol,dt,.96f);
                if(a.volume>.001f)filters[i].cutoffFrequency=Mathf.Lerp(filters[i].cutoffFrequency,Cabin?(deep?1100:2350):14500,1-Mathf.Exp(-dt*7));
            }
            var control=car.CarControl;
            float gas=control!=null?Mathf.Clamp01(control.Acceleration):0;
            float rpm=Mathf.Clamp(car.EngineRPM,0,12000);
            tone.pitch=Mathf.Lerp(tone.pitch,Mathf.Clamp(rpm/3300,.33f,2.52f),1-Mathf.Exp(-dt*16));
            float engine=accents*(Cabin?.35f:.53f)*(.28f+.72f*gas)*Mathf.InverseLerp(250,1250,rpm)*(1-.39f*Duck);
            Level(tone,engine,dt,9);
            if(gear!=car.CurrentGear){
               if(v>4&&Time.time>lastGearTime+.19f){Strike(0,.39f,0,car.CurrentGear>gear?1.07f:.86f);lastGearTime=Time.time;}
               gear=car.CurrentGear;
            }
            bool slide=drift&&drift.IsDrifting;
            if(slide&&!wasDrifting&&v>5&&Time.time>=slideCooldown){
                Strike(4,.26f,drift.DriftDirection*.31f,.87f+fast*.25f);slideCooldown=Time.time+.71f;
            }
            wasDrifting=slide;
            if(car.InBoost&&!boost)Strike(7,.34f);
            boost=car.InBoost;
            if(Zone==R09Zone.Bridge&&v>8){
                int now=Mathf.FloorToInt((-p.x-1473)/39.85f);
                if(now!=joint&&joint>=0){
                    Strike(3,.22f+.17f*fast,0,.83f+.25f*fast);
                    if(now%4==0&&cableCooldown<Time.time){Strike(2,.32f,(now%8==0?1:-1)*.59f);cableCooldown=Time.time+1.3f;}
                }
                joint=now;
            }
            if(Zone==R09Zone.City&&v>9){
                int now=Mathf.FloorToInt((p.x+p.z)*.0135f);
                if(now!=joint&&joint>=0&&cableCooldown<Time.time){Strike(5,.29f,(now%2==0?1:-1)*.68f);cableCooldown=Time.time+7.8f;}
                joint=now;
            }
            if(previousSpeed-v>6&&delta<25&&previousSpeed>12)Strike(6,.28f);
            previousSpeed=v;
        }
        void ReadPreferences(){
            MusicOn=PlayerPrefs.GetInt(Pref+"on",1)!=0;
            music=Mathf.Clamp01(PlayerPrefs.GetFloat(Pref+"music",.51f));
            ambience=Mathf.Clamp01(PlayerPrefs.GetFloat(Pref+"ambience",.43f));
            accents=Mathf.Clamp01(PlayerPrefs.GetFloat(Pref+"accents",.53f));
        }
        Rect box=new Rect(28,36,346,250);
        void OnGUI()
        {
            if(!panel||!started)return;
            box=GUI.Window(GetInstanceID(),box,Draw,"R09   /   AUDIO     •     F6");
        }
        void Slider(string title,string id,ref float level,float y){
            GUI.Label(new Rect(24,y,290,23),title+"        "+Mathf.RoundToInt(level*100)+"%");
            float val=GUI.HorizontalSlider(new Rect(24,y+24,296,19),level,0,1);
            if(!Mathf.Approximately(val,level)){level=val;PlayerPrefs.SetFloat(Pref+id,level);}
        }
        void Draw(int id){
            if(GUI.Button(new Rect(22,28,146,27),MusicOn?"Music on   [M]":"Music off   [M]"))SetMusic(!MusicOn);
            if(GUI.Button(new Rect(177,28,146,27),"Defaults")){
                music=.51f;ambience=.43f;accents=.53f;SetMusic(true);
                foreach(string p in new[]{"music","ambience","accents"})PlayerPrefs.DeleteKey(Pref+p);
            }
            Slider("Score","music",ref music,63);Slider("Surroundings","ambience",ref ambience,114);Slider("Driving accents","accents",ref accents,165);
            GUI.Label(new Rect(24,214,300,25),Zone+(Cabin?"   /   Cockpit":"   /   Chase"));
            GUI.DragWindow(new Rect(0,0,346,24));
        }
    }
}
