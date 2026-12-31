using UnityEngine;
using J=VRRacing.Desktop.R196Career;
using League=VRRacing.Desktop.R198Campaign;

namespace VRRacing.Desktop
{
    // NEW R14.58. All pages use the same focus order, pointer hit boxes and XR canvas.
    public sealed partial class R195Menu
    {
        int badgePage198;
        void FlipBadges198(){badgePage198=1-badgePage198;}

        void Tasks198(){
            Head("CAREER    /    01","挑战任务");
            int completed=0;
            for(int i=0;i<J.TaskCount;i++){
                bool won=J.TaskWins(i)>0;
                if(won)completed++;
                ButtonAt(J.TaskName(i),ActionId.Pick,76+(i/6)*396,262+(i%6)*69,378,62,
                    i==J.Selected?"追踪中":won?"已完成":"未完成",false,i);
            }
            T("已完成    "+completed+" / "+J.TaskCount,975,167,539,67,27,Sand,true,R);
            int id=Mathf.Clamp(focus,0,J.TaskCount-1);
            Q(879,262,635,407,Plate);Q(879,262,5,407,Mint);
            T((id+1).ToString("00")+"    "+J.TaskName(id)+"    /    已达成 "+J.TaskWins(id)+" 次",912,282,572,52,23,Mint,true);
            T(J.TaskGoal(id),910,342,568,115,32,Chalk,true);
            Q(912,472,568,1,Line);
            string tip=id==8?"先跑出一次有效成绩，再用同车同天气刷新纪录。":
                "确认后自动匹配赛制，再选择车辆。";
            if(focus==J.TaskCount)tip="停止追踪会保留已完成的挑战次数。";
            T(tip,911,490,566,85,23,Pale);
            T("复位、自由驾驶和分段练习不计入挑战。",911,578,565,69,21,Sand);
            ButtonAt("停止追踪",ActionId.Disable,76,713,542,70);
            ButtonAt("返回生涯",ActionId.Back,1030,713,484,70);
        }

        void Badges198(){
            Head("CAREER    /    02","成就    "+J.UnlockedCount+" / "+J.BadgeCount);
            if(J.NewBadges>0)
                T("上场解锁    "+J.NewBadges+" 项",986,167,528,67,26,Sand,true,R);
            for(int i=0;i<8;i++){
                int id=badgePage198*8+i;
                int x=75+730*(i%2),y=263+(i/2)*107;
                bool yes=J.Unlocked(id),recent=J.JustEarned(id);
                Q(x,y,706,98,yes?Sub:Plate);Q(x,y,4,98,recent?Mint:yes?Sand:Line);
                T(J.BadgeName(id),x+30,y+5,422,50,26,recent?Mint:yes?Sand:Chalk,true);
                T(recent?"上场解锁":yes?"已解锁":"待达成",x+502,y+7,174,45,18,recent?Mint:yes?Sand:Steel,true,R);
                T(J.BadgeGoal(id),x+30,y+51,650,37,20,Pale);
            }
            ButtonAt("返回生涯",ActionId.Back,76,713,484,70);
            ButtonAt("成就翻页",ActionId.BadgePage,1030,713,484,70,(badgePage198+1)+" / 2",true);
        }

        void CampaignPage198(){
            Head("CAREER    /    05","生涯赛事");
            T("已拥有 "+R201Bank.Count+"    /    已开放 "+League.Available+"    /    12",942,167,571,67,27,Sand,true,R);
            int n=0,level=League.Level;
            for(int tier=1;tier<=League.MaxLevel;tier++){
                for(int slot=0;slot<J.CarCount;slot++){
                    if(League.UnlockLevel(slot)!=tier)continue;
                    bool ready=tier<=level||slot==3&&R202Finale.Cleared;
                    int x=76+(n%3)*307,y=262+(n/3)*105;
                    n++;
                    Q(x,y,292,95,ready?Sub:Plate);
                    Q(x,y,4,95,ready?Mint:Line);
                    T(R147Showroom.Names[slot],x+19,y+3,257,49,24,ready?Chalk:Pale,true);
                    T(ready?R201Bank.Owned(slot)?"可参赛":Credits201(R201Bank.Price(slot)):"Lv. "+tier+" 开售",x+20,y+45,252,43,20,ready?Mint:Steel,true);
                }
            }
            Q(1011,262,503,410,Plate);
            int lower=League.Threshold(level),upper=League.Threshold(level+1);
            bool full=level==League.MaxLevel;
            float progress=full?1f:(League.XP-lower)/(float)(upper-lower);
            T("Lv. "+level,1042,280,164,65,39,Chalk,true);
            T(League.XP+" XP",1197,286,284,55,25,Mint,true,R);
            Q(1045,358,435,6,Line);
            if(progress>0)Q(1045,358,435*progress,6,Mint);
            T(full?"所有车型已开放购买":"还需 "+(upper-League.XP)+" XP 升至 Lv. "+(level+1),1043,369,445,59,22,Sand,true);
            T("七段全程竞速，完赛 +100 XP\n冠军再加 40，亚军或季军加 20\n标准难度另加 10，挑战难度加 20",1043,429,445,127,21,Pale);
            Q(1045,567,435,1,Line);
            T("生涯仅限自有车，复位不计经验。\n普通赛事和展厅可使用全部车辆。",1043,577,448,82,21,Chalk);
            ButtonAt("生涯单场",ActionId.RaceCareer,76,713,433,70);
            ButtonAt("锦标赛",ActionId.Season,526,713,486,70,"赛季征程",false,ViewSeason);
            ButtonAt("返回生涯",ActionId.Back,1030,713,484,70);
            ButtonAt("我的车库",ActionId.Garage,970,115,543,57,Credits201(R201Bank.Balance));
        }
    }
}
