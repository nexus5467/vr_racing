using UnityEngine;
using S=VRRacing.Desktop.R195Session;
using Save199=VRRacing.Desktop.R199Resume;

namespace VRRacing.Desktop
{
    public sealed partial class R195Menu
    {
        void ProfileChanged199(){
            S.EndPractice();S.SwitchSlot199();
            R196Career.Boot();R196Career.Load();
            R198History.Boot();R198History.Load();
            R197Ghost.Refresh199();R197Times.Reload199();
            Save199.Hall();R199Season.Reset();R199Season.Hall();R201Bank.Load();R202Tape.Hall();
            Switch(Page.Home);
        }
        void Continue199(){
            if(!CanBrowse)return;
            int car=S.Car,mode=S.Mode,field=S.Field,level=S.Difficulty,contact=S.Contact,weather=S.Weather,task=R196Career.Selected;
            bool allowed=Save199.Arm();
            if(!allowed||!hall.Drive195(S.Car)){
                S.EndPractice();S.Mode=mode;S.Car=car;S.Field=field;S.Difficulty=level;
                S.Contact=contact;S.Weather=weather;R196Career.Select(task);
                R198Campaign.Active=false;Save199.Hall();R199Season.Hall();
                Switch(Page.Home);Message(allowed?"请坐稳并等待设备就绪":"存档与当前赛季不符，进度已保留");return;
            }
            S.Guided=true;S.Configured=true;Save();Close(true);
        }
        void ResumePanel199(){
            bool stow=page==Page.Suspend;
            var x=Save199.Saved;
            if(page==Page.Lost){
                Head("CHECKPOINT    /    "+R199Profiles.Name,"未能安全恢复");
                T("路面尚未就绪或无法更新存档。返回展厅后可再次尝试。",79,336,1425,88,29,Chalk,true);
                ButtonAt("返回展厅",ActionId.Back,76,700,500,74);return;
            }
            if(!stow&&x==null)return;
            string road=stow?(R198Desert.Active?R200Event.Title:R164Race.StageName(race.Stage)):x.Track;
            bool desert=stow?R198Desert.Active:x.course==-2;
            bool waiting=page==Page.Restoring;
            Head("CHECKPOINT    /    "+R199Profiles.Name,stow?"保存并离开比赛":waiting?"正在恢复赛道":"继续比赛");
            Q(75,258,1445,366,Plate);Q(75,258,1445,5,Mint);
            T(R147Showroom.Names[stow?race.Slot:x.car]+"      /      "+WeatherNames[stow?R170Weather.Mode:x.weather],
                115,285,1348,55,25,Mint,true);
            T(road+"    "+(Mathf.Max(0,(stow?race.Progress:x.station)-(desert?R198Desert.StartAt:0))*.001f).ToString("0.00")+" km",
                112,352,838,96,46,Chalk,true);
            T(TimeText(stow?race.Elapsed:x.elapsed),954,352,511,96,47,Chalk,true,R,true);
            T(waiting?"等待轮胎接地，松开油门后再踩下继续。":stow?
                (x==null?"每个车手保留一个续赛位置。":"本次保存将替换该车手原有的续赛位置。"):
                "将在已到达的路段安全停稳。松开油门后再踩下，继续原计时和比赛。",
                116,471,1350,57,25,Chalk,true);
            T("保留计时、已完成赛段和已结算的漂移分。续赛不覆盖影子轨迹。",116,535,1346,58,23,Pale);
            if(waiting)return;
            ButtonAt(stow?"确认保存并返回展厅":"回到赛道",stow?ActionId.Stow:ActionId.ReturnRoad,75,701,694,76);
            ButtonAt("取消",ActionId.Back,796,701,720,76);
        }
    }
}
