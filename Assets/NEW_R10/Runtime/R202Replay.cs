using System;
using UnityEngine;
using W=VRRacing.Desktop.R197Wheel;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using S=VRRacing.Desktop.R195Session;
using P=VRRacing.Desktop.R196Practice;
using Tape=VRRacing.Desktop.R202Tape;
using View=VRRacing.Desktop.R202View;

namespace VRRacing.Desktop
{
    // NEW R14.62. A lobby screening loads the same road as a normal race.
    // It never issues a starting signal, changes a record, or consumes a resume.
    internal static class R202Replay
    {
        internal static bool Active,Pending;
        static int car,weather,mode,field;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset(){Active=Pending=false;}
        internal static bool Queue(){
            if(Pending||Active||!Tape.Ready||!Application.CanStreamedLevelBeLoaded(R147Showroom.Race))return false;
            var op=SceneManager.LoadSceneAsync(R147Showroom.Race,LoadSceneMode.Single);
            if(op==null)return false;
            op.allowSceneActivation=false;
            car=S.Car;mode=S.Regular199;weather=S.Weather;field=S.Field;
            Pending=true;S.EndPractice();R198Campaign.Active=false;
            S.Car=Tape.Slot(0);S.Mode=3;S.Configured=true;S.Weather=Tape.Weather;
            if(Tape.Sand)R198Desert.Select(1,Tape.Kind,Tape.Laps);
            else if(Tape.Course>=0)S.BeginPractice(Tape.Course);
            R147Catalogue.RequestRestart(S.Car);
            R170Transit.Board(true);R170Transit.Enter(op);
            return true;
        }
        internal static void Restore(){
            Active=false;
            if(!Pending)return;
            Pending=false;
            S.EndPractice();S.Car=car;S.Mode=mode;S.Weather=weather;S.Field=field;
        }
    }

    public sealed partial class R195Menu
    {
        static readonly string[] lenses202={"追尾","车内","路边","环绕","电影"};
        static readonly float[] speeds202={.25f,.5f,1,2,4};
        static readonly string[] rates202={"0.25×","0.5×","1×","2×","4×"};
        Page from202;
        float wait202,play202,range202;
        int slot202,index202,lens202,speed202,last202,fromButton202,stamp202=-1;
        bool stopped202,drag202,trigger202,hiding202,loadingFailed202;
        Vector2 orbit202;
        RawImage filmScreen202;
        RectTransform fill202,head202;
        Text clock202,driver202;
        string world202;
        internal float ReplayTime202=>play202;
        internal int ReplayCar202=>slot202;
        internal int ReplayView202=>lens202;
        internal bool ReplayPaused202=>stopped202;

        bool BackFilm202(){
            if(page==Page.Reel){Switch(Page.Home);return true;}
            if(page==Page.Screening){
                if(!hall&&loadingFailed202)LeaveFilm202();
                return true;
            }
            if(page!=Page.Film)return false;
            LeaveFilm202();return true;
        }
        void EndFilm202(){
            R202Replay.Active=false;
            if(filmScreen202){filmScreen202.texture=null;filmScreen202.gameObject.SetActive(false);}
            View.Close();
            drag202=trigger202=hiding202=false;
        }
        void LeaveFilm202(){
            bool screening=R202Replay.Pending;
            if(page==Page.Film)EndFilm202();
            if(screening){
                Close();
                if(!rescue||!rescue.Reload(true)){
                    loadingFailed202=true;
                    Switch(Page.Screening);
                }
            }else{
                if(from202!=Page.Segment)ReleaseClock();
                Switch(from202,fromButton202);
            }
        }
        void BeginFilm202(){
            if(!Tape.Ready){Message("暂无可播放的比赛");return;}
            from202=page;fromButton202=focus;
            PauseClock();R202Replay.Active=true;
            bool ok=false;
            try{ok=View.Open(race,xr);}
            catch(Exception ex){Debug.LogWarning("R202 camera "+ex.GetType().Name);}
            if(!ok){
                EndFilm202();
                if(from202!=Page.Segment)ReleaseClock();
                if(R202Replay.Pending){loadingFailed202=true;Switch(Page.Screening);}
                else Message("观赛相机尚未就绪");
                return;
            }
            stopped202=drag202=trigger202=hiding202=false;
            play202=0;range202=8;orbit202=new Vector2(32,15);
            slot202=lens202=0;speed202=2;index202=-1;last202=stamp202=-1;
            Switch(Page.Film);
            TickFilm202();
            if(S.Testing)Debug.Log($"R202 WATCH open grid={Tape.Count} duration={Tape.Duration:F3} frames={Tape.Frames} marks={Tape.MarkCount} fromHall={R202Replay.Pending}");
        }
        static bool Present202(float t,int id)=>Tape.Pose(t,id,out _,out _,out _,out _);
        void Seek202(float at){
            play202=Mathf.Clamp(at,0,Tape.Duration);
            last202=-1;
            if(play202>=Tape.Duration)stopped202=true;
        }
        void UseFilm202(int key,int delta){
            if(key==-1){
                if(hall)Switch(Page.Reel);
                else if(Tape.ThisRace)BeginFilm202();
                return;
            }
            if(key==-2){
                if(!CanBrowse||!R202Replay.Queue()){Message("请稍候，赛道资源尚未就绪");return;}
                Switch(Page.Screening);return;
            }
            if(key==-3){LeaveFilm202();return;}
            if(page!=Page.Film)return;
            switch(key){
                case 0:
                    if(play202>=Tape.Duration){Seek202(0);stopped202=false;}
                    else stopped202=!stopped202;
                    break;
                case 1:speed202=(speed202+delta+5)%5;break;
                case 2:
                    for(int k=0;k<Tape.Count;k++){
                        slot202=(slot202+Tape.Count+delta)%Tape.Count;
                        if(Present202(play202,slot202))break;
                    }
                    break;
                case 3:lens202=(lens202+5+delta)%5;break;
                case 4:
                    if(Tape.MarkCount==0){Message("本场未记录精彩时刻");return;}
                    index202=(index202<0?(delta>0?0:Tape.MarkCount-1):(index202+delta+Tape.MarkCount)%Tape.MarkCount);
                    Seek202(Tape.MarkTime(index202)-2.5f);
                    stopped202=false;
                    break;
                case 5:Seek202(play202+delta*5);break;
                case 6:orbit202.x=Mathf.Repeat(orbit202.x+delta*15+180,360)-180;break;
                case 7:orbit202.y=Mathf.Clamp(orbit202.y+delta*6,-5,70);break;
                case 8:range202=Mathf.Clamp(range202+delta,3,28);break;
                case 9:hiding202=!hiding202;break;
            }
            if(!Present202(play202,slot202))slot202=0;
            Paint();
        }
        void TickFilm202(){
            if(page==Page.Screening){
                if(loadingFailed202)return;
                if(P.Failed||!Tape.Ready||Time.realtimeSinceStartup-wait202>65){
                    loadingFailed202=true;Paint();return;
                }
                if(race&&race.Slot==Tape.Slot(0)&&R164Course.Ready&&(!P.Active||P.Ready)&&
                    !R148Drive.Starting&&Eye&&Time.realtimeSinceStartup-wait202>.7f){
                    BeginFilm202();
                }
                return;
            }
            if(page!=Page.Film||!R202Replay.Active)return;
            if(!stopped202&&!drag202&&!trigger202){
                play202+=Mathf.Min(.1f,Time.unscaledDeltaTime)*speeds202[speed202];
                if(play202>=Tape.Duration){Seek202(Tape.Duration);Paint();}
            }
            if(!Present202(play202,slot202)){slot202=0;Paint();}
            View.Draw(play202,slot202,lens202,orbit202,range202);
            if(hiding202||!clock202)return;
            float x=1456*Mathf.Clamp01(play202/Mathf.Max(.001f,Tape.Duration));
            fill202.sizeDelta=new Vector2(x,6);
            head202.anchoredPosition=new Vector2(66+x,-691);
            int stamp=(int)(play202*10);
            if(last202!=stamp){
                clock202.text=TimeText(play202)+"    /    "+TimeText(Tape.Duration);
                if(slot202==0)stamp202=-1;
                last202=stamp;
            }
            if(Tape.Pose(play202,slot202,out _,out _,out int stage,out _)&&stamp202!=stage){
                stamp202=stage;
                world202=Tape.Sand?R200Event.Name(Tape.Kind):R164Race.StageName(Mathf.Clamp(stage,0,6));
                driver202.text=world202+"   /   "+(slot202==0?"玩家":R198Drivers.Name(slot202-1))+"   ·   "+R147Showroom.Names[Tape.Slot(slot202)]+(slot202==0?"    /    "+Mathf.RoundToInt(Tape.Dials(play202).x)+" km/h":"");
            }
        }
        bool FilmInput202(Keyboard k,bool aiming,bool held,Vector2 hit){
            var mouse=Mouse.current;
            if(k!=null){
                if(k.spaceKey.wasPressedThisFrame){UseFilm202(0,1);return true;}
                if(k.vKey.wasPressedThisFrame){UseFilm202(3,1);return true;}
                if(k.tabKey.wasPressedThisFrame){UseFilm202(2,1);return true;}
                if(k.hKey.wasPressedThisFrame&&!xr){UseFilm202(9,1);return true;}
                if(k.commaKey.wasPressedThisFrame||k.periodKey.wasPressedThisFrame){
                    UseFilm202(4,k.commaKey.wasPressedThisFrame?-1:1);return true;
                }
            }
            if(hiding202){if(W.Back||W.Menu||k!=null&&k.escapeKey.wasPressedThisFrame)LeaveFilm202();return true;}
            if(xr){
                if(!held)trigger202=false;
                if(aiming&&held&&(trigger202||OnBar202(hit))){
                    trigger202=true;Slide202(hit.x);return true;
                }
                return false;
            }
            if(mouse==null)return false;
            if(!mouse.leftButton.isPressed)drag202=false;
            if(RectTransformUtility.ScreenPointToLocalPointInRectangle(body,mouse.position.ReadValue(),null,out Vector2 local)){
                Vector2 p=new Vector2(local.x+800,450-local.y);
                if(mouse.leftButton.wasPressedThisFrame&&OnBar202(p))drag202=true;
                if(drag202){Slide202(p.x);return true;}
            }
            if(lens202==3){
                if(mouse.rightButton.isPressed){
                    var d=mouse.delta.ReadValue();
                    orbit202.x=Mathf.Repeat(orbit202.x+d.x*.22f+180,360)-180;
                    orbit202.y=Mathf.Clamp(orbit202.y-d.y*.17f,-5,70);
                }
                float s=mouse.scroll.ReadValue().y;
                if(s!=0)range202=Mathf.Clamp(range202-Mathf.Sign(s),3,28);
            }
            return false;
        }
        static bool OnBar202(Vector2 p)=>p.y>=668&&p.y<=725&&p.x>=60&&p.x<=1540;
        void Slide202(float x){Seek202((x-72)/1456f*Tape.Duration);}
        void ReelPanel202(){
            bool wait=page==Page.Screening;
            Head("REPLAY    /    "+R199Profiles.Name,wait?loadingFailed202?"无法打开回放":"正在准备赛道":"赛事回放");
            Q(76,258,1444,388,Plate);Q(76,258,1444,5,Mint);
            if(!Tape.Ready||loadingFailed202){
                T(loadingFailed202?"回放场景或车辆未就绪":Tape.Status,122,309,1320,90,35,Chalk,true);
                T("跑完一场比赛即可回看。每位车手保留最近一场录像，旧版比赛记录不包含完整轨迹。",122,430,1298,106,26,Pale);
                ButtonAt(loadingFailed202?"返回展厅":"返回主菜单",ActionId.Back,76,706,525,76);
                return;
            }
            T(Tape.Label,116,289,1280,82,38,Chalk,true);
            T(TimeText(Tape.Duration)+"    /    "+Tape.Count+" 辆车    /    "+WeatherNames[Tape.Weather]+"    /    "+Tape.MarkCount+" 个精彩时刻",120,389,1320,51,26,Mint,true);
            Q(120,480,1354,6,Line);
            for(int i=0;i<Tape.MarkCount;i++)Q(120+1352*Tape.MarkTime(i)/Tape.Duration,475,3,16,Sand);
            T(wait?"正在加载车辆和路面，回放不会启动新比赛。":xr?"固定观赛屏    ·    右手指向时间轴后按住扳机拖动，B 返回":"空格暂停    ·    V 切镜头    ·    Tab 切车    ·    逗号和句号查看精彩时刻",119,508,1320,57,23,Pale,true);
            T(Tape.Status,120,566,1320,57,20,Sand);
            if(!wait){
                ButtonAt("播放最近一场",ActionId.Cinema,76,706,749,76,TimeText(Tape.Duration),false,-2);
                ButtonAt("返回主菜单",ActionId.Back,996,706,520,76);
            }
        }
        void FilmButton202(int x,int y,int w,string title,int key,bool adjustable=false){
            var b=new Button{action=ActionId.Cinema,value=key,rect=new Rect(x,y,w,61),step=adjustable};
            b.bg=Q(x,y,w,61,Plate,4);
            b.label=T(title,x+6,y,w-12,61,21,Chalk,true,C);
            buttons[count++]=b;
        }
        void FilmPanel202(){
            stamp202=last202=-1;
            if(xr){
                Q(0,0,1600,900,Dark);
                if(!filmScreen202){
                    filmScreen202=RectRoot("R202 XR cinema",body).gameObject.AddComponent<RawImage>();
                    filmScreen202.material=ink;filmScreen202.raycastTarget=false;
                }
                Place(filmScreen202.rectTransform,275,12,1050,590.625f);
                filmScreen202.texture=View.Screen;
            }
            if(hiding202)return;
            Q(-800,608,3200,480,new Color32(4,14,22,236));
            Q(72,633,6,30,Mint);
            driver202=T("",99,617,787,58,24,Chalk,true);
            string marker=index202<0?Tape.MarkCount+" 个精彩时刻":Tape.MarkName(index202)+"  "+(index202+1)+" / "+Tape.MarkCount;
            T(marker,875,617,285,58,21,Sand,true,R);
            clock202=T("",1169,617,355,58,24,Mint,true,R);
            Q(72,697,1456,6,Line);
            fill202=Q(72,697,1,6,Mint).rectTransform;
            for(int k=0;k<Tape.MarkCount;k++)Q(72+1456*Tape.MarkTime(k)/Tape.Duration,692,3,16,Sand);
            head202=Q(66,691,12,18,Chalk).rectTransform;
            FilmButton202(72,731,158,play202>=Tape.Duration?"从头播放":stopped202?"继续":"暂停",0);
            FilmButton202(242,731,190,"速度  "+rates202[speed202],1,true);
            FilmButton202(444,731,217,"车辆  "+(slot202+1)+" / "+Tape.Count,2,true);
            FilmButton202(673,731,200,"镜头  "+(slot202>0&&lens202==1?"前风挡":lenses202[lens202]),3,true);
            FilmButton202(885,731,231,"精彩时刻  ›",4,true);
            FilmButton202(1128,731,195,"跳转  ±5 秒",5,true);
            FilmButton202(1335,731,193,R202Replay.Pending?"返回展厅":"返回结算",-3);
            if(lens202==3){
                FilmButton202(72,807,219,"水平环绕  ‹ ›",6,true);
                FilmButton202(303,807,219,"俯仰  ‹ ›",7,true);
                FilmButton202(534,807,219,"镜头距离  ‹ ›",8,true);
                T(xr?"摇杆左右调整，B 返回":"右键拖动旋转，滚轮缩放，H 隐藏面板",775,810,742,55,20,Pale,true,R);
            }else{
                T(xr?"左摇杆选择   /   A 确认   /   右手拖动时间轴   /   B 返回":
                    W.Connected?"方向盘十字键选择 / 调整    ·    确认键切换    ·    返回键退出":
                    "空格 暂停     V 镜头     Tab 换车     , / . 精彩时刻     拖动时间轴     H 隐藏面板     Esc 返回",71,810,1448,57,20,Pale,false,C);
            }
        }
    }
}
