using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.XR;
using XRDevices=UnityEngine.XR.InputDevices;
using Keys=UnityEngine.XR.CommonUsages;
using S=VRRacing.Desktop.R195Session;

namespace VRRacing.Desktop
{
    // NEW R14.55. The shell is a scene-local view. No persistent cameras or input modules.
    [DefaultExecutionOrder(-1920)]
    public sealed partial class R195Menu:MonoBehaviour
    {
        enum Page { Off, Home, Cars, Grid, Guide, Career, Pause, Results, Restart, Leave, Exit }
        enum ActionId { Start,Gallery,Help,Records,Exit,Select,Car,Next,Go,Prev,Mode,Field,Contact,Level,Weather,Back,Drive,Resume,Restart,Reset,Leave,Yes,No,Show,Report }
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
            S.Load();S.Configured=true;S.Recovered=false;S.Blocked=true;
            var menu=room.gameObject.AddComponent<R195Menu>();menu.hall=room;
        }
        public static void OpenRace(R164Race owner){
            if(!S.Enabled)return;
            S.Blocked=false;S.Load();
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
            if(hall)Switch(Page.Home);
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
            if(target==Page.Pause&&page!=Page.Pause)PauseClock();
            if(hall)hall.Menu195(true,S.Car);
            page=target;focus=selection;hover=-1;S.Blocked=true;
            if(Mouse.current!=null)lastPointer=Mouse.current.position.ReadValue();
            Unlock();
            if(!canvas)Create();
            canvas.gameObject.SetActive(true);
            Mount();Paint();
            if(page==Page.Home)Debug.Log("R195 menu ready mode="+S.Mode+" car="+S.Car+" vr="+xr);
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
            if(!S.Guided&&page!=Page.Guide){guideFrom=Page.Grid;slide=0;Switch(Page.Guide);return;}
            S.Guided=true;
            if(!hall.Drive195(S.Car)){Message("请先站稳并面向展车，等待追踪就绪");return;}
            S.Configured=true;S.Recovered=false;Save();Close(true);
        }
        void Cancel(){
            if(page==Page.Guide){if(slide>0){slide--;focus=0;Paint();}else Switch(guideFrom);return;}
            switch(page){
                case Page.Home:Confirm(Page.Exit);break;
                case Page.Cars:Save();Switch(Page.Home);break;
                case Page.Grid:Switch(Page.Cars);break;
                case Page.Career:Switch(Page.Home,3);break;
                case Page.Results:case Page.Pause:Close();break;
                case Page.Restart:case Page.Leave:case Page.Exit:Switch(back);break;
            }
        }
        void Change(ActionId what,int delta){
            switch(what){
                case ActionId.Car:S.Car=(S.Car+delta+12)%12;hall.Menu195(true,S.Car);break;
                case ActionId.Mode:S.Mode=(S.Mode+4+delta)%4;break;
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
                Switch(previous==Page.Results?Page.Results:Page.Pause);
                Message("当前正在切换场景，请稍后再试");
            }
        }
        void Fire(ActionId what,int key=0){
            switch(what){
                case ActionId.Start:Switch(Page.Cars);break;
                case ActionId.Gallery:Browse();break;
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
                case ActionId.Leave:if(page==Page.Results)Travel(true);else Confirm(Page.Leave);break;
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
            if(!sawCar&&race.Slot>=0&&race.Slot<12){
                sawCar=true;S.Car=race.Slot;Save();
            }
            if(!sent&&race.Finished){
                sent=true;S.Record(race);
            }
            if(!R164Finish.Current)return;
            if(!resultsShown&&race.Finished&&R164Finish.Current.Parked&&page==Page.Off){
                resultsShown=true;Switch(Page.Results);
            }
            if(page==Page.Results&&resultCount!=race.Finishers){resultCount=race.Finishers;Paint();}
            if(page==Page.Off&&rescue&&rescue.Hint!=lastHint){
                lastHint=rescue.Hint;
                if(!string.IsNullOrEmpty(lastHint))R164Race.Toast(lastHint);
            }
        }
        string lastHint;
        bool resultsShown;
        void Update(){
            if(!ready||(!hall&&!race))return;
            if(hall&&page!=Page.Off&&!hall.Eye)return;
            if(race)TrackRun();
            if(page!=Page.Off&&(xr!=IsVR||mounted!=Eye||width!=Screen.width||height!=Screen.height)){
                xr=IsVR;Unlock();Mount();Paint();
            }
            if(notice!=null&&Time.unscaledTime>noticeUntil){notice=null;if(page!=Page.Off)Paint();}
            var k=Keyboard.current;var pad=Gamepad.current;
            bool menu=false,ok=false,cancel=false;
            Vector2 axis=pad!=null?(pad.dpad.ReadValue().sqrMagnitude>.35f?pad.dpad.ReadValue():pad.leftStick.ReadValue()):Vector2.zero;
            if(IsVR){
                var l=XRDevices.GetDeviceAtXRNode(XRNode.LeftHand);
                var r=XRDevices.GetDeviceAtXRNode(XRNode.RightHand);
                l.TryGetFeatureValue(Keys.menuButton,out menu);
                r.TryGetFeatureValue(Keys.primaryButton,out ok);
                r.TryGetFeatureValue(Keys.secondaryButton,out cancel);
                if(r.TryGetFeatureValue(Keys.trigger,out float trigger)&&trigger>.78f)ok=true;
                if(l.TryGetFeatureValue(Keys.primary2DAxis,out Vector2 stick)&&stick.sqrMagnitude>.18f)axis=stick;
            }
            bool nav=axis.sqrMagnitude>.42f&&!oldStick;
            oldStick=axis.sqrMagnitude>.15f;
            bool toggle=(menu&&!oldMenu)||(pad!=null&&pad.startButton.wasPressedThisFrame);
            bool backKey=(cancel&&!oldB)||(k!=null&&k.escapeKey.wasPressedThisFrame)||(pad!=null&&pad.buttonEast.wasPressedThisFrame);
            bool confirm=(ok&&!oldA)||(k!=null&&(k.enterKey.wasPressedThisFrame||k.numpadEnterKey.wasPressedThisFrame))||
                (pad!=null&&pad.buttonSouth.wasPressedThisFrame);
            oldA=ok;oldB=cancel;oldMenu=menu;
            if(Time.frameCount<=blockFor)return;
            if(page==Page.Off){
                xr=IsVR;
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
            if(xr&&k!=null&&k.hKey.wasPressedThisFrame)Mount();
            if(!xr&&Mouse.current!=null&&body){
                var pointer=Mouse.current.position.ReadValue();
                bool click=Mouse.current.leftButton.wasPressedThisFrame;
                if(click||(pointer-lastPointer).sqrMagnitude>1f){
                    lastPointer=pointer;
                    RectTransformUtility.ScreenPointToLocalPointInRectangle(body,pointer,null,out Vector2 local);
                    Vector2 screen=new Vector2(local.x+800,450-local.y);
                    int over=-1;
                    for(int i=0;i<count;i++)if(buttons[i].rect.Contains(screen)){over=i;break;}
                    if(over!=hover){hover=over;Refresh();}
                    if(click&&hover>=0){
                        focus=hover;var b=buttons[focus];
                        Use(focus,b.step&&screen.x>b.rect.x+b.rect.width*.48f&&screen.x<b.rect.x+b.rect.width*.78f?-1:0);return;
                    }
                }
            }
            int dy=0,dx=0;
            if(nav){if(Mathf.Abs(axis.x)>Mathf.Abs(axis.y))dx=axis.x>0?1:-1;else dy=axis.y>0?-1:1;}
            if(k!=null){
                if(k.upArrowKey.wasPressedThisFrame||k.wKey.wasPressedThisFrame)dy=-1;
                if(k.downArrowKey.wasPressedThisFrame||k.sKey.wasPressedThisFrame)dy=1;
                if(k.leftArrowKey.wasPressedThisFrame||k.aKey.wasPressedThisFrame)dx=-1;
                if(k.rightArrowKey.wasPressedThisFrame||k.dKey.wasPressedThisFrame)dx=1;
            }
            if(dx!=0||dy!=0||confirm)hover=-1;
            if(page==Page.Guide&&dx!=0){
                if(dx<0)Cancel();else Use(0);return;
            }
            if(dx!=0&&(page==Page.Cars||page==Page.Home)){Change(ActionId.Car,dx);return;}
            if(dx!=0&&page==Page.Grid&&buttons[focus].step){Use(focus,dx);return;}
            if(dy!=0||dx!=0){
                focus=(focus+(dy!=0?dy:dx)+count)%count;
                if(page==Page.Cars&&buttons[focus].action==ActionId.Select){
                    S.Car=buttons[focus].value;hall.Menu195(true,S.Car);Paint();
                }else Refresh();
                return;
            }
            if(confirm)Use(focus);
        }
        void OnDisable(){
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
