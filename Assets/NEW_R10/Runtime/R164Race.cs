using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using XRDevices=UnityEngine.XR.InputDevices;

namespace VRRacing.Desktop
{
    // NEW R14.55. The menu reads published results without applying the
    // preview car, difficulty or weather to the race that is still on screen.
    public static class R195Event
    {
        static readonly string[] Names={"全程竞速","计时挑战","漂移挑战","自由驾驶"};
        public static string ModeName(int mode)=>Names[Mathf.Clamp(mode,0,3)];
        public static int Mode=>R164Race.Current ? R164Race.Current.EventMode :
            R195Session.Configured ? Mathf.Clamp(R195Session.Mode,0,3) : 0;
        public static bool Solo=>Mode!=0;
        public static bool Free=>Mode==3;
        // Seconds for races and time trials, points for drift, -1 for no record.
        public static float Best(int mode,int slot,int weather,int field,int difficulty,int contact)=>
            R164Race.Lookup(mode,slot,weather,field,difficulty,contact,7);
    }

    // The course tracker and the opponents step before this component.
    // Timing uses the simulation clock, never the display refresh rate.
    [DefaultExecutionOrder(1990),DisallowMultipleComponent]
    public sealed class R164Race : MonoBehaviour
    {
        const float Line=3345.376f;
        const string Prefix="VRRacing.R164.";
        static readonly string[] Levels={"轻松","标准","挑战"};
        static readonly string[] Contacts={"休闲","标准","激烈"};
        static readonly string[] Regions={"城市","盘山","石林","山口","大桥","海底","终章"};
        const int RaceBank=12*3*8*3*3*R171Event.WeatherCount;
        static readonly float[] scratch=new float[RaceBank+12*9*R171Event.WeatherCount];
        public int EventMode {get;private set;}
        internal bool ConfiguredRace {get;private set;}
        static bool loaded,isolated;
        static int difficulty,field,contact;
        public static int ContactLevel {get{Init();return contact;}}
        public static string ContactName(int level)=>Contacts[Mathf.Clamp(level,0,2)];
        public static bool TrySetContactLevel(int level,bool persist=true){
            Init();
            if((uint)level>=3||(Current&&Current.ContactLocked))return false;
            contact=level;
            if(persist&&!Isolated){
                PlayerPrefs.SetInt(Prefix+"Contact",level);
                PlayerPrefs.Save();
            }
            if(Current)Current.RefreshBest();
            return true;
        }
        static bool ValidSize(int size)=>size==4||size==6||size==8;
        public static int FieldSize {get{Init();return Current&&Current.EventMode!=0?1:field;}}
        public static bool TrySetFieldSize(int size,bool persist=true){
            Init();
            if(!ValidSize(size)||(Current&&Current.DifficultyLocked))return false;
            field=size;
            if(persist&&!Isolated){
                PlayerPrefs.SetInt(Prefix+"Field",size);
                PlayerPrefs.Save();
            }
            if(Current){Current.Position=size==8?4:3;Current.RefreshBest();}
            return true;
        }
        public static R164Race Current {get;private set;}
        public static int Difficulty {get{Init();return difficulty;}}
        public static bool Isolated {get{Init();return isolated||R195Session.Testing;}}
        public static string DifficultyName(int level)=>Levels[Mathf.Clamp(level,0,2)];
        public static string StageName(int stage)=>Regions[Mathf.Clamp(stage,0,6)];
        public static float Best(int slot,int level)=>Best(slot,level,FieldSize);
        public static float Best(int slot,int level,int size)=>Best(slot,level,size,ContactLevel);
        public static float Best(int slot,int level,int size,int contactLevel)=>Read(slot,level,7,size,contactLevel);
        public static float BestSplit(int slot,int level,int stage)=>BestSplit(slot,level,stage,FieldSize);
        public static float BestSplit(int slot,int level,int stage,int size)=>BestSplit(slot,level,stage,size,ContactLevel);
        public static float BestSplit(int slot,int level,int stage,int size,int contactLevel)=>
            (uint)stage<7?Read(slot,level,stage,size,contactLevel):-1;
        public static bool TrySetDifficulty(int level,bool persist=true){
            Init();
            if((uint)level>=3 || (Current&&Current.DifficultyLocked))return false;
            difficulty=level;
            if(persist&&!Isolated){
                PlayerPrefs.SetInt(Prefix+"Level",level);
                PlayerPrefs.Save();
            }
            if(Current)Current.RefreshBest();
            return true;
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Clear(){
            loaded=false;Current=null;
            System.Array.Clear(scratch,0,scratch.Length);seasons.Clear();
        }
        static void Init(){
            if(loaded)return;
            loaded=true;
            isolated=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-r160probe")>=0;
#if UNITY_EDITOR
            isolated|=Application.isBatchMode;
#endif
            field=isolated?8:PlayerPrefs.GetInt(Prefix+"Field",8);
            if(!ValidSize(field))field=8;
            contact=isolated?1:PlayerPrefs.GetInt(Prefix+"Contact",1);
            if((uint)contact>2)contact=1;
            difficulty=isolated?1:Mathf.Clamp(PlayerPrefs.GetInt(Prefix+"Level",1),0,2);
        }
        // Standard contact retains the old four-car (0..287) and six-car
        // (288..575) records. New fields never overwrite these keys.
        // Time trials own eight values per car/weather (seven splits + total).
        // Drift owns one points value. Solo records ignore inactive AI settings.
        static int Record(int mode,int slot,int weather,int size,int level,int strength,int part){
            if((uint)slot>=12||(uint)weather>=R171Event.WeatherCount||(uint)part>=8)return -1;
            int group=RaceBank+(weather*12+slot)*9;
            if(mode==1)return group+part;
            if(mode==2&&part==7)return group+8;
            if(mode!=0||!ValidSize(size)||(uint)strength>=3||(uint)level>=3)return -1;
            int bucket=strength==1?0:strength==0?1:2;
            return ((bucket*3+(size-4)/2)*12*3+slot*3+level)*8+part+weather*(12*3*8*3*3);
        }
        static string Pref(int index)=>index<RaceBank?Prefix+index:"VRRacing.R195.Solo."+(index-RaceBank);
        // NEW R14.58. A temporary personal-record season is separate from
        // the original PB, the preceding race and the ghost trajectory.
        static readonly System.Collections.Generic.Dictionary<int,float[]> seasons=new System.Collections.Generic.Dictionary<int,float[]>();
        static string SeasonKey(int group)=>"VRRacing.R198.Season."+group;
        static bool Scratch199=>Isolated&&!R199Profiles.Persistent;
        static bool ActiveSeason(int group)=>group>=0&&(Scratch199?seasons.ContainsKey(group):R199Profiles.GetInt(SeasonKey(group),0)==1);
        internal static bool Season(int mode,int slot,int weather,int size,int level,int strength)=>
            ActiveSeason(Record(mode,slot,weather,size,level,strength,7));
        static float Retrieve(int index,int group,int part,bool original){
            if(index<0)return -1;
            bool alternate=!original&&ActiveSeason(group);
            float t=Scratch199?(alternate?seasons[group][part]:scratch[index]):
                R199Profiles.GetFloat(alternate?SeasonKey(group)+"."+part:Pref(index),-1);
            return t>0&&t<float.PositiveInfinity?t:-1;
        }
        internal static float Lookup(int mode,int slot,int weather,int size,int level,int strength,int part){
            return Retrieve(Record(mode,slot,weather,size,level,strength,part),
                Record(mode,slot,weather,size,level,strength,7),part,false);
        }
        internal static float OriginalBest(int mode,int slot,int weather,int size,int level,int strength){
            int group=Record(mode,slot,weather,size,level,strength,7);
            return Retrieve(group,group,7,true);
        }
        static void Store(int index,int group,int part,float value,bool alternate){
            if(Scratch199){
                if(alternate)seasons[group][part]=value;else scratch[index]=value;
            }else R199Profiles.SetFloat(alternate?SeasonKey(group)+"."+part:Pref(index),value);
        }
        // From the showroom only. Starting a season hides one exact group;
        // restoring merges the better times or score, without deleting keys.
        internal static bool ToggleSeason(int mode,int slot,int weather,int size,int level,int strength,bool restore){
            int group=Record(mode,slot,weather,size,level,strength,7);
            if(Current||group<0||!R195Session.Enabled||ActiveSeason(group)!=restore||
                (!restore&&Retrieve(group,group,7,true)<=0))return false;
            try{
                if(Scratch199&&!restore)seasons[group]=new float[8];
                for(int i=mode==2?7:0;i<8;i++){
                    int index=Record(mode,slot,weather,size,level,strength,i);
                    if(!restore){Store(index,group,i,-1,true);continue;}
                    float fresh=Retrieve(index,group,i,false),prior=Retrieve(index,group,i,true);
                    if(fresh>0&&(prior<0||(mode==2?fresh>prior:fresh<prior)))
                        Store(index,group,i,fresh,false);
                }
                if(Scratch199){if(restore)seasons.Remove(group);}
                else{
                    R199Profiles.SetInt(SeasonKey(group),restore?0:1);
                    if(!R199Profiles.Save())return false;
                }
                return true;
            }catch(System.Exception e){
                Debug.LogWarning("R198 season "+e.GetType().Name);
                return false;
            }
        }
        static float Read(int slot,int level,int part,int size,int strength)=>
            Lookup(size==1?R195Event.Mode:0,slot,R170Weather.Mode,size,level,strength,part);
        void Write(int slot,int level,int part,float value){
            int index=Record(EventMode,slot,R170Weather.Mode,FieldSize,level,ContactLevel,part);
            if(index<0||!(value>0&&value<float.PositiveInfinity))return;
            int group=Record(EventMode,slot,R170Weather.Mode,FieldSize,level,ContactLevel,7);
            Store(index,group,part,value,ActiveSeason(group));
        }

        public bool Started {get;private set;}
        public bool Finished {get;private set;}
        public bool Practising {get;private set;}
        public bool CountingDown=>Countdown>0;
        public float Countdown{get;private set;}
        public bool DifficultyLocked=>Started||CountingDown;
        public bool ContactLocked=>DifficultyLocked;
        public bool ContactProtected=>simulate||(view&&view.XrActive);
        public bool GridHeld=>gate&&gate.Holding;
        public int StartSignal=>CountingDown?Mathf.Clamp(Mathf.CeilToInt(Countdown),1,3):green>0?4:0;
        public int CountdownCues=>cues!=null?cues.Reds:0;
        public int GreenCues=>cues!=null?cues.Greens:0;
        public int FinishCues=>cues!=null?cues.Finishes:0;
        public int Finishers{get;private set;}
        public int StandingDriver(int place)=>place>=1&&place<=FieldSize?board[place-1]:-2;
        public float StandingTime(int place){
            int id=StandingDriver(place);
            return id==-2?-1:times[id+1];
        }
        public float StandingGap(int place){
            float value=StandingTime(place);
            return value<0?-1:Mathf.Max(0,value-StandingTime(1));
        }
        public float Remaining(int place){
            int id=StandingDriver(place);
            return id==-2||StandingTime(place)>=0?0:Mathf.Max(0,R164Course.Finish-metres[id+1]);
        }
        readonly int[] board={0,1,-1,2,3,4,5,6};
        readonly float[] times={-1,-1,-1,-1,-1,-1,-1,-1},metres=new float[8];
        public int Slot {get;private set;}=-1;
        public int Stage {get;private set;}
        public int CompletedStages {get;private set;}
        public int Position {get;private set;}=3;
        public int Passes {get;private set;}
        public int Passed {get;private set;}
        public float Progress {get;private set;}
        public float Elapsed {get;private set;}
        public float StageTime=>Finished?splits[6]:Mathf.Max(0,Elapsed-lastSplit);
        public float Gap {get;private set;}
        public bool HasGap {get;private set;}
        public float FinalGap {get;private set;}
        public float PreviousBest {get;private set;}=-1;
        public bool NewBest {get;private set;}
        public bool HUDVisible=>hud!=null&&hud.Visible;
        public bool VRHUD=>hud!=null&&hud.Stereo;
        public int AudioCues=>cues!=null?cues.Count:0;
        public string Message=>noticeTime>0?notice:null;
        public float Split(int stage)=>(uint)stage<7?splits[stage]:-1;
        readonly float[] splits={-1,-1,-1,-1,-1,-1,-1};
        PlayerVehicleSwitcher roster;
        XrViewDirector view;
        PG.CarController driver;
        // NEW R14.46. A scored slide must cover new road under control.
        // Timing and the finishing order remain independent of style points.
        internal struct DriftRun {
            public int points,completed,best,combo,preview;
            public float high,grace,notice;
            float work,held,length,quiet;
            int sign,previous;
            public void Break(){
                work=held=length=quiet=grace=notice=0;
                sign=preview=previous=combo=0;
            }
            public void Complete(){if(sign!=0)Bank();}
            void Bank(){
                if(held>=.125f && length>=1.2f && work>0){
                    combo=previous==-sign&&grace>0?Mathf.Min(combo+1,4):1;
                    points+=Mathf.RoundToInt(work*combo);
                    completed++;best=Mathf.Max(best,combo);
                    grace=5.5f;notice=1.6f;previous=sign;
                }
                sign=preview=0;work=held=length=quiet=0;
            }
            public void Sample(float dt,float at,float forward,float slip,bool active,bool invalid,bool soft){
                if(dt<=0)return;
                float ds=Mathf.Max(0,at-high);
                high=Mathf.Max(high,at);
                grace=Mathf.Max(0,grace-dt);
                notice=Mathf.Max(0,notice-dt);
                if(invalid||dt>.2f||ds>Mathf.Max(6,forward*dt+4)||forward<2||Mathf.Abs(slip)>48){
                    Break();return;
                }
                float angle=Mathf.Abs(slip);
                float minimum=soft?2.4f:6f;
                int side=slip>0?1:-1;
                if(active&&forward>7&&angle>=minimum&&ds>0){
                    if(sign!=0&&sign!=side)Bank();
                    sign=side;
                    float metres=Mathf.Min(ds,forward*dt*1.25f+.04f);
                    // Cap both speed and angle, so a spin is never the fastest way to score.
                    held+=Mathf.Min(dt,metres/7f);
                    length+=metres;quiet=0;
                    work+=Mathf.Min(metres,dt*37f)*Mathf.Lerp(5,14,Mathf.InverseLerp(minimum,soft?8:26,angle));
                    preview=Mathf.RoundToInt(work)*(previous==-sign&&grace>0?Mathf.Min(4,combo+1):1);
                }else if(sign!=0){
                    quiet+=dt;
                    if(quiet>.14f&&angle<minimum)Bank();
                    else if(quiet>.65f)Break();
                }
            }
        }
        DriftRun run;
        R168Drift slide;
        Rigidbody chassis;
        int priorContacts;
        public int DriftScore=>run.points;
        public int CleanDrifts=>run.completed;
        public int DriftChain=>run.best;
        public int DriftPending=>run.preview;
        public int DriftMultiplier=>run.grace>0?run.combo:0;
        public bool ShowDrift=>run.notice>0||run.preview>0;
        public string DrivingGrade=>Practising?"练习":run.best>=3?"连弯高手":run.completed>=3?"漂移好手":Passes>=4?"善于超越":run.completed>0?"弯道新秀":"稳健";
        void ScoreRoad(float dt,float progress,bool relocated,R161Flight flight,bool xr){
            var grip=R167Grip.Current;
            int hits=grip?grip.Contacts:0;
            bool reset=hits!=priorContacts||relocated||!R164Course.ValidRun||
                (flight&&(flight.LockVehicle||flight.InAir))||!slide||!chassis||!slide.CanScore;
            priorContacts=hits;
            if(reset){run.Break();run.high=relocated?progress:Mathf.Max(run.high,progress);return;}
            if(run.preview!=0||slide.Active){
                Vector3 v=driver.transform.InverseTransformDirection(chassis.velocity);
                float angle=Mathf.Atan2(v.x,Mathf.Max(1,v.z))*Mathf.Rad2Deg;
                run.Sample(dt,progress,v.z,angle,slide.Active,false,xr);
            }else run.Sample(dt,progress,Vector3.Dot(chassis.velocity,driver.transform.forward),0,false,false,xr);
        }

        R164RaceHud hud;
        R164RaceCues cues;
        R165StartGate gate;
        double clock,remaining;
        float fieldTime,contactTime,green;
        bool fieldHeld,contactHeld,justLaunched,weatherChord;
        float weatherTime;
        internal void WeatherChanged(){
            if(Started&&!Finished&&EventMode!=3)Practising=true;
            if(!Finished)RefreshBest();
            Notify("天气    "+R170Weather.Name+(Started&&EventMode!=3?"    练习场次":""),2f);
        }
        internal bool HoldWeather(bool left,bool right,float dt){
            if(!left&&!right){weatherTime=0;weatherChord=false;return false;}
            if(!left||!right){
                if(!weatherChord)weatherTime=0;
                return weatherChord;
            }
            if(weatherChord)return true;
            weatherTime+=Mathf.Max(0,dt);
            if(weatherTime>=1){
                weatherChord=true;
                R170Weather.SetMode((R170Weather.Mode+1)%R171Event.WeatherCount,true);
            }
            return true;
        }
        float startedAt;
        float lastProgress,lastZ,lastSplit,noticeTime,quiet,changedFor,padTime,cueDelay;
        int confirmed=3,candidate=3,notified=3;
        bool padHeld,initialised;
        string notice;
        bool simulate;

        void Awake(){
            Init();
            R196Practice.ResetRun();R200Event.Begin();
            ConfiguredRace=R195Session.Configured||R196Practice.Active;
            EventMode=R196Practice.Active?3:ConfiguredRace?Mathf.Clamp(R195Session.Mode,0,3):0;
            Practising=R196Practice.Active;
            if(ConfiguredRace){
                difficulty=Mathf.Clamp(R195Session.Difficulty,0,2);
                field=ValidSize(R195Session.Field)?R195Session.Field:8;
                contact=Mathf.Clamp(R195Session.Contact,0,2);
                R170Weather.SetMode(Mathf.Clamp(R195Session.Weather,0,R171Event.WeatherCount-1),false);
            }
            if(EventMode!=0){
                // R10Fleet registers these two before us. Disable them here, before
                // Start creates any AI bodies, collision logic, shadows or pass audio.
                var rivals=GetComponent<R162Rivals>();
                var sprint=GetComponent<R162Sprint>();
                if(rivals)rivals.enabled=false;
                if(sprint)sprint.enabled=false;
                board[0]=-1;
            }
            Current=this;
            Position=EventMode!=0?1:field==8?4:3;
            roster=FindObjectOfType<PlayerVehicleSwitcher>();
            view=FindObjectOfType<XrViewDirector>();
            R195Menu.OpenRace(this);
            // Direct scene probes may skip the menu. Use the same road and
            // ground checks as regular boarding in that case as well.
            if(R196Practice.Active&&!GetComponent<R195Recovery>())gameObject.AddComponent<R195Recovery>();
        }
        void OnEnable(){Current=this;}
        void Start(){
            if(!roster)roster=FindObjectOfType<PlayerVehicleSwitcher>();
            if(!view)view=FindObjectOfType<XrViewDirector>();
            gate=gameObject.AddComponent<R165StartGate>();
            hud=new R164RaceHud(transform,view);
            cues=new R164RaceCues(transform);
        }
        void OnDisable(){
            if(Current==this)Current=null;
            hud?.Hide();
            if(gate)gate.Release();
        }
        void OnDestroy(){
            if(gate)Destroy(gate);
            hud?.Dispose();
            cues?.Dispose();
        }
#if UNITY_EDITOR
        public void SimulateVR(bool on){simulate=on;}
#endif
        bool Cycle(){
            if(TrySetDifficulty((Difficulty+1)%3)){
                Notify("难度已选    "+DifficultyName(Difficulty),1.3f);
                return true;
            }
            Notify("本场难度已锁定",1.35f);
            return false;
        }
        public bool HoldDifficulty(bool held,float dt){
            if(!held){padTime=0;padHeld=false;return false;}
            if(padHeld)return false;
            padTime+=Mathf.Max(dt,0);
            if(padTime<1)return false;
            padHeld=true;
            return Cycle();
        }
        bool CycleField(){
            if(TrySetFieldSize(FieldSize==8?4:FieldSize+2)){
                Notify("参赛车辆    "+FieldSize+" 辆",1.3f);
                return true;
            }
            Notify("本场参赛车辆已锁定",1.35f);
            return false;
        }
        public bool HoldFieldSize(bool held,float dt){
            if(!held){fieldTime=0;fieldHeld=false;return false;}
            if(fieldHeld)return false;
            fieldTime+=Mathf.Max(dt,0);
            if(fieldTime<1)return false;
            fieldHeld=true;return CycleField();
        }
        bool CycleContact(){
            if(TrySetContactLevel((ContactLevel+1)%3)){
                Notify("对抗    "+ContactName(ContactLevel)+(ContactProtected?"    VR 保护开启":""),1.5f);
                return true;
            }
            Notify("本场对抗强度已锁定",1.35f);
            return false;
        }
        public bool HoldContactLevel(bool held,float dt){
            if(!held){contactTime=0;contactHeld=false;return false;}
            if(contactHeld)return false;
            contactTime+=Mathf.Max(dt,0);
            if(contactTime<1)return false;
            contactHeld=true;
            return CycleContact();
        }
        void RefreshBest(){PreviousBest=Best(Slot,Difficulty);R197Times.Capture(this);}
        public static void Toast(string message){
            if(Current&&!Current.Finished)Current.Notify(message,1.8f);
        }
        void Notify(string text,float duration){
            notice=text;noticeTime=duration;
        }
        void ChooseCar(PG.CarController current){
            if(driver==current&&Slot==roster.CurrentIndex)return;
            if(Started&&!Finished)Practising=true;
            if(gate)gate.Release();
            if(CountingDown){
                remaining=Countdown=0;
                Notify("车辆已更换    踩油门重新准备",1.5f);
            }
            driver=current;
            slide=driver.GetComponent<R168Drift>();
            chassis=driver.GetComponent<Rigidbody>();
            if(!Finished){run=default;run.high=R164Course.PlayerMetres;}
            Slot=roster.CurrentIndex;
            if(!Finished)RefreshBest();
        }
        // Restore the input source right after the vehicle physics scripts,
        // before LateUpdate, driver telemetry, or a replay can inspect it.
        void FixedUpdate(){if((!Started||R196Practice.Completed||R197Warp.Busy)&&gate&&gate.enabled)gate.Unmask();}

        // NEW R14.57. A roam seek is not a gate crossing or a new start.
        // Keep the same car, timer and play-session counters. Rebase the
        // course history and never turn the jump into an earned split.
        bool freeSeek;
        internal void HoldSeek(bool hold){
            if(EventMode!=3||R196Practice.Active||!gate)return;
            gate.Release();
            if(hold&&driver){
                gate.Arm(driver);
                gate.Lock();
            }
        }
        internal void Seeked(){
            if(EventMode!=3||R196Practice.Active||Finished)return;
            freeSeek=Practising=true;
            Progress=lastProgress=R164Course.PlayerMetres;
            Stage=R164Course.PlayerStage;
            lastSplit=Elapsed;
            CompletedStages=0;
            for(int i=0;i<splits.Length;i++)splits[i]=-1;
            run=default;run.high=Progress;
            var ride=R161Flight.Current;
            lastZ=ride&&ride.Frame?ride.Frame.InverseTransformPoint(driver.transform.position).z:0;
            noticeTime=0;
            justLaunched=false;
        }
        void Update(){
            if(!roster||!roster.CurrentCar||Time.timeScale<=0||Finished||R195Session.Blocked)return;
            ChooseCar(roster.CurrentCar);
            if(!ConfiguredRace){
                bool xr=simulate||(view&&view.XrActive);
                var key=Keyboard.current;
                if(key!=null&&key.nKey.wasPressedThisFrame)R171Event.ChooseEight(true);
                if(key!=null&&key.f1Key.wasPressedThisFrame)Cycle();
                if(key!=null&&key.f11Key.wasPressedThisFrame)CycleField();
                if(key!=null&&key.f12Key.wasPressedThisFrame)CycleContact();
                if(xr){
                    bool hold=XRDevices.GetDeviceAtXRNode(XRNode.LeftHand).TryGetFeatureValue(UnityEngine.XR.CommonUsages.primaryButton,out var x)&&x;
                    var right=XRDevices.GetDeviceAtXRNode(XRNode.RightHand);
                    bool select=right.TryGetFeatureValue(UnityEngine.XR.CommonUsages.primaryButton,out var a)&&a;
                    float holdDt=Mathf.Min(Time.unscaledDeltaTime,.1f);
                    bool weather=!DifficultyLocked&&!R148Drive.Starting&&HoldWeather(hold,select,holdDt);
                    if(!simulate||hold)HoldDifficulty(!weather&&hold,holdDt);
                    if(!simulate||select)HoldFieldSize(!weather&&select,holdDt);
                    bool change=right.TryGetFeatureValue(UnityEngine.XR.CommonUsages.secondaryButton,out var b)&&b;
                    if(!simulate||change)HoldContactLevel(change,Mathf.Min(Time.unscaledDeltaTime,.1f));
                }
            }
            if(R202Replay.Pending||R202Replay.Active||Started||R148Drive.Starting||!R164Course.Ready||!initialised||AudioListener.pause||R197Warp.Busy)return;
            if(R199Resume.Pending){
                if(!R199Resume.ReadyToDrive(driver.CarControl!=null?driver.CarControl.Acceleration:0))return;
            }else if(R196Practice.Active){
                if(!R196Practice.Ready||R196Practice.Completed)return;
            }else if(!freeSeek&&(R164Course.PlayerStage!=0||R164Course.PlayerMetres>65||!R164Course.ValidRun))return;
            if(CountingDown){
                int prev=StartSignal;
                remaining-=Time.deltaTime;
                Countdown=(float)System.Math.Max(0,remaining);
                if(remaining<=.000001)Go();
                else if(prev!=StartSignal)cues?.Play(3);
                return;
            }
            var control=driver.CarControl;
            if(control!=null&&control.Acceleration>.045f){
                if(EventMode==3&&!R199SandRace.Racing&&!R200Event.Timed){Go();return;}
                remaining=Countdown=3;
                noticeTime=0;
                if(gate){gate.Arm(driver);gate.Lock();}
                cues?.Play(3);
            }
        }
        internal float High199=>run.high;
        void Go(){
            if(R199Resume.Pending){
                if(!R199Resume.Consume()){remaining=Countdown=0;return;}
                var d=R199Resume.Data;
                if(gate)gate.Release();
                Started=true;initialised=true;remaining=Countdown=0;justLaunched=true;
                Elapsed=d.elapsed;clock=Elapsed;startedAt=Time.time-Elapsed;
                Stage=d.stage;Progress=lastProgress=R164Course.PlayerMetres;
                var ride=R161Flight.Current;
                lastZ=ride&&ride.Frame?ride.Frame.InverseTransformPoint(driver.transform.position).z:0;
                Practising=R196Practice.Active||d.recovered;
                Position=confirmed=notified=candidate=d.position;
                Passes=d.passes;Passed=d.passed;lastSplit=0;CompletedStages=0;
                for(int n=0;n<7;n++){
                    splits[n]=d.splits[n];if(splits[n]<0)continue;
                    lastSplit+=splits[n];CompletedStages++;
                }
                run=new DriftRun{points=d.points,completed=d.clean,best=d.chain,high=Mathf.Max(d.high,Progress)};
                quiet=1.5f;green=.92f;Notify("已继续比赛",1.8f);
                if(EventMode!=3||R199SandRace.Racing||R200Event.Timed)cues?.Play(0);
                return;
            }
            if(gate)gate.Release();
            run=default;run.high=R164Course.PlayerMetres;
            Started=true;remaining=Countdown=0;
            startedAt=Time.time;
            justLaunched=true;
            Stage=Mathf.Clamp(R164Course.PlayerStage,0,6);
            Practising=R196Practice.Active||Stage!=0||Progress>65||!R164Course.ValidRun||R195Session.Recovered;
            confirmed=candidate=Position;
            clock=0;
            quiet=.65f;
            if(R196Practice.Active){if(R199SandRace.Racing||R200Event.Timed){green=.92f;cues?.Play(0);}Notify(R198Desert.Active?(R200Event.Kind>0?R200Event.Title:R199SandRace.Racing?"绯红沙海    竞速":"绯红沙海    计时"):StageName(R196Practice.Stage)+"    分段练习",1.3f);return;}
            if(EventMode==3){Notify("自由驾驶    享受旅途",1.3f);return;}
            Notify(Practising?"练习    不写入纪录":"发车",1.3f);
            if(!Practising){green=.92f;cues?.Play(0);}
        }
        void CrossStage(int stage,float time){
            if((uint)stage>=7||splits[stage]>=0)return;
            splits[stage]=Mathf.Max(0,time-lastSplit);
            lastSplit=time;
            CompletedStages++;
            if(stage==6)return;
            Notify(EventMode==3?"驶入"+StageName(stage+1):StageName(stage)+"    "+R164RaceHud.Stamp(splits[stage]),2.6f);
        }
        void Finish(float time,float overrun){
            Elapsed=time;Finished=true;
            // Anchor absolute opponent timestamps to our interpolated crossing.
            // The game clock can include paused audio or a warm-up grid.
            startedAt=Time.time-overrun-Elapsed;
            CrossStage(6,time);
            var racers=R162Rivals.Current;
            if(racers&&racers.Running){
                int place=1;
                float at=Time.time-overrun,leader=at;
                for(int i=0;i<Mathf.Min(FieldSize-1,racers.Count);i++){
                    float t=racers.FinishTime(i);
                    if(t>=0&&t<at){place++;leader=Mathf.Min(leader,t);}
                }
                Position=place;FinalGap=Mathf.Max(0,at-leader);
            }
            if(EventMode!=0){board[0]=-1;Position=1;Finishers=1;}
            if(EventMode==2)run.Complete();
            if(CompletedStages!=7||Slot<0||Slot>=12||R195Session.Recovered||!R164Course.ValidRun)
                Practising=true;
            if(!Practising&&EventMode!=3){
                bool drift=EventMode==2;
                float value=drift?DriftScore:Elapsed;
                NewBest=value>0&&(PreviousBest<0||(drift?value>PreviousBest:value<PreviousBest));
                bool changed=NewBest;
                if(NewBest)Write(Slot,Difficulty,7,value);
                if(!drift)for(int i=0;i<7;i++){
                    float best=BestSplit(Slot,Difficulty,i);
                    if(splits[i]>0&&(best<0||splits[i]<best)){
                        Write(Slot,Difficulty,i,splits[i]);changed=true;
                    }
                }
                if(changed&&!Scratch199&&!R199Profiles.Save())Notify("个人纪录写入失败",3f);
            }
            noticeTime=0;
            // A short rush of air at the line complements R08Passage's bell.
            times[0]=Elapsed;
            if(EventMode!=3)cues?.Play(4);
        }
        bool Ahead(int a,int b){
            float ta=times[a+1],tb=times[b+1];
            if(ta>=0||tb>=0){
                if(ta==tb)return a<b;
                return tb<0||(ta>=0&&ta<tb);
            }
            return metres[a+1]>metres[b+1];
        }
        void Results(){
            var rivals=R162Rivals.Current;
            if(!rivals||!rivals.Running)return;
            int count=Mathf.Min(FieldSize-1,rivals.Count);
            Finishers=1;
            for(int i=0;i<count;i++){
                float absolute=rivals.FinishTime(i);
                if(absolute>=0&&times[i+1]<0)times[i+1]=Mathf.Max(0,absolute-startedAt);
                if(times[i+1]>=0)Finishers++;
                else metres[i+1]=rivals.CourseMetres(i);
            }
            for(int p=1;p<FieldSize;p++){
                int id=board[p],k=p;
                while(k>0&&Ahead(id,board[k-1])){board[k]=board[k-1];k--;}
                board[k]=id;
            }
        }
        void Standings(float dt,bool reset){
            var racers=R162Rivals.Current;
            if(!racers||!racers.Running){HasGap=false;return;}
            int place=Position=Mathf.Clamp(racers.CoursePlace,1,FieldSize);
            float best=float.PositiveInfinity;
            for(int i=0;i<Mathf.Min(FieldSize-1,racers.Count);i++){
                float d=racers.GapMetres(i);
                if(place==1)d=-d;
                if(d>=0&&d<best)best=d;
            }
            HasGap=best<float.PositiveInfinity;
            Gap=HasGap?(place==1?-best:best):0;
            if(reset||quiet>0){
                confirmed=candidate=notified=place;
                changedFor=0;
                return;
            }
            if(candidate!=place){candidate=place;changedFor=0;return;}
            if(confirmed==candidate)return;
            changedFor+=dt;
            if(changedFor<.18f)return;
            int delta=confirmed-place;
            confirmed=place;
            if(delta>0)Passes+=delta;
            else Passed-=delta;
            if(notified==place)return;
            notified=place;
            Notify((delta>0?"完成超越    ":"被超越    ")+"P"+place+" / "+FieldSize,1.55f);
            if(cueDelay<=0){
                cues?.Play(delta>0?1:2);
                cueDelay=.9f;
            }
        }
        // Practice uses the usual input interlock and simulation clock. Do
        // not enter the full-race finish, standings, record or garage flows.
        void EndLeg200(){
            if(R195Recovery.Current)R195Recovery.Current.EndRun200();
            splits[Stage]=Elapsed;CompletedStages=1;
            cues?.Play(4);
            if(gate){gate.Arm(driver);gate.Lock();}
            R196Practice.Complete(Elapsed);
        }
        void PracticeTick(float dt,bool xr){
            green-=dt;
            Stage=R196Practice.Stage;
            Practising=true;
            if(!Started){
                if(gate){gate.Arm(driver);gate.Lock();}
                if(R148Drive.Starting||!R196Practice.Ready){hud?.Hide();return;}
                initialised=true;
                Progress=lastProgress=R164Course.PlayerMetres;
            }else if(!R196Practice.Completed&&dt>0){
                noticeTime-=dt;
                float previous=Elapsed;
                if(!justLaunched)clock+=dt;
                Elapsed=(float)clock;
                Progress=R164Course.PlayerMetres;
                float end=R196Practice.EndMetres;
                bool cut=R200Event.Advance(previous,Elapsed,lastProgress,Progress,out float at);
                if(R200Event.Expired){
                    Progress=Mathf.Lerp(lastProgress,Progress,Mathf.InverseLerp(previous,Elapsed,at));
                    Elapsed=at;EndLeg200();
                }else if(!R164Course.Relocated&&lastProgress<end&&Progress>=end&&R200Event.Checks==R200Event.Sections){
                    Elapsed=Mathf.Lerp(previous,Elapsed,Mathf.InverseLerp(lastProgress,Progress,end));
                    Progress=end;CompletedStages=1;
                    if(R199SandRace.Racing)R199SandRace.Tick(this,driver,xr);
                    EndLeg200();
                }else if(cut){
                    Notify((R200Event.Circuit?"完成第 "+R200Event.Checks+" 圈":"通过计时门 "+R200Event.Checks)+"    "+R164RaceHud.Stamp(R200Event.Split(R200Event.Checks-1)),1.8f);
                }
                lastProgress=Progress;
            }
            if(R199SandRace.Racing&&!R196Practice.Completed){
                R199SandRace.Tick(this,driver,xr);
                if(Started&&R199SandRace.PlayerOut)EndLeg200();
            }
            justLaunched=false;
            if(R196Practice.Completed)hud?.Hide();
            else if(hud!=null)hud.Tick(this,driver,xr);
        }
        void LateUpdate(){
            if(R202Replay.Active){hud?.Hide();return;}
            if(!roster||!roster.CurrentCar||!R164Course.Ready){hud?.Hide();return;}
            ChooseCar(roster.CurrentCar);
            bool xr=simulate||(view&&view.XrActive);
            float dt=Time.timeScale>0&&!AudioListener.pause?Time.deltaTime:0;
            if(R199Resume.Pending){
                var saved=R199Resume.Data;
                if(!R199Resume.Grounded){hud?.Hide();return;}
                if(gate){gate.Arm(driver);gate.Lock();}
                Stage=saved.stage;Progress=lastProgress=R164Course.PlayerMetres;
                Position=saved.position;Elapsed=saved.elapsed;initialised=true;
                Practising=R196Practice.Active||saved.recovered;
                if(R199SandRace.Racing)R199SandRace.Tick(this,driver,xr);
                if(!CountingDown)Notify("松开油门，再踩下继续",1f);
                hud?.Tick(this,driver,xr);return;
            }
            if(R196Practice.Active){PracticeTick(dt,xr);return;}
            if(R148Drive.Starting||R197Warp.Busy){hud?.Hide();return;}
            noticeTime-=dt;quiet-=dt;cueDelay-=dt;green-=dt;
            float progress=R164Course.PlayerMetres;
            int stage=Mathf.Clamp(R164Course.PlayerStage,0,6);
            var flight=R161Flight.Current;
            var p=flight&&flight.Frame?flight.Frame.InverseTransformPoint(driver.transform.position):Vector3.zero;
            // Direct finale test grids may restart in the same scene. Never
            // unfreeze a result from a complete, validated run in this way.
            if(Finished&&Practising&&R164Course.Relocated&&(stage<6||p.z<Line-30)){
                Finished=false;Elapsed=lastSplit=0;clock=0;
                run=default;run.high=progress;
                CompletedStages=Passes=Passed=0;
                Stage=stage;Progress=lastProgress=progress;lastZ=p.z;
                FinalGap=0;quiet=.65f;Finishers=0;startedAt=Time.time;
                for(int k=0;k<times.Length;k++){times[k]=-1;metres[k]=0;board[k]=k-1;}
                for(int i=0;i<7;i++)splits[i]=-1;
            }
            if(!Started){
                var grid=R162Rivals.Current;
                Position=EventMode!=0?1:grid&&grid.Running&&grid.Count==FieldSize-1?Mathf.Clamp(grid.CoursePlace,1,FieldSize):FieldSize==8?4:3;
                Stage=stage;Progress=lastProgress=progress;
                Practising=stage!=0||progress>65||!R164Course.ValidRun;
                lastZ=p.z;initialised=true;
                if(Practising&&!freeSeek&&dt>0)Go();
                else if((!Practising||freeSeek)&&gate){gate.Arm(driver);if(CountingDown||freeSeek)gate.Lock();}
            }else if(!Finished&&dt>0){
                float previous=Elapsed;
                if(!justLaunched)clock+=dt;
                Elapsed=(float)clock;
                Progress=progress;
                bool relocated=R164Course.Relocated;
                if(!R164Course.ValidRun||R195Session.Recovered)Practising=true;
                if(stage>Stage){
                    if(stage!=Stage+1)Practising=true;
                    else{
                        float t=Mathf.InverseLerp(lastProgress,progress,R164Course.Start(stage));
                        CrossStage(Stage,Mathf.Lerp(previous,Elapsed,t));
                    }
                    Stage=stage;
                }else if(Practising&&relocated&&stage<Stage){
                    Stage=stage;lastSplit=Elapsed;
                }
                if(!slide&&R168Drift.Current&&R168Drift.Current.transform==driver.transform)slide=R168Drift.Current;
                if(EventMode!=3)ScoreRoad(dt,progress,relocated,flight,xr);
                Standings(dt,relocated);
                if(stage==6&&lastZ<Line&&p.z>=Line&&p.z-lastZ<8&&Mathf.Abs(p.x-529.534f)<15&&Mathf.Abs(p.y-126)<7){
                    float overrun=dt*(p.z-Line)/(p.z-lastZ);
                    Finish(Elapsed-overrun,overrun);
                }
                lastZ=p.z;lastProgress=progress;
            }
            justLaunched=false;
            if(Finished&&Finishers<FieldSize&&!(R199Season.Active&&R199Season.Counted))Results();
            if(hud!=null)hud.Tick(this,driver,xr);
        }
    }
}
