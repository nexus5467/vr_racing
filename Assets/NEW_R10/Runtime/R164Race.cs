using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using XRDevices=UnityEngine.XR.InputDevices;

namespace VRRacing.Desktop
{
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
        static readonly float[] scratch=new float[12*3*8*3*3*R171Event.WeatherCount];
        static bool loaded,isolated;
        static int difficulty,field,contact;
        public static int ContactLevel {get{Init();return contact;}}
        public static string ContactName(int level)=>Contacts[Mathf.Clamp(level,0,2)];
        public static bool TrySetContactLevel(int level,bool persist=true){
            Init();
            if((uint)level>=3||(Current&&Current.ContactLocked))return false;
            contact=level;
            if(persist&&!isolated){
                PlayerPrefs.SetInt(Prefix+"Contact",level);
                PlayerPrefs.Save();
            }
            if(Current)Current.RefreshBest();
            return true;
        }
        static bool ValidSize(int size)=>size==4||size==6||size==8;
        public static int FieldSize {get{Init();return field;}}
        public static bool TrySetFieldSize(int size,bool persist=true){
            Init();
            if(!ValidSize(size)||(Current&&Current.DifficultyLocked))return false;
            field=size;
            if(persist&&!isolated){
                PlayerPrefs.SetInt(Prefix+"Field",size);
                PlayerPrefs.Save();
            }
            if(Current){Current.Position=size==8?4:3;Current.RefreshBest();}
            return true;
        }
        public static R164Race Current {get;private set;}
        public static int Difficulty {get{Init();return difficulty;}}
        public static bool Isolated {get{Init();return isolated;}}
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
            if(persist&&!isolated){
                PlayerPrefs.SetInt(Prefix+"Level",level);
                PlayerPrefs.Save();
            }
            if(Current)Current.RefreshBest();
            return true;
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Clear(){
            loaded=false;Current=null;
            System.Array.Clear(scratch,0,scratch.Length);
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
        static int Record(int slot,int level,int part,int size,int strength){
            int mode=strength==1?0:strength==0?1:2;
            return ((mode*3+(size-4)/2)*12*3+slot*3+level)*8+part+R170Weather.Mode*(12*3*8*3*3);
        }
        static float Read(int slot,int level,int part,int size,int strength){
            if(!ValidSize(size)||(uint)strength>=3)return -1;
            if((uint)slot>=12||(uint)level>=3||(uint)part>=8)return -1;
            Init();
            int index=Record(slot,level,part,size,strength);
            float t=isolated?scratch[index]:PlayerPrefs.GetFloat(Prefix+index,-1);
            return t>0&&t<float.PositiveInfinity?t:-1;
        }
        static void Write(int slot,int level,int part,float time){
            int index=Record(slot,level,part,FieldSize,ContactLevel);
            if(isolated)scratch[index]=time;
            else PlayerPrefs.SetFloat(Prefix+index,time);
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
        R164RaceHud hud;
        R164RaceCues cues;
        R165StartGate gate;
        double clock,remaining;
        float fieldTime,contactTime,green;
        bool fieldHeld,contactHeld,justLaunched,weatherChord;
        float weatherTime;
        internal void WeatherChanged(){
            if(Started&&!Finished)Practising=true;
            if(!Finished)RefreshBest();
            Notify("天气    "+R170Weather.Name+(Started?"    练习场次":""),2f);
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
            Position=FieldSize==8?4:3;
            Current=this;
            roster=FindObjectOfType<PlayerVehicleSwitcher>();
            view=FindObjectOfType<XrViewDirector>();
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
        void RefreshBest(){PreviousBest=Best(Slot,Difficulty);}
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
            Slot=roster.CurrentIndex;
            if(!Finished)RefreshBest();
        }
        // Restore the input source right after the vehicle physics scripts,
        // before LateUpdate, driver telemetry, or a replay can inspect it.
        void FixedUpdate(){if(!Started&&gate&&gate.enabled)gate.Unmask();}
        void Update(){
            if(!roster||!roster.CurrentCar||Time.timeScale<=0||Finished)return;
            ChooseCar(roster.CurrentCar);
            if(RaceModeManager.IsFreeRoam){
                if(gate)gate.Release();
                remaining=Countdown=0;
                return;
            }
            bool xr=simulate||(view&&view.XrActive);
            var key=Keyboard.current;
            if(RaceModeManager.IsCompetitive){
                if(key!=null&&key.nKey.wasPressedThisFrame)R171Event.ChooseEight(true);
                if(key!=null&&key.f1Key.wasPressedThisFrame)Cycle();
                if(key!=null&&key.f11Key.wasPressedThisFrame)CycleField();
                if(key!=null&&key.f12Key.wasPressedThisFrame)CycleContact();
            }
            if(xr){
                bool hold=XRDevices.GetDeviceAtXRNode(XRNode.LeftHand).TryGetFeatureValue(UnityEngine.XR.CommonUsages.primaryButton,out var x)&&x;
                var right=XRDevices.GetDeviceAtXRNode(XRNode.RightHand);
                bool select=right.TryGetFeatureValue(UnityEngine.XR.CommonUsages.primaryButton,out var a)&&a;
                float holdDt=Mathf.Min(Time.unscaledDeltaTime,.1f);
                bool weather=!DifficultyLocked&&!R148Drive.Starting&&HoldWeather(hold,select,holdDt);
                if(RaceModeManager.IsCompetitive){
                    if(!simulate||hold)HoldDifficulty(!weather&&hold,holdDt);
                    if(!simulate||select)HoldFieldSize(!weather&&select,holdDt);
                    bool change=right.TryGetFeatureValue(UnityEngine.XR.CommonUsages.secondaryButton,out var b)&&b;
                    if(!simulate||change)HoldContactLevel(change,Mathf.Min(Time.unscaledDeltaTime,.1f));
                }
            }
            if(Started||R148Drive.Starting||!R164Course.Ready||!initialised||AudioListener.pause)return;
            if(R164Course.PlayerStage!=0||R164Course.PlayerMetres>65||!R164Course.ValidRun)return;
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
                remaining=Countdown=3;
                noticeTime=0;
                if(gate){gate.Arm(driver);gate.Lock();}
                cues?.Play(3);
            }
        }
        void Go(){
            if(gate)gate.Release();
            Started=true;remaining=Countdown=0;
            startedAt=Time.time;
            justLaunched=true;
            Stage=Mathf.Clamp(R164Course.PlayerStage,0,6);
            Practising=Stage!=0||Progress>65||!R164Course.ValidRun;
            confirmed=candidate=Position;
            clock=0;
            quiet=.65f;
            Notify(Practising?"练习    不写入纪录":"发车",1.3f);
            if(!Practising){green=.92f;cues?.Play(0);}
        }
        void CrossStage(int stage,float time){
            if((uint)stage>=7||splits[stage]>=0)return;
            splits[stage]=Mathf.Max(0,time-lastSplit);
            lastSplit=time;
            CompletedStages++;
            if(stage==6)return;
            Notify(StageName(stage)+"    "+R164RaceHud.Stamp(splits[stage]),2.6f);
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
            if(CompletedStages!=7||Slot<0||Slot>=12)Practising=true;
            if(!Practising&&RaceModeManager.IsCompetitive){
                NewBest=PreviousBest<0||Elapsed<PreviousBest;
                bool changed=NewBest;
                if(NewBest)Write(Slot,Difficulty,7,Elapsed);
                for(int i=0;i<7;i++){
                    float best=BestSplit(Slot,Difficulty,i);
                    if(splits[i]>0&&(best<0||splits[i]<best)){
                        Write(Slot,Difficulty,i,splits[i]);changed=true;
                    }
                }
                if(changed&&!isolated)PlayerPrefs.Save();
            }
            RaceGhostController.Current?.OnRaceFinished(Slot,Elapsed,!Practising);
            noticeTime=0;
            // A short rush of air at the line complements R08Passage's bell.
            times[0]=Elapsed;
            cues?.Play(4);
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
            if(!RaceModeManager.IsCompetitive){Position=1;HasGap=false;return;}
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
        void LateUpdate(){
            if(!roster||!roster.CurrentCar||!R164Course.Ready){hud?.Hide();return;}
            ChooseCar(roster.CurrentCar);
            bool xr=simulate||(view&&view.XrActive);
            if(R148Drive.Starting){hud?.Hide();return;}
            float dt=Time.timeScale>0&&!AudioListener.pause?Time.deltaTime:0;
            noticeTime-=dt;quiet-=dt;cueDelay-=dt;green-=dt;
            float progress=R164Course.PlayerMetres;
            int stage=Mathf.Clamp(R164Course.PlayerStage,0,6);
            if(RaceModeManager.IsFreeRoam){
                if(gate)gate.Release();
                Started=false;Finished=false;Practising=false;remaining=Countdown=0;
                Stage=stage;Progress=lastProgress=progress;initialised=true;
                if(hud!=null)hud.Tick(this,driver,xr);
                return;
            }
            var flight=R161Flight.Current;
            var p=flight&&flight.Frame?flight.Frame.InverseTransformPoint(driver.transform.position):Vector3.zero;
            // Direct finale test grids may restart in the same scene. Never
            // unfreeze a result from a complete, validated run in this way.
            if(Finished&&Practising&&R164Course.Relocated&&(stage<6||p.z<Line-30)){
                Finished=false;Elapsed=lastSplit=0;clock=0;
                CompletedStages=Passes=Passed=0;
                Stage=stage;Progress=lastProgress=progress;lastZ=p.z;
                FinalGap=0;quiet=.65f;Finishers=0;startedAt=Time.time;
                for(int k=0;k<times.Length;k++){times[k]=-1;metres[k]=0;board[k]=k-1;}
                for(int i=0;i<7;i++)splits[i]=-1;
            }
            if(!Started){
                var grid=R162Rivals.Current;
                Position=grid&&grid.Running&&grid.Count==FieldSize-1?Mathf.Clamp(grid.CoursePlace,1,FieldSize):FieldSize==8?4:3;
                Stage=stage;Progress=lastProgress=progress;
                Practising=stage!=0||progress>65||!R164Course.ValidRun;
                lastZ=p.z;initialised=true;
                if(Practising&&dt>0)Go();
                else if(!Practising&&gate){gate.Arm(driver);if(CountingDown)gate.Lock();}
            }else if(!Finished&&dt>0){
                float previous=Elapsed;
                if(!justLaunched)clock+=dt;
                Elapsed=(float)clock;
                Progress=progress;
                bool relocated=R164Course.Relocated;
                if(!R164Course.ValidRun)Practising=true;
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
                Standings(dt,relocated);
                if(stage==6&&lastZ<Line&&p.z>=Line&&p.z-lastZ<8&&Mathf.Abs(p.x-529.534f)<15&&Mathf.Abs(p.y-126)<7){
                    float overrun=dt*(p.z-Line)/(p.z-lastZ);
                    Finish(Elapsed-overrun,overrun);
                }
                lastZ=p.z;lastProgress=progress;
            }
            justLaunched=false;
            if(Finished&&Finishers<FieldSize)Results();
            if(hud!=null)hud.Tick(this,driver,xr);
        }
    }
}
