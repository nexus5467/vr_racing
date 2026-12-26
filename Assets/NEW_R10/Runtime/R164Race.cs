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
        static readonly string[] Regions={"城市","盘山","石林","山口","大桥","海底","终章"};
        static readonly float[] scratch=new float[12*3*8];
        static bool loaded,isolated;
        static int difficulty;
        public static R164Race Current {get;private set;}
        public static int Difficulty {get{Init();return difficulty;}}
        public static bool Isolated {get{Init();return isolated;}}
        public static string DifficultyName(int level)=>Levels[Mathf.Clamp(level,0,2)];
        public static string StageName(int stage)=>Regions[Mathf.Clamp(stage,0,6)];
        public static float Best(int slot,int level)=>Read(slot,level,7);
        public static float BestSplit(int slot,int level,int stage)=>(uint)stage<7?Read(slot,level,stage):-1;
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
            difficulty=isolated?1:Mathf.Clamp(PlayerPrefs.GetInt(Prefix+"Level",1),0,2);
        }
        static float Read(int slot,int level,int part){
            if((uint)slot>=12||(uint)level>=3||(uint)part>=8)return -1;
            Init();
            int index=(slot*3+level)*8+part;
            float t=isolated?scratch[index]:PlayerPrefs.GetFloat(Prefix+index,-1);
            return t>0&&t<float.PositiveInfinity?t:-1;
        }
        static void Write(int slot,int level,int part,float time){
            int index=(slot*3+level)*8+part;
            if(isolated)scratch[index]=time;
            else PlayerPrefs.SetFloat(Prefix+index,time);
        }

        public bool Started {get;private set;}
        public bool Finished {get;private set;}
        public bool Practising {get;private set;}
        public bool DifficultyLocked=>Started;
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
        double clock;
        float lastProgress,lastZ,lastSplit,noticeTime,quiet,changedFor,padTime,cueDelay;
        int confirmed=3,candidate=3,notified=3;
        bool padHeld,initialised;
        string notice;
        bool simulate;

        void Awake(){
            Init();
            Current=this;
            roster=FindObjectOfType<PlayerVehicleSwitcher>();
            view=FindObjectOfType<XrViewDirector>();
        }
        void OnEnable(){Current=this;}
        void Start(){
            if(!roster)roster=FindObjectOfType<PlayerVehicleSwitcher>();
            if(!view)view=FindObjectOfType<XrViewDirector>();
            hud=new R164RaceHud(transform,view);
            cues=new R164RaceCues(transform);
        }
        void OnDisable(){
            if(Current==this)Current=null;
            hud?.Hide();
        }
        void OnDestroy(){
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
        void RefreshBest(){PreviousBest=Best(Slot,Difficulty);}
        void Notify(string text,float duration){
            notice=text;noticeTime=duration;
        }
        void ChooseCar(PG.CarController current){
            if(driver==current&&Slot==roster.CurrentIndex)return;
            if(Started&&!Finished)Practising=true;
            driver=current;
            Slot=roster.CurrentIndex;
            if(!Finished)RefreshBest();
        }
        void Update(){
            if(!roster||!roster.CurrentCar||Time.timeScale<=0||Finished)return;
            ChooseCar(roster.CurrentCar);
            bool xr=simulate||(view&&view.XrActive);
            var key=Keyboard.current;
            if(key!=null&&key.f1Key.wasPressedThisFrame)Cycle();
            if(xr){
                bool hold=XRDevices.GetDeviceAtXRNode(XRNode.LeftHand).TryGetFeatureValue(UnityEngine.XR.CommonUsages.primaryButton,out var x)&&x;
                if(!simulate||hold)HoldDifficulty(hold,Mathf.Min(Time.unscaledDeltaTime,.1f));
            }
            if(Started||R148Drive.Starting||!R164Course.Ready||!initialised||AudioListener.pause)return;
            var control=driver.CarControl;
            if((control!=null&&control.Acceleration>.045f)||(driver.RB&&Vector3.ProjectOnPlane(driver.RB.velocity,Vector3.up).sqrMagnitude>.64f))
                Go();
        }
        void Go(){
            Started=true;
            Stage=Mathf.Clamp(R164Course.PlayerStage,0,6);
            Practising=Stage!=0||Progress>65||!R164Course.ValidRun;
            confirmed=candidate=Position;
            clock=0;
            quiet=.65f;
            Notify(Practising?"练习    不写入纪录":"发车",1.3f);
            cues?.Play(0);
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
            CrossStage(6,time);
            var racers=R162Rivals.Current;
            if(racers&&racers.Running){
                int place=1;
                float at=Time.time-overrun,leader=at;
                for(int i=0;i<3;i++){
                    float t=racers.FinishTime(i);
                    if(t>=0&&t<at){place++;leader=Mathf.Min(leader,t);}
                }
                Position=place;FinalGap=Mathf.Max(0,at-leader);
            }
            if(CompletedStages!=7||Slot<0||Slot>=12)Practising=true;
            if(!Practising){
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
            noticeTime=0;
            // The original finish chime belongs to R08Passage.
        }
        void Standings(float dt,bool reset){
            var racers=R162Rivals.Current;
            if(!racers||!racers.Running){HasGap=false;return;}
            int place=Position=Mathf.Clamp(racers.CoursePlace,1,4);
            float best=float.PositiveInfinity;
            for(int i=0;i<3;i++){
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
            Notify((delta>0?"完成超越    ":"被超越    ")+"P"+place+" / 4",1.55f);
            if(cueDelay<=0){
                cues?.Play(delta>0?1:2);
                cueDelay=.9f;
            }
        }
        void LateUpdate(){
            if(!roster||!roster.CurrentCar||!R164Course.Ready){hud?.Hide();return;}
            ChooseCar(roster.CurrentCar);
            bool xr=simulate||view.XrActive;
            if(R148Drive.Starting){hud?.Hide();return;}
            float dt=Time.timeScale>0&&!AudioListener.pause?Time.deltaTime:0;
            noticeTime-=dt;quiet-=dt;cueDelay-=dt;
            float progress=R164Course.PlayerMetres;
            int stage=Mathf.Clamp(R164Course.PlayerStage,0,6);
            var flight=R161Flight.Current;
            var p=flight&&flight.Frame?flight.Frame.InverseTransformPoint(driver.transform.position):Vector3.zero;
            // Direct finale test grids may restart in the same scene. Never
            // unfreeze a result from a complete, validated run in this way.
            if(Finished&&Practising&&R164Course.Relocated&&(stage<6||p.z<Line-30)){
                Finished=false;Elapsed=lastSplit=0;clock=0;
                CompletedStages=Passes=Passed=0;
                Stage=stage;Progress=lastProgress=progress;lastZ=p.z;
                FinalGap=0;quiet=.65f;
                for(int i=0;i<7;i++)splits[i]=-1;
            }
            if(!Started){
                Stage=stage;Progress=lastProgress=progress;
                Practising=stage!=0||progress>65;
                lastZ=p.z;initialised=true;
                if(Practising&&dt>0)Go();
            }else if(!Finished&&dt>0){
                float previous=Elapsed;
                clock+=dt;Elapsed=(float)clock;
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
            if(hud!=null)hud.Tick(this,driver,xr);
        }
    }
}
