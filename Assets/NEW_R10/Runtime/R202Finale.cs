using System;
using History=VRRacing.Desktop.R198History;
using Bank=VRRacing.Desktop.R201Bank;
using Cup=VRRacing.Desktop.R199Season;

namespace VRRacing.Desktop
{
    // NEW R14.62. Only a ticket from the honours room can complete the finale.
    // History preserves that ticket across a suspend, but never copies it on a normal retry from history.
    internal static class R202Finale
    {
        internal static bool Engaged,FinishedNow;
        internal static bool Champion=>Bank.HasCrown202||Cup.Titles>0;
        internal static bool Cleared=>BestLevel>=0;
        internal static int BestLevel=>Bank.Medal202-1;
        internal static int Winner=>Bank.Winner202;
        internal static float BestTime=>Bank.Time202;
        internal static int Streak=>Bank.Streak202;
        internal static int BestStreak=>Bank.BestStreak202;
        internal static int DailyCount=>Bank.Stamps202;
        internal static int Today=>(int)(DateTime.Today.Ticks/TimeSpan.TicksPerDay);
        internal static bool TodayDone=>Bank.Stamp202>=Today;
        internal static string Title=>BestLevel==2?"浮岛传奇":Cleared?"云巅车王":Champion?"金冠车手":
            BestStreak>=5?"连胜王牌":Mastered==12?"全能车手":"港湾新星";
        internal static bool Master(int slot)=>(uint)slot<12&&(Bank.Honours202&(1<<slot))!=0;
        internal static int Mastered {
            get{int n=0;for(int i=0;i<12;i++)if(Master(i))n++;return n;}
        }
        internal static readonly string[] Tasks={
            "跑完全程竞速","竞速登上领奖台","完成一次单人计时","八车竞速进入前三",
            "竞速中完成两次超车","沙海完成一次竞速","全程非干地完赛","赤湾多圈完赛",
            "全程漂移取得分数","全程漂移连段两次","赢得追逐目标","非干地竞速进前三"
        };
        internal static readonly string[] Daily={
            "完成一场七段全程竞速","完成一场四车或以上竞速",
            "完成一场非干地赛事","竞速进入前三名"
        };
        internal static bool ModelGoal(History.Entry e){
            switch(e.car){
                case 0:return e.course==-1&&e.mode==0;
                case 1:return e.mode==0&&e.position<=3;
                case 2:return e.mode==1&&e.kind==0;
                case 3:return e.mode==0&&e.field==8&&e.position<=3;
                case 4:return e.mode==0&&e.passes>=2;
                case 5:return e.course==-2&&e.mode==0&&e.kind!=1;
                case 6:return e.course==-1&&e.weather!=0;
                case 7:return e.kind==1;
                case 8:return e.mode==2&&e.points>0;
                case 9:return e.mode==2&&e.chain>=2;
                case 10:return e.kind==3&&e.wonChase;
                case 11:return e.mode==0&&e.weather!=0&&e.position<=3;
                default:return false;
            }
        }
        internal static bool DailyGoal(History.Entry e,int day){
            switch(day%4){
                case 0:return e.course==-1&&e.mode==0;
                case 1:return e.mode==0&&e.field>=4;
                case 2:return e.weather!=0;
                default:return e.mode==0&&e.position<=3;
            }
        }
        internal static void Depart(History.Entry row)=>Bank.Depart202(row);
    }

    // The receipt ID, streak, collection, medal and any new ownership all commit
    // in the same transaction. Old wallets already contain their paid race IDs.
    internal static partial class R201Bank
    {
        internal static bool HasCrown202=>account!=null&&account.champion;
        internal static int Medal202=>account?.medal??0;
        internal static int Winner202=>account?.winner??0;
        internal static float Time202=>account?.bestFinal??0;
        internal static int Streak202=>account?.streak??0;
        internal static int BestStreak202=>account?.bestStreak??0;
        internal static int Honours202=>account?.honours??0;
        internal static int Stamps202=>account?.stamps??0;
        internal static int Stamp202=>account?.stampDay??0;

        // A normal rolling .bak predates the title or gift. Advance the fallback
        // once at these milestones, without charging or granting anything twice.
        static void ProtectMedal202(){
            if(account==null||pending!=null)return;
            string prior=Notice;
            if(!Write(account)){
                Failed=false;Notice=prior;
            }
        }
        static void RememberTitle202(){
            if(account==null||pending!=null||account.champion||Cup.Titles<=0||Cup.Damaged)return;
            var next=account.Duplicate();next.champion=true;
            pending=next;
            if(Write(next))ProtectMedal202();
        }
        static bool Classify202(Account next,History.Entry row){
            if(row.mode==0){
                next.streak=row.position==1&&!row.outOfRace?next.streak+1:0;
                next.bestStreak=Math.Max(next.bestStreak,next.streak);
            }
            if(row.outOfRace)return false;
            if(R202Finale.ModelGoal(row))next.honours|=1<<row.car;
            // The local start date, not the resume or payment time, owns this stamp.
            if(row.utc>0&&row.utc<=DateTime.MaxValue.Ticks){
                var start=new DateTime(row.utc,DateTimeKind.Utc).ToLocalTime();
                int day=(int)(start.Date.Ticks/TimeSpan.TicksPerDay);
                if(day>next.stampDay&&day<=R202Finale.Today&&R202Finale.DailyGoal(row,day)){
                    next.stampDay=day;
                    next.stamps++;
                }
            }
            if(!row.finale||!row.career||(!next.champion&&Cup.Titles<=0)||Cup.Active||
               row.mode!=0||row.course!=-1||row.stage!=6||row.weather!=0||row.contact!=1||
               row.field!=8||row.position!=1||row.parts==null||row.parts.Length!=7)return false;
            foreach(float split in row.parts)if(!(split>0&&split<=row.seconds+.05f))return false;
            bool improved=next.medal<row.level+1;
            if(improved||row.level+1==next.medal&&row.seconds<next.bestFinal){
                next.medal=row.level+1;next.bestFinal=row.seconds;next.winner=row.car;
            }
            next.champion=true;
            // A previously purchased Hypercar retains its price and all parts in
            // the balance equation. A first-time gift costs exactly zero.
            if((next.owned&8)==0){next.owned|=8;next.gifts|=8;}
            return improved;
        }
        internal static void Depart202(History.Entry row){
            var current=pending??account;
            if(current==null||current.streak==0||row==null||row.mode!=0||
               (row.course!=-1&&row.course!=-2)||row.outcome==History.Outcome.Finish||
               row.outcome==History.Outcome.Suspended||row.outcome==History.Outcome.Roam)return;
            var next=current.Duplicate();
            next.streak=0;pending=next;Write(next);
        }
    }
}
