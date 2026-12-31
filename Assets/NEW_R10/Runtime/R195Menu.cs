using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.XR;
using XRDevices=UnityEngine.XR.InputDevices;
using Keys=UnityEngine.XR.CommonUsages;
using P=VRRacing.Desktop.R196Practice;
using K=VRRacing.Desktop.R196Settings;
using J=VRRacing.Desktop.R196Career;
using W=VRRacing.Desktop.R197Wheel;
using G=VRRacing.Desktop.R197Ghost;
using Warp=VRRacing.Desktop.R197Warp;
using S=VRRacing.Desktop.R195Session;

namespace VRRacing.Desktop
{
    // NEW R14.55. The shell is a scene-local view. No persistent cameras or input modules.
    [DefaultExecutionOrder(-1920)]
    public sealed partial class R195Menu:MonoBehaviour
    {
        enum Page { Off, Home, Cars, Grid, Guide, Career, Pause, Results, Restart, Leave, Exit, Tracks, Options, Display, Tasks, Badges, Stats, Waiting, Segment, Warp, Transfer, Times, Setup, Calibration, History, Detail, Records, RecordChange, Campaign, Library, Lineup, Podium, Profiles, DriverName, BackupConfirm, Season, SeasonTable, SeasonCup, Suspend, Continue, Restoring, Lost, Events, Garage, Workshop, Invoice, Parts, Prize, Honours, FinalBrief, Credits, Goals, Trophies, Reel, Screening, Film }
        enum ActionId { Start,Gallery,Help,Records,Exit,Select,Car,Next,Go,Prev,Mode,Field,Contact,Level,Weather,Back,Drive,Resume,Restart,Reset,Leave,Yes,No,Show,Report,Routes,Choose,Options,Tab,Edit,Default,Apply,Keep,Undo,Map,Station,Power,Tasks,Pick,Disable,Badges,Stats,Vehicle,Retry,Ghost,Jump,JumpHere,Times,Group,Bind,Device,Assist,Calibrate,Angle,Centre,Pedals,SaveSetup,DoneCal,AutoRange,Devices,History,HistoryStep,HistoryChoice,Campaign,RaceCareer,BadgePage,Library,MusicStep,Lineup,Podium,Opacity,Profiles,ProfileOp,Season,SandField,LoadProgress,SaveProgress,Stow,ReturnRoad,DropProgress,Events,EnterEvent,LapCount,Garage,PickCar,Parts,Fit,Shop,Pay,Prize,Appearance,Finale,Cinema,Pace203 }
        static readonly string[] WeatherNames={"干地","微雨","大雨","动态天气","城市雨夜"};
        static readonly string[] Rule={
            "与对手一起跑完全程，率先冲线。",
            "单车计时，挑战同车型、同天气下的最快纪录。",
            "稳定侧滑并回正得分，反向接续可叠加倍率。",
            "没有对手和排名，自由探索七段风景。"
        };
        R147Showroom hall;
        R164Race race;
        XrViewDirector director;
        R195Recovery rescue;
        R09Soundscape radio;
        Page page,back,guideFrom;
        int focus,slide,blockFor,hover=-1,resultCount=-1;
        bool xr,ready,hasSaved,sent,paused,oldPause,oldVisible,oldMenu,oldA,oldB,oldStick,sawCar;
        CursorLockMode oldLock;
        float oldSpeed,noticeUntil;
        string notice;
        Vector2 lastPointer;
        internal string ScreenName=>page.ToString();
        public static void OpenHall(R147Showroom room){
            if(!S.Enabled)return;
            R202Replay.Restore();S.Load();R199Resume.Hall();R199Season.Hall();R198History.Load();R198Campaign.Active=false;S.EndPractice();K.Load();W.Load();R198Devices.Load();J.Load();R201Bank.Load();R202Tape.Hall();S.Configured=true;S.Recovered=false;S.Blocked=true;
            var menu=room.gameObject.AddComponent<R195Menu>();menu.hall=room;
        }
        public static void OpenRace(R164Race owner){
            if(!S.Enabled)return;
            S.Blocked=P.Active||R199Resume.Pending||R202Replay.Pending;S.Load();R199Season.Bind(owner);R198History.Bind(owner);K.Load();W.Load();R198Devices.Load();G.Bind(owner);J.Bind(owner);R196Map.Bind(owner);R202Tape.Bind(owner);
            var shell=owner.gameObject.AddComponent<R195Menu>();
            shell.race=owner;shell.rescue=owner.gameObject.AddComponent<R195Recovery>();
        }
        Camera Eye=>hall?hall.Eye:director?director.ActiveCamera:null;
        bool IsVR=>hall?hall.InXR195:director&&director.XrActive;
        bool CanBrowse=>hall&&!hall.Loading&&hall.Garage&&hall.Garage.Active<0&&
            (!IsVR||hall.Visitor.Phase==R149Visitor.Stage.Browse);
        bool CanRestart=>rescue&&!rescue.Busy&&!R148Drive.Starting;
        void Start(){
            director=race?FindObjectOfType<XrViewDirector>():null;
            radio=race?FindObjectOfType<R09Soundscape>():null;
            xr=IsVR;
            ready=true;
            if(hall){if(R198Devices.First)OpenSetup198(true);else if(!ReturnSeason199())Switch(Page.Home);}
            else if(R202Replay.Pending){wait202=Time.realtimeSinceStartup;Switch(Page.Screening);}
            else if(R199Resume.Pending)Switch(Page.Restoring);
            else if(P.Active)Switch(Page.Waiting);
        }
        void PauseClock(){
            if(paused)return;
            oldSpeed=Time.timeScale;oldPause=AudioListener.pause;paused=true;
            Time.timeScale=0;AudioListener.pause=true;
        }
        void ReleaseClock(){
            if(!paused)return;
            paused=false;Time.timeScale=oldSpeed;AudioListener.pause=oldPause;
        }
        void Unlock(){
            if(!hasSaved){oldVisible=Cursor.visible;oldLock=Cursor.lockState;hasSaved=true;}
            if(!xr){Cursor.lockState=CursorLockMode.None;Cursor.visible=true;}
        }
        void LockAgain(){
            if(!hasSaved)return;
            Cursor.lockState=oldLock;Cursor.visible=oldVisible;hasSaved=false;
        }
        void Close(bool driving=false){
            page=Page.Off;
            if(canvas)canvas.gameObject.SetActive(false);
            ReleaseClock();LockAgain();
            if(hall&&!driving)hall.Menu195(false,S.Car);
            S.Blocked=false;blockFor=Time.frameCount+1;S.LastClose=blockFor;
        }
        void Switch(Page target,int selection=0){
            if(target==Page.Off){Close();return;}
            if(target==Page.Pause||target==Page.Segment)PauseClock();
            if(hall)hall.Menu195(true,S.Car);
            if(target==Page.Home)R198Campaign.Active=false;
            page=target;focus=selection;hover=-1;S.Blocked=true;
            if(Mouse.current!=null)lastPointer=Mouse.current.position.ReadValue();
            Unlock();
            if(!canvas)Create();
            canvas.gameObject.SetActive(true);
            Mount();Paint();
            if(page==Page.Home||page==Page.Setup)Debug.Log("R195 menu ready mode="+S.Mode+" car="+S.Car+" vr="+xr+" page="+page);
            if(S.Testing)Debug.Log("R195 PAGE "+page+" car="+S.Car+" mode="+S.Mode+" vr="+xr);
        }
        void Message(string s){notice=s;noticeUntil=Time.unscaledTime+2.5f;if(page!=Page.Off)Paint();}
        void Confirm(Page target){back=page;Switch(target,1);}
        void Help(){guideFrom=page;slide=0;Switch(Page.Guide);}
        void Save(){S.Save();}
        void Browse(){
            Save();Close();
        }
        void Begin(){
            if(!CanBrowse)return;
            if(R198Campaign.Active&&!R198Campaign.Allowed(S.Car)){Message("请在车库选择已拥有的车辆");return;}
            if(!S.Guided&&page!=Page.Guide){guideFrom=Page.Grid;slide=0;Switch(Page.Guide);return;}
            S.Guided=true;
            if(!hall.Drive195(S.Car)){Message("请先站稳并面向展车，等待追踪就绪");return;}
            S.Configured=true;S.Recovered=false;Save();Close(true);
        }
        void Cancel(){
            if(BackFilm202()||Back202Career()||Back201()||ProfileBack199()||SeasonBack199()||DeviceBack198())return;
            if(page==Page.Continue){Switch(Page.Home);return;}
            if(page==Page.Suspend){Switch(Page.Pause,5);return;}
            if(page==Page.Restoring||page==Page.Lost){Travel(true);return;}
            if(page==Page.Guide){if(slide>0){slide--;focus=0;Paint();}else Switch(guideFrom);return;}
            switch(page){
                case Page.Home:Confirm(Page.Exit);break;
                case Page.Lineup:Switch(Page.Grid);break;
                case Page.Podium:Switch(Page.Results);break;
                case Page.Library:Switch(Page.Options);break;
                case Page.History:case Page.Detail:case Page.Records:case Page.RecordChange:HistoryCancel();break;
                case Page.Campaign:Switch(Page.Career,4);break;
                case Page.Cars:Save();if(R198Campaign.Active){R198Campaign.Active=false;Switch(Page.Campaign);}
                    else if(P.Active){
                        int kind=R200Event.Kind,n=R198Desert.Active?9:P.Stage+1;
                        S.EndPractice();if(kind!=0)Switch(Page.Events,kind-1);else Switch(Page.Tracks,n);
                    }else Switch(Page.Home);break;
                case Page.Events:S.EndPractice();Switch(Page.Tracks,8);break;
                case Page.Tracks:S.EndPractice();Switch(Page.Home,1);break;
                case Page.Display:DisplayDecision(false);break;
                case Page.Options:W.Cancel();K.Cancel();Switch(hall?Page.Home:Page.Pause,4);break;
                case Page.Tasks:case Page.Badges:case Page.Stats:Switch(Page.Career,page==Page.Tasks?0:page==Page.Badges?1:2);break;
                case Page.Warp:if(quickWarp)Close();else Switch(Page.Pause);break;
                case Page.Times:Switch(hall?Page.Grid:Page.Results);break;
                case Page.Segment:case Page.Waiting:case Page.Transfer:return;
                case Page.Grid:Switch(Page.Cars);break;
                case Page.Career:Switch(Page.Home,3);break;
                case Page.Results:case Page.Pause:Close();break;
                case Page.Restart:case Page.Leave:case Page.Exit:Switch(back);break;
            }
        }
        void Change(ActionId what,int delta){
            if(what==ActionId.Pace203){
                if(!R199Season.ChangePace(delta))Message("赛季难度未保存");
                else{Switch(Page.Season,focus);Message("第一站结算后锁定赛季难度");}
                return;
            }
            if(what==ActionId.Cinema){UseFilm202(buttons[focus].value,delta);return;}
            if(Lock202Career(what,delta))return;
            if(ProfileAction199(what,buttons[focus].value,delta)||SeasonLock199(what)||DeviceAction198(what,delta))return;
            switch(what){
                case ActionId.LapCount:R200Event.SetLaps(5-R200Event.Laps);break;
                case ActionId.SandField:R199SandRace.Cycle(delta);break;
                case ActionId.BadgePage:FlipBadges198();break;
                case ActionId.HistoryStep:HistoryUse(what,buttons[focus].value,delta);return;
                case ActionId.MusicStep:MusicUse198(buttons[focus].value,delta);return;
                case ActionId.Opacity:G.Opacity+=delta*10;break;
                case ActionId.Station:if(radio){if(delta<0)radio.PreviousTrack();else radio.NextTrack();}break;
                case ActionId.Power:if(radio)radio.TogglePower();break;
                case ActionId.Map:R196Map.Visible=!R196Map.Visible;break;
                case ActionId.Tab:tab=(tab+5+delta)%5;focus=0;break;
                case ActionId.Group:wheelGroup=1-wheelGroup;break;
                case ActionId.Ghost:G.Enabled=!G.Enabled;break;
                case ActionId.Edit:K.Change(tab,buttons[focus].value,delta);break;
                case ActionId.Vehicle:statsSlot=(statsSlot+12+delta)%12;break;
                case ActionId.Car:for(int i=0;i<12;i++){S.Car=(S.Car+delta+12)%12;if(R198Campaign.Allowed(S.Car))break;}hall.Menu195(true,S.Car);break;
                case ActionId.Mode:if(R198Campaign.Active){Message("生涯赛事采用全程竞速");return;}S.Mode=(S.Mode+4+delta)%4;break;
                case ActionId.Level:S.Difficulty=(S.Difficulty+3+delta)%3;break;
                case ActionId.Contact:S.Contact=(S.Contact+3+delta)%3;break;
                case ActionId.Field:S.Field=4+2*((S.Field/2+1+delta)%3);break;
                case ActionId.Weather:S.Weather=(S.Weather+5+delta)%5;break;
                default:return;
            }
            Paint();
        }
        void Travel(bool toHall){
            var previous=page;
            Close();
            if(!rescue||!rescue.Reload(toHall)){
                Switch(previous==Page.Results?Page.Results:P.Active&&(P.Completed||P.Failed)?Page.Segment:Page.Pause);
                Message("当前正在切换场景，请稍后再试");
            }else{
                R198History.Leaving(race,toHall);
                if(!toHall)R199Resume.Retry();
            }
        }
        void Fire(ActionId what,int key=0){
            if(Use201(what,key)||ProfileAction199(what,key,1)||DeviceAction198(what,1))return;
            switch(what){
                case ActionId.Cinema:UseFilm202(key,1);break;
                case ActionId.Finale:Use202Career(key);break;
                case ActionId.Season:SeasonUse199(key);break;
                case ActionId.SaveProgress:Switch(Page.Suspend,1);break;
                case ActionId.LoadProgress:Switch(Page.Continue);break;
                case ActionId.ReturnRoad:Continue199();break;
                case ActionId.Stow:
                    if(R199Resume.Suspend(race,rescue))Travel(true);else Message(R199Resume.Issue);
                    break;
                case ActionId.History:R198Campaign.Active=false;OpenHistory();break;
                case ActionId.HistoryStep:case ActionId.HistoryChoice:HistoryUse(what,key,1);break;
                case ActionId.Library:R198Music.Scan();Switch(Page.Library);break;
                case ActionId.Lineup:Switch(Page.Lineup);break;
                case ActionId.Podium:Switch(Page.Podium);break;
                case ActionId.Campaign:Switch(Page.Campaign);break;
                case ActionId.RaceCareer:
                    S.EndPractice();R198Campaign.Active=true;S.Mode=0;
                    if(!R198Campaign.Allowed(S.Car))S.Car=0;
                    Switch(Page.Cars);break;
                case ActionId.Start:R198Campaign.Active=false;S.EndPractice();Switch(Page.Cars);break;
                case ActionId.Routes:Switch(Page.Tracks);break;
                case ActionId.Events:Switch(Page.Events);break;
                case ActionId.EnterEvent:R198Desert.Select(key==4?1:4,key);Switch(Page.Cars);break;
                case ActionId.Choose:if(key==0)S.EndPractice();else if(key==8)R198Desert.Select();else S.BeginPractice(key-1);Switch(Page.Cars);break;
                case ActionId.Retry:Travel(false);break;
                case ActionId.Jump:quickWarp=false;Switch(Page.Warp);break;
                case ActionId.JumpHere:Transfer(key);break;
                case ActionId.Times:Switch(Page.Times);break;
                case ActionId.Bind:W.Capture(key);Paint();break;
                case ActionId.Options:K.Begin(xr);W.Begin();wheelGroup=0;tab=0;Switch(Page.Options);break;
                case ActionId.Default:if(tab==4)W.Defaults();else K.Defaults(tab);Paint();break;
                case ActionId.Apply:
                    K.Apply();
                    if(K.Confirming){remaining=-1;Switch(Page.Display,1);}else SaveBindings();
                    break;
                case ActionId.Keep:case ActionId.Undo:DisplayDecision(what==ActionId.Keep);break;
                case ActionId.Tasks:Switch(Page.Tasks,Mathf.Max(0,J.Selected));break;
                case ActionId.Pick:
                    R198Campaign.Active=false;S.EndPractice();J.Select(key);R198Campaign.MatchTask(key);
                    Save();Switch(Page.Cars);break;
                case ActionId.Disable:J.Select(-1);Switch(Page.Career);break;
                case ActionId.Badges:Switch(Page.Badges);break;
                case ActionId.Stats:statsSlot=S.Car;Switch(Page.Stats);break;
                case ActionId.Gallery:R198Campaign.Active=false;Browse();break;
                case ActionId.Help:Help();break;
                case ActionId.Records:Switch(Page.Career);break;
                case ActionId.Exit:Confirm(Page.Exit);break;
                case ActionId.Select:S.Car=key;hall.Menu195(true,key);Paint();break;
                case ActionId.Next:Change(ActionId.Car,1);break;
                case ActionId.Prev:Change(ActionId.Car,-1);break;
                case ActionId.Go:Save();Switch(Page.Grid);break;
                case ActionId.Drive:Begin();break;
                case ActionId.Back:case ActionId.No:Cancel();break;
                case ActionId.Resume:Close();break;
                case ActionId.Restart:Confirm(Page.Restart);break;
                case ActionId.Reset:Close();if(!rescue.ResetCar()&&string.IsNullOrEmpty(rescue.Hint))R164Race.Toast("请在正常行驶区复位");break;
                case ActionId.Leave:if(page==Page.Results||page==Page.Segment)Travel(true);else Confirm(Page.Leave);break;
                case ActionId.Report:Switch(Page.Results);break;
                case ActionId.Show:Close();if(R164Finish.Current)R164Finish.Current.Showcase(!R164Finish.Current.Showing);break;
                case ActionId.Yes:
                    if(page==Page.Exit){Save();Application.Quit();return;}
                    Travel(page==Page.Leave);break;
                default:Change(what,1);break;
            }
        }
        void TutorialEnd(){
            S.Guided=true;Save();
            if(guideFrom==Page.Grid)Begin();else Switch(guideFrom);
        }
        void Use(int index,int delta=0){
            if(index<0||index>=count)return;
            var a=buttons[index].action;
            if(page==Page.Guide){
                if(a==ActionId.Back){Cancel();return;}
                if(a==ActionId.Drive||slide==2){TutorialEnd();return;}
                slide++;focus=0;Paint();return;
            }
            if(delta!=0){Change(a,delta);return;}
            Fire(a,buttons[index].value);
        }
        void TrackRun(){
            if(page==Page.Film||page==Page.Screening){TickFilm202();return;}
            if(!resultsShown&&(race.Finished||P.Completed))R202Tape.Finish(race);
            if(P.Completed&&R199Season.Sand){
                if(!sent){sent=true;J.FinishSand200(race);S.RecordSand200(race);}
                bool updated=R199SandRace.Resolve();
                TickSeason199();
                if(!resultsShown){resultsShown=true;Switch(Page.Results);}
                else if(updated&&page==Page.Results)Paint();
                return;
            }
            TickSeason199();
            if(R199Resume.Pending){
                if(R199Resume.Failed){if(page!=Page.Lost)Switch(Page.Lost);return;}
                if(R199Resume.Grounded&&page==Page.Restoring)Close();
                return;
            }
            if(P.Active){
                if(page==Page.Off&&rescue&&rescue.Hint!=lastHint){lastHint=rescue.Hint;if(!string.IsNullOrEmpty(lastHint))R164Race.Toast(lastHint);}
                if(page==Page.Waiting&&P.Ready)Close();
                if(page==Page.Segment&&R199SandRace.Racing&&R199SandRace.Resolve())Paint();
                if((P.Failed||P.Completed)&&!resultsShown){
                    resultsShown=true;Switch(Page.Segment);
                }
                return;
            }
            if(!sawCar&&race.Slot>=0&&race.Slot<12){
                sawCar=true;S.Car=race.Slot;Save();
            }
            if(!sent&&race.Finished){
                sent=true;R197Times.Finish(race);J.Finish(race);S.Record(race);
            }
            if(!R164Finish.Current)return;
            if(!resultsShown&&race.Finished&&R164Finish.Current.Parked&&page==Page.Off){
                resultsShown=true;Show202Result();
            }
            if((page==Page.Results||page==Page.Podium)&&resultCount!=race.Finishers){resultCount=race.Finishers;Paint();}
            if(page==Page.Off&&rescue&&rescue.Hint!=lastHint){
                lastHint=rescue.Hint;
                if(!string.IsNullOrEmpty(lastHint))R164Race.Toast(lastHint);
            }
        }
        string lastHint;
        bool resultsShown;
        void Update(){
            if(!ready||(!hall&&!race))return;
            TickDevices198();TickProfiles199();
            if(hall&&page!=Page.Off&&!hall.Eye)return;
            if(race){
                TrackRun();
                if((page==Page.Results||page==Page.Segment)&&award201!=R201Bank.Last){award201=R201Bank.Last;Paint();}
            }
            if(page==Page.Transfer&&!Warp.Busy){
                Close();R164Race.Toast(Warp.Hint);return;
            }
            if(page==Page.Options&&W.Capturing){
                if(W.Poll())Paint();
                return;
            }
            if(page==Page.Display){
                if(K.Tick()||!K.Confirming){Switch(Page.Options);return;}
                int seconds=Mathf.CeilToInt(K.PendingSeconds);
                if(seconds!=remaining){remaining=seconds;Paint();}
            }
            if(page==Page.Options&&K.Capturing){
                if(K.PollKey())Paint();
                return;
            }
            if(page!=Page.Off&&(xr!=IsVR||mounted!=Eye||width!=Screen.width||height!=Screen.height)){
                xr=IsVR;
                if(page==Page.Options||page==Page.Display||page==Page.Setup||page==Page.Calibration)K.Device(xr);
                Unlock();Mount();Paint();
            }
            if(notice!=null&&Time.unscaledTime>noticeUntil){notice=null;if(page!=Page.Off)Paint();}
            var k=Keyboard.current;var pad=Gamepad.current;
            bool menu=false,ok=false,cancel=false,triggerHeld=false,aiming=false;
            int pointed=-1;Vector2 hit=default;
            Vector2 axis=pad!=null?(pad.dpad.ReadValue().sqrMagnitude>.35f?pad.dpad.ReadValue():pad.leftStick.ReadValue()):Vector2.zero;
            if(IsVR){
                var l=XRDevices.GetDeviceAtXRNode(XRNode.LeftHand);
                var r=XRDevices.GetDeviceAtXRNode(XRNode.RightHand);
                l.TryGetFeatureValue(Keys.menuButton,out menu);
                r.TryGetFeatureValue(Keys.primaryButton,out ok);
                r.TryGetFeatureValue(Keys.secondaryButton,out cancel);
                triggerHeld=r.TryGetFeatureValue(Keys.trigger,out float trigger)&&trigger>.78f;
                if(page!=Page.Off&&page!=Page.Waiting&&page!=Page.Transfer&&body)aiming=Aim(r,out hit,out pointed);
                if(!aiming&&triggerHeld)ok=true;
                if(l.TryGetFeatureValue(Keys.primary2DAxis,out Vector2 stick)&&stick.sqrMagnitude>.18f)axis=stick;
            }
            bool pick=aiming&&triggerHeld&&!oldTrigger;
            oldTrigger=triggerHeld;
            if(!aiming&&dot)dot.gameObject.SetActive(false);
            if(usedRay&&!aiming&&hover>=0){hover=-1;Refresh();}
            usedRay=aiming;
            bool nav=axis.sqrMagnitude>.42f&&!oldStick;
            oldStick=axis.sqrMagnitude>.15f;
            bool toggle=W.Menu||(menu&&!oldMenu)||(pad!=null&&pad.startButton.wasPressedThisFrame);
            bool backKey=W.Back||(cancel&&!oldB)||(k!=null&&k.escapeKey.wasPressedThisFrame)||(pad!=null&&pad.buttonEast.wasPressedThisFrame);
            bool confirm=W.Confirm||(ok&&!oldA)||(k!=null&&(k.enterKey.wasPressedThisFrame||k.numpadEnterKey.wasPressedThisFrame))||
                (pad!=null&&pad.buttonSouth.wasPressedThisFrame);
            oldA=ok;oldB=cancel;oldMenu=menu;
            if(page==Page.Restoring||page==Page.Screening&&!loadingFailed202)return;
            if(page==Page.Film&&FilmInput202(k,aiming,triggerHeld,hit))return;
            if(Time.frameCount<=blockFor||page==Page.Waiting||page==Page.Transfer)return;
            if(page==Page.Off){
                xr=IsVR;
                if(race){
                    W.TickRace(radio);
                    if(k!=null&&Warp.CanWarp&&(!radio||!radio.PanelOpen)){
                        if(k.f2Key.wasPressedThisFrame){quickWarp=true;PauseClock();Switch(Page.Warp);return;}
                        for(int i=0;i<7;i++){
                            var key=k[(Key)((int)Key.Digit1+i)];
                            if(key!=null&&key.wasPressedThisFrame){Transfer(i);return;}
                        }
                    }
                }
                if(workshopReturn!=Page.Off&&CanBrowse){
                    var go=workshopReturn;workshopReturn=Page.Off;Switch(go);return;
                }
                if(CanBrowse&&(toggle||(k!=null&&k.tabKey.wasPressedThisFrame))){
                    int selected=xr?hall.Visitor.Near:hall.Nearby;
                    if(selected>=0&&selected<12)S.Car=selected;
                    Switch(Page.Home);return;
                }
                if(race&&CanRestart&&(toggle||(k!=null&&k.escapeKey.wasPressedThisFrame))){
                    if(radio&&radio.PanelOpen){
                        if(toggle)radio.TogglePanel();
                        return;
                    }
                    Switch(race.Finished&&R164Finish.Current&&R164Finish.Current.Parked?Page.Results:Page.Pause);
                }
                return;
            }
            if(backKey||toggle){Cancel();return;}
            if((page==Page.Cars||page==Page.Home)&&!R198Campaign.Active&&W.Workshop&&CanBrowse){
                var from=page;
                Save();Close();
                if(hall.Workshop197(S.Car))workshopReturn=from;else {Switch(from);Message("请靠近展车后打开改装台");}
                return;
            }
            if(aiming){
                if(hover!=pointed){hover=pointed;if(pointed>=0&&page==Page.Garage){focus=pointed;Paint();}else Refresh();}
                if(pick){
                    if(pointed>=0){
                        focus=pointed;var b=buttons[focus];
                        Use(focus,b.step&&hit.x>b.rect.x+b.rect.width*.48f&&hit.x<b.rect.x+b.rect.width*.78f?-1:0);
                    }
                    return;
                }
            }
            if(xr&&(W.Recenter||(k!=null&&k.hKey.wasPressedThisFrame)))Mount();
            if(!xr&&Mouse.current!=null&&body){
                var pointer=Mouse.current.position.ReadValue();
                bool click=Mouse.current.leftButton.wasPressedThisFrame;
                if(click||(pointer-lastPointer).sqrMagnitude>1f){
                    lastPointer=pointer;
                    RectTransformUtility.ScreenPointToLocalPointInRectangle(body,pointer,null,out Vector2 local);
                    Vector2 screen=new Vector2(local.x+800,450-local.y);
                    int over=-1;
                    for(int i=0;i<count;i++)if(buttons[i].rect.Contains(screen)){over=i;break;}
                    if(over!=hover){
                        hover=over;
                        if(over>=0&&PreviewSelection){focus=over;Paint();}else Refresh();
                    }
                    if(click&&hover>=0){
                        focus=hover;var b=buttons[focus];
                        Use(focus,b.step&&screen.x>b.rect.x+b.rect.width*.48f&&screen.x<b.rect.x+b.rect.width*.78f?-1:0);return;
                    }
                }
            }
            int dy=0,dx=0;
            if(nav){if(Mathf.Abs(axis.x)>Mathf.Abs(axis.y))dx=axis.x>0?1:-1;else dy=axis.y>0?-1:1;}
            if(k!=null){
                if(k.upArrowKey.wasPressedThisFrame||page!=Page.DriverName&&k.wKey.wasPressedThisFrame)dy=-1;
                if(k.downArrowKey.wasPressedThisFrame||page!=Page.DriverName&&k.sKey.wasPressedThisFrame)dy=1;
                if(k.leftArrowKey.wasPressedThisFrame||page!=Page.DriverName&&k.aKey.wasPressedThisFrame)dx=-1;
                if(k.rightArrowKey.wasPressedThisFrame||page!=Page.DriverName&&k.dKey.wasPressedThisFrame)dx=1;
            }
            if(W.Y!=0)dy=W.Y;
            if(W.X!=0)dx=W.X;
            if((page==Page.Home||page==Page.Cars)&&!R199Resume.Pending){
                if(W.Turn!=0)dx=W.Turn;
                if(W.Next||W.Prev)dx=W.Next?1:-1;
            }
            if(dx!=0||dy!=0||confirm)hover=-1;
            if(page==Page.Guide&&dx!=0){
                if(dx<0)Cancel();else Use(0);return;
            }
            if(page==Page.Garage&&focus<12&&(dx!=0||dy!=0)){
                int next=focus+(dy!=0?3*dy:dx);
                if(next<0)next=count-1;
                focus=Mathf.Min(next,count-1);Paint();return;
            }
            if(dx!=0&&(page==Page.Cars||page==Page.Home)){Change(ActionId.Car,dx);return;}
            if(page==Page.Film&&dx!=0&&focus==0){UseFilm202(5,dx);return;}
            if(dx!=0&&buttons[focus].step){Use(focus,dx);return;}
            if(dy!=0||dx!=0){
                focus=(focus+(dy!=0?dy:dx)+count)%count;
                if(page==Page.Cars&&buttons[focus].action==ActionId.Select){
                    S.Car=buttons[focus].value;hall.Menu195(true,S.Car);Paint();
                }else if(PreviewSelection)Paint();else Refresh();
                return;
            }
            if(confirm)Use(focus);
        }
        void OnDisable(){
            if(page==Page.Film)EndFilm202();
            if(page==Page.Display)K.ConfirmDisplay(false);
            if(page==Page.Options||page==Page.Display||page==Page.Library||page==Page.Calibration||page==Page.Setup){W.Cancel();K.Cancel();}
            ReleaseClock();LockAgain();S.Blocked=false;
            if(canvas)canvas.gameObject.SetActive(false);
        }
        void OnDestroy(){
            if(canvas)Destroy(canvas.gameObject);
            if(ink)Destroy(ink);
            if(font)Destroy(font);
            if(display)Destroy(display);
        }
    }
}
