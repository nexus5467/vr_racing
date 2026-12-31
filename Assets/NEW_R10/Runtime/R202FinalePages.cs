using UnityEngine;
using F=VRRacing.Desktop.R202Finale;
using Bank=VRRacing.Desktop.R201Bank;
using League=VRRacing.Desktop.R198Campaign;
using S=VRRacing.Desktop.R195Session;
using Cup=VRRacing.Desktop.R199Season;

namespace VRRacing.Desktop
{
    // NEW R14.62. The ceremony uses the existing world-space menu, so the headset
    // camera stays attached to the driver. All pages also support Back and focus.
    public sealed partial class R195Menu
    {
        Page honoursOrigin202,creditsOrigin202;
        bool finalGrid202;
        int originFocus202,finalLevel202=2;
        int oldMode202,oldWeather202,oldContact202,oldField202,oldLevel202;

        bool Lock202Career(ActionId what,int delta=1){
            if(page==Page.FinalBrief&&what==ActionId.Finale&&buttons[focus].value==12){
                finalLevel202=(finalLevel202+3+delta)%3;
                Paint();return true;
            }
            if(!finalGrid202||page!=Page.Grid)return false;
            if(what!=ActionId.Mode&&what!=ActionId.Contact&&what!=ActionId.Field&&
               what!=ActionId.Weather&&what!=ActionId.Level)return false;
            Message("冠军决战使用固定赛制，请返回简报改难度");
            return true;
        }
        bool Back202Career(){
            switch(page){
                case Page.Honours:
                    Switch(honoursOrigin202,originFocus202);return true;
                case Page.Trophies:Switch(Page.Honours,2);return true;
                case Page.Goals:Switch(Page.Honours,1);return true;
                case Page.FinalBrief:Switch(Page.Honours);return true;
                case Page.Credits:
                    Switch(creditsOrigin202==Page.Results?Page.Results:Page.Honours,
                        creditsOrigin202==Page.Results?0:3);return true;
                case Page.Cars:
                    if(!finalGrid202)return false;
                    F.Engaged=finalGrid202=League.Active=false;
                    S.Mode=oldMode202;S.Weather=oldWeather202;S.Field=oldField202;
                    S.Contact=oldContact202;S.Difficulty=oldLevel202;
                    Save();Switch(Page.FinalBrief);return true;
                default:return false;
            }
        }
        void Use202Career(int key){
            switch(key){
                case 0:
                    honoursOrigin202=page;originFocus202=focus;Switch(Page.Honours);break;
                case 1:Switch(Page.FinalBrief);break;
                case 2:Switch(Page.Goals);break;
                case 3:Switch(Page.Trophies);break;
                case 4:
                    if(!hall||Cup.Active){Message("回到展厅后，从生涯荣誉室发车");break;}
                    if(!F.Champion){Message("先在六站锦标赛中夺得赛季总冠军");break;}
                    if(!Bank.Flush()||Bank.Failed){Message("请检查车手存档");break;}
                    S.EndPractice();
                    oldMode202=S.Mode;oldWeather202=S.Weather;oldField202=S.Field;
                    oldContact202=S.Contact;oldLevel202=S.Difficulty;
                    S.Field=8;S.Weather=0;S.Contact=1;S.Difficulty=finalLevel202;S.Mode=0;
                    F.Engaged=finalGrid202=League.Active=true;
                    if(!League.Allowed(S.Car))S.Car=0;
                    Switch(Page.Cars);break;
                case 5:
                    if(!F.Cleared){Message("赢下冠军决战后即可回顾通关仪式");break;}
                    creditsOrigin202=page;Switch(Page.Credits);break;
                case 12:Lock202Career(ActionId.Finale,1);break;
            }
        }
        void Show202Result(){
            if(F.FinishedNow&&F.Cleared&&!Cup.Active){
                creditsOrigin202=Page.Results;
                Switch(Page.Credits);
            }else Switch(Page.Results);
        }
        void Paint202Career(){
            if(page==Page.FinalBrief)Brief202();
            else if(page==Page.Credits)Ending202();
            else if(page==Page.Goals)Goals202();
            else if(page==Page.Trophies)Trophies202();
            else Honours202();
        }
        void Trophy202(int x,int y,bool earned){
            Color metal=earned?Sand:Steel;
            // Bowl, stem, handles, bevel, and foot in canvas coordinates.
            for(int i=0;i<6;i++){
                int width=149-i*i*4;
                Q(x-width/2,y+13+i*14,width,15,metal,2);
            }
            Q(x-89,y,178,12,metal,3);
            for(int i=-1;i<=1;i+=2){
                int mid=x+i*92;
                Q(mid-17,y+19,36,7,metal);
                Q(mid+i*15-3,y+19,7,39,metal);
                Q(mid-23,y+54,47,7,metal);
            }
            Q(x-13,y+95,26,39,metal);
            Q(x-39,y+129,78,9,metal,3);
            Q(x-59,y+138,118,15,metal,3);
            Q(x-69,y+156,138,4,metal);
            if(earned){
                Q(x-51,y+20,11,42,Chalk,2);
                T("1",x-26,y+12,52,63,46,Dark,true,C);
            }
        }
        void Honours202(){
            Head("CAREER    /    "+R199Profiles.Name,"荣誉室");
            T("车手称号    "+F.Title,825,157,684,70,32,F.Champion?Sand:Mint,true,R);
            Q(76,259,462,411,Plate);Q(76,259,462,5,F.Champion?Sand:Steel);
            Trophy202(307,313,F.Champion);
            T(F.Champion?"赛季金杯":"赛季总冠军",93,504,428,62,34,Chalk,true,C);
            T(F.Champion?"已解锁冠军决战":"完成六站并登顶积分榜",100,576,415,50,21,F.Champion?Sand:Pale,true,C);
            Q(556,259,960,411,Plate);Q(556,259,960,5,Mint);
            T(F.Cleared?"冠军决战    /    已通关":F.Champion?"冠军决战    /    已开放":"冠军决战    /    未开放",588,284,878,56,31,Chalk,true);
            T(F.Cleared?"已拥有 HYPERCAR，随时可再战更高难度。":
                F.Champion?"跨越七段赛道，在浮岛第一个冲线，赢取 HYPERCAR。":"从「生涯与挑战」进入生涯，报名锦标赛。",591,349,877,54,23,Pale);
            for(int i=0;i<3;i++){
                int x=585+i*305;
                int count=i==0?Bank.Count:i==1?F.Mastered:F.BestStreak;
                T(i==0?"车辆收藏":i==1?"车型奖章":"最高连胜",x,445,275,44,22,Pale,true);
                T(count+(i<2?" / 12":" 场"),x,487,284,75,42,Mint,true);
                Q(x,571,260,6,Line);
                if(count>0)Q(x,571,260*Mathf.Min(1f,count/(i<2?12f:5f)),6,Mint);
            }
            T("每日印章    "+F.DailyCount+" 枚        /        当前连胜    "+F.Streak+" 场        /        生涯等级    Lv. "+League.Level,
                590,596,889,48,21,Sand,true);
            ButtonAt("冠军决战",ActionId.Finale,76,709,316,74,null,false,1);
            ButtonAt("每日与车型",ActionId.Finale,403,709,308,74,null,false,2);
            ButtonAt("奖杯陈列",ActionId.Finale,722,709,289,74,null,false,3);
            if(F.Cleared)ButtonAt("通关回顾",ActionId.Finale,1022,709,276,74,null,false,5);
            ButtonAt("返回",ActionId.Back,1309,709,207,74);
        }
        void Brief202(){
            Head("FINAL    /    07 SECTORS","冠军决战");
            T(F.Champion?"入场资格    赛季冠军":"需获得一次赛季总冠军",852,162,658,68,28,F.Champion?Mint:Sand,true,R);
            Q(76,260,684,410,Plate);Q(76,260,684,5,Mint);
            T("港湾起跑    /    浮岛决胜",107,282,627,67,31,Chalk,true);
            T("城市    盘山    石林    山口    大桥    海底    浮岛",109,354,619,55,22,Mint,true);
            T("八车竞速，干地，标准对抗。可使用已拥有的车辆及改装。\n\n以第一名完成全部七段。中途可以保存续赛，复位后须重跑。",109,419,604,217,23,Pale);
            Q(774,260,742,410,Plate);Q(774,260,742,5,Sand);
            T("通关奖励",807,289,668,49,25,Sand,true);
            T("HYPERCAR",804,348,668,73,51,Chalk,true);
            T("首胜赠车，保留已有改装。已购车不重复发放。\n挑战难度夺冠后获得称号「浮岛传奇」。",807,435,672,111,23,Pale);
            T(F.Cleared?"最佳    "+R164Race.DifficultyName(F.BestLevel)+"    /    "+TimeText(F.BestTime):
              "任何难度均可通关，失败后可重新挑战。",809,575,669,52,23,Mint,true);
            ButtonAt(!hall?"请先返回展厅":F.Champion?"选择参赛车辆":"尚未取得资格",ActionId.Finale,76,709,452,74,null,false,4);
            ButtonAt("难度",ActionId.Finale,540,709,496,74,R164Race.DifficultyName(finalLevel202),true,12);
            ButtonAt("返回荣誉室",ActionId.Back,1048,709,468,74);
        }
        void Goals202(){
            Head("DRIVER    /    GOALS","每日与车型挑战");
            T("已收集    "+F.Mastered+" / 12    枚车型奖章",894,161,621,73,25,Mint,true,R);
            Q(76,258,478,426,Plate);Q(76,258,478,5,Sand);
            T("每日挑战    /    "+System.DateTime.Today.ToString("MM.dd"),105,280,418,55,24,Sand,true);
            T(F.Daily[F.Today%4],102,337,418,95,30,Chalk,true);
            T(F.TodayDone?"今日印章已领取":"按发车日期结算，每天一枚",105,440,419,60,22,F.TodayDone?Mint:Pale,true);
            Q(105,508,415,1,Line);
            T("连胜纪录    /    "+F.Streak+" 场",105,519,410,58,23,Mint,true);
            T("连续赢得 3 场或 5 场竞速获奖杯。\n退赛、复位或未夺冠会中断连胜。",105,580,418,84,20,Pale);
            for(int i=0;i<12;i++){
                int x=568+i/6*482,y=258+i%6*72;
                bool earned=F.Master(i);
                Q(x,y,468,66,earned?Sub:Plate);Q(x,y,5,66,earned?Mint:Line);
                T(R147Showroom.Names[i],x+19,y+1,300,33,20,earned?Mint:Chalk,true);
                T(earned?"已获得":"待达成",x+325,y+2,120,34,18,earned?Mint:Steel,true,R);
                T(F.Tasks[i],x+19,y+32,423,32,18,Pale);
            }
            ButtonAt("返回荣誉室",ActionId.Back,76,710,478,74);
            T("驾驶相应车型正式完赛即可收集。允许普通试驾，复位、超时与淘汰出局不计。",575,709,938,75,20,Pale,true);
        }
        void Trophies202(){
            Head("GARAGE    /    COLLECTION","奖杯陈列");
            string[] labels={"赛季金杯","云巅车王","浮岛传奇","三连胜","连胜王牌","每日常客","全车入库","全能车手"};
            string[] details={"赢得锦标赛总冠军","赢得冠军决战","挑战难度赢得冠军决战",
                "最高连胜    "+F.BestStreak+" / 3","最高连胜    "+F.BestStreak+" / 5",
                "累计印章    "+F.DailyCount+" / 7","已拥有车辆    "+Bank.Count+" / 12","车型奖章    "+F.Mastered+" / 12"};
            bool[] gifts={F.Champion,F.Cleared,F.BestLevel==2,F.BestStreak>=3,F.BestStreak>=5,F.DailyCount>=7,Bank.Count==12,F.Mastered==12};
            int total=0;
            for(int i=0;i<8;i++){
                if(gifts[i])total++;
                int x=76+(i%4)*364,y=257+(i/4)*214;
                var colour=gifts[i]?Sand:Steel;
                Q(x,y,349,201,Plate);Q(x,y,349,5,colour);
                T((i+1).ToString("00")+"    /    "+(gifts[i]?"已收藏":"未获得"),x+21,y+18,301,43,20,colour,true);
                T(labels[i],x+19,y+66,313,66,32,gifts[i]?Chalk:Pale,true);
                T(details[i],x+22,y+139,310,44,19,Pale);
            }
            T("收藏进度    "+total+" / 8",910,167,603,70,29,Mint,true,R);
            ButtonAt("返回荣誉室",ActionId.Back,76,710,440,74);
        }
        void Ending202(){
            Head("VR RACING    /    FINISH","生涯通关");
            T(F.Title+"    /    "+R199Profiles.Name,727,159,789,78,30,Sand,true,R);
            Q(76,257,469,410,Plate);Q(76,257,469,5,Sand);
            Trophy202(310,303,true);
            T("冠军决战",98,492,426,61,33,Chalk,true,C);
            T(R164Race.DifficultyName(F.BestLevel)+"    /    "+TimeText(F.BestTime),102,564,420,59,25,Mint,true,C);
            Q(561,257,955,410,Plate);Q(561,257,955,5,Mint);
            T("从港湾到云巅",595,290,878,72,44,Chalk,true);
            T("驾驶 "+R147Showroom.Names[F.Winner]+" 赢得全程八车决战。",599,371,876,58,26,Pale,true);
            T("车库收藏    /    HYPERCAR",599,441,876,59,29,Sand,true);
            Q(600,519,865,1,Line);
            T("感谢你穿过城市、山路、海底与浮岛。\n车库和奖杯会保留，你可以继续挑战纪录或开启新赛季。",599,540,872,108,22,Pale);
            ButtonAt(creditsOrigin202==Page.Results?"查看比赛结算":"返回荣誉室",ActionId.Back,76,710,498,74);
            T("VR RACING     /     终点之后，仍可出发",648,710,855,74,21,Mint,true,R);
        }
    }
}
