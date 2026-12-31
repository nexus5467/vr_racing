using UnityEngine;
using Cup=VRRacing.Desktop.R199Season;
using S=VRRacing.Desktop.R195Session;

namespace VRRacing.Desktop
{
    // NEW R14.59. The season uses the normal grid, input path, focus and XR canvas.
    public sealed partial class R195Menu
    {
        const int ViewSeason=0,EnterSeason=1,TableSeason=2,AwardsSeason=3,NextSeason=4,
            AnotherSeason=5,ConfirmSeason=6,SaveRound=7,StopSeason=8,SandMedals200=9;
        bool medals200;
        int lastFinish200=-1;
        bool confirmSeason;
        int lastWait199;
        Page tableFrom199;
        void SeasonButton199(string name,int id,int x,int width,string note=null){
            ButtonAt(name,ActionId.Season,x,711,width,73,note,false,id);
        }
        bool SeasonLock199(ActionId id){
            if(!Cup.Active||page!=Page.Grid)return false;
            if(!Cup.Sand&&id!=ActionId.Mode&&id!=ActionId.Weather&&id!=ActionId.Level&&id!=ActionId.Contact&&id!=ActionId.Field)return false;
            Message("锦标赛各站采用固定规则");return true;
        }
        bool ReturnSeason199(){
            if(!Cup.TakeNext())return false;
            if(!Cup.Enter()){Switch(Page.Season);return true;}
            Switch(Page.Cars);Message(Cup.Chapter(Cup.Round)+"    /    "+Cup.Title);
            return true;
        }
        bool SeasonBack199(){
            if(page==Page.Cars&&Cup.Active&&hall){
                Cup.Cancel();Switch(Page.Season);return true;
            }
            if(page==Page.Season){Switch(Page.Campaign,1);return true;}
            if(page==Page.Results&&Cup.Sand){
                if(medals200){medals200=false;Switch(Page.Results,2);}
                else Message("请选择下一站或返回展厅");
                return true;
            }
            if(page==Page.SeasonTable){Switch(tableFrom199,1);return true;}
            if(page!=Page.SeasonCup)return false;
            if(confirmSeason){confirmSeason=false;Switch(Page.SeasonCup);return true;}
            Switch(hall?Page.Season:Page.Results);
            return true;
        }
        void TickSeason199(){
            if(!Cup.Active||!race||!Cup.Finished(race))return;
            bool changed=Cup.Tick(race);
            if(page!=Page.Results)return;
            if(Cup.Sand&&lastFinish200!=Cup.Finishers(race)){
                lastFinish200=Cup.Finishers(race);changed=true;
            }
            if(!Cup.Invalid&&!Cup.Failed&&!Cup.Counted&&Cup.Remaining!=lastWait199){
                lastWait199=Cup.Remaining;changed=true;
            }
            if(changed)Paint();
        }
        void SeasonUse199(int key){
            switch(key){
                case ViewSeason:Cup.Load();Switch(Page.Season);break;
                case EnterSeason:
                    if(!Cup.Enter()){Message("赛季存档不可用，请检查或恢复存档");return;}
                    Switch(Page.Cars);break;
                case TableSeason:tableFrom199=page;Switch(Page.SeasonTable);break;
                case SandMedals200:
                    if(!Cup.Sand||!Cup.Counted){Message("名次确认后即可查看本站前三名");return;}
                    medals200=!medals200;Switch(Page.Results,medals200?0:2);break;
                case AwardsSeason:confirmSeason=false;Switch(Page.SeasonCup);break;
                case NextSeason:
                    if(!Cup.Counted&&!Cup.Invalid){Message("请等待本场计分完成");return;}
                    Cup.QueueNext();Travel(true);
                    if(page!=Page.Off)Cup.TakeNext();
                    break;
                case AnotherSeason:confirmSeason=true;Switch(Page.SeasonCup,1);break;
                case ConfirmSeason:
                    if(!Cup.NewSeason()){Message("无法创建新赛季，请检查存档");return;}
                    confirmSeason=false;Switch(Page.Season);break;
                case SaveRound:
                    Cup.Tick(race,true);Paint();break;
                case StopSeason:
                    if(!Cup.Counted&&!Cup.Invalid&&!Cup.Failed){Message("对手仍在冲线，请稍候");return;}
                    if(Cup.Failed){Confirm(Page.Leave);return;}
                    Travel(true);break;
            }
        }
        void SeasonPage199(){
            if(page==Page.SeasonTable){Table199();return;}
            if(page==Page.SeasonCup){Awards199();return;}
            Head("CHAMPIONSHIP    /    S"+Cup.Number.ToString("00"),"赛季征程");
            T((Cup.Legacy?"经典全程":"混合赛历")+"    /    八车    /    "+Cup.Done+" 场已完成",550,168,522,66,23,Mint,true,R);
            for(int c=0;c<3;c++){
                int x=76+c*486;
                bool here=Cup.Done/2==c,cleared=Cup.Done>2*c+1;
                Q(x,261,468,366,here?Sub:Plate);
                Q(x,261,468,5,cleared?Sand:here?Mint:Line);
                T("第 "+(c+1)+" 章    /    "+(cleared?"已完成":here?"进行中":"待开启"),x+27,279,401,44,22,here?Mint:cleared?Sand:Pale,true);
                T(Cup.Chapter(2*c),x+24,318,402,68,38,Chalk,true);
                for(int k=0;k<2;k++){
                    int n=c*2+k,y=401+105*k;
                    Q(x+25,y,411,1,Line);
                    T((n+1).ToString("00")+"    "+Cup.Event(n),x+27,y+5,286,51,24,n==Cup.Done?Mint:Chalk,true);
                    T(n<Cup.Done?"P"+Cup.Place(n,0)+"    +"+Cup.Award(Cup.Place(n,0)):n==Cup.Done?"下一场":"未开始",x+295,y+5,140,51,21,n==Cup.Done?Mint:Sand,true,R);
                    T(Cup.Rule(n)+"    /    "+WeatherNames[Cup.Weather(n)]+"    /    "+R164Race.DifficultyName(Cup.Difficulty(n)),
                        x+27,y+51,410,47,20,Pale);
                }
            }
            string status=Cup.Damaged?"赛季文件损坏，请从车手档案恢复备份":
                Cup.Restored?"已从上次备份恢复赛季":Cup.Complete?"本赛季冠军    "+Cup.Driver(Cup.Champion):
                Cup.Done>0?"个人总分    "+Cup.Points(0)+"    /    第 "+Cup.Rank(0)+" 名":
                Cup.Number>1?"上季冠军    "+Cup.Driver(Cup.PreviousChampion):"按名次累计积分。末位淘汰也有名次，复位后须重跑本站。";
            T(status,78,635,1045,61,23,Cup.Damaged?Sand:Pale,true);
            T("个人总冠军    "+Cup.Titles+" 次",1100,635,407,61,23,Sand,true,R);
            SeasonButton199(Cup.Complete?"赛季颁奖":Cup.Done==0?"开始赛季":"继续赛季",Cup.Complete?AwardsSeason:EnterSeason,76,535,Cup.Complete?"冠军":"第 "+(Cup.Done+1)+" 站");
            SeasonButton199("积分榜",TableSeason,630,431);
            ButtonAt("返回生涯",ActionId.Back,1080,711,435,73);
            if(Cup.PaceOpen)ButtonAt("赛季难度",ActionId.Pace203,1100,162,415,71,Cup.PaceName,true);
            else T("赛季难度    /    "+Cup.PaceName+"   ·   已锁定",1080,168,434,66,22,Pale,true,R);
        }
        void Table199(){
            Head("STANDINGS    /    S"+Cup.Number.ToString("00"),"锦标赛积分榜");
            T("各站按名次获 25、18、15、12、10、8、6、4 分",779,165,738,68,23,Pale,true,R);
            T("车手",172,247,280,40,21,Pale,true);
            for(int n=0;n<Cup.Rounds;n++)T(Cup.Legacy?"第 "+(n+1)+" 站":Cup.Event(n),486+n*120,247,116,40,18,Pale,true,C);
            T("胜场",1228,247,111,40,20,Pale,true,C);
            T("总分",1374,247,111,40,20,Mint,true,C);
            int[] order=Cup.Order();
            for(int i=0;i<Cup.Seats;i++){
                int id=order[i],y=293+i*44;
                Q(76,y,1438,42,id==0?Sub:Plate);
                if(id==0)Q(76,y,4,42,Mint);
                Color face=id==0?Mint:i==0&&Cup.Done>0?Sand:Chalk;
                T(Cup.Done==0?"—":(i+1).ToString("00"),101,y,59,42,19,face,true);
                T(Cup.Driver(id)+(id==0?"   /   你":""),172,y,305,42,22,face,true);
                for(int n=0;n<Cup.Rounds;n++){
                    int p=Cup.Place(n,id);
                    T(p==0?"—":p==Cup.Dnf?"未完赛":"+"+Cup.Award(p),488+n*120,y,112,42,20,p==1?Sand:p==0?Steel:Pale,p==1,C);
                }
                T(Cup.Wins(id).ToString(),1228,y,111,42,21,face,true,C);
                T(Cup.Points(id).ToString(),1374,y,111,42,23,face,true,C);
            }
            T("同分时依次比较各名次次数，再比较最近一站的名次。未完赛得 0 分。",79,648,1421,50,20,Pale);
            ButtonAt("返回",ActionId.Back,76,711,430,73);
            if(Cup.Done>0)T("上站用车    "+R147Showroom.Names[Cup.Car(Cup.Done-1)]+"    /    "+TimeText(Cup.Seconds(Cup.Done-1)),626,711,884,73,24,Mint,true,R);
        }
        void Awards199(){
            if(confirmSeason){
                Head("CHAMPIONSHIP    /    S"+Cup.Number.ToString("00"),"开启新赛季？");
                Q(76,273,1437,345,Plate);
                T("保留车手经验、成就、解锁车辆与累计冠军。",117,313,1336,80,35,Chalk,true);
                T(Cup.Legacy?"将启用混合赛历。旧积分表会被取代，赛史保留。":"当前六站积分表将由新赛季取代。历史页面仍保留每场比赛。",119,403,1284,72,24,Pale);
                T("上届冠军    "+Cup.Driver(Cup.Champion)+"      /      新赛季    S"+(Cup.Number+1).ToString("00"),118,503,1298,64,25,Sand,true);
                SeasonButton199("确认开启",ConfirmSeason,76,531);
                ButtonAt("取消",ActionId.Back,626,711,451,73);
                return;
            }
            int[] order=Cup.Order();
            Head("SEASON    /    S"+Cup.Number.ToString("00")+"    /    06    ·    06",order[0]==0?"荣获赛季总冠军":"赛季颁奖");
            T("个人第 "+Cup.Rank(0)+" 名    /    "+Cup.Points(0)+" 分    /    累计冠军 "+Cup.Titles+" 次",816,165,698,66,25,Mint,true,R);
            for(int p=0;p<3;p++){
                int id=order[p],x=p==0?562:p==1?76:1048,y=p==0?258:p==1?326:359;
                Q(x,y,466,646-y,Plate);Q(x,y,466,5,p==0?Sand:Line);
                T(p==0?"赛季冠军":p==1?"亚军":"季军",x+25,y+18,416,63,31,p==0?Sand:Pale,true,C);
                T(Cup.Driver(id),x+19,y+86,428,69,40,id==0?Mint:Chalk,true,C);
                T(Cup.Points(id)+" 分",x+19,y+160,428,58,31,Sand,true,C);
                T(Cup.Wins(id)+" 次分站冠军",x+19,y+217,428,53,21,Pale,true,C);
            }
            if(hall)SeasonButton199("新赛季",AnotherSeason,76,451);
            else SeasonButton199("返回展厅",StopSeason,76,451);
            SeasonButton199("积分榜",TableSeason,546,444);
            ButtonAt(hall?"返回赛季":"返回结算",ActionId.Back,1010,711,505,73);
            ButtonAt("荣誉室",ActionId.Finale,608,19,370,66,"赛季奖励");
        }
        void SandMedalsPage200(){
            Head("ROUND    /    "+Cup.Title,"本站领奖台");
            for(int p=0;p<3;p++){
                int id=Cup.DriverAt(race,p+1),x=p==0?562:p==1?76:1048,y=p==0?258:p==1?326:359;
                Q(x,y,466,646-y,Plate);Q(x,y,466,5,p==0?Sand:Line);
                T(p==0?"冠军":p==1?"亚军":"季军",x+25,y+18,416,63,31,p==0?Sand:Pale,true,C);
                T(Cup.Driver(id+1),x+19,y+86,428,69,35,id==-1?Mint:Chalk,true,C);
                T(Cup.Cut(id)?"淘汰定名次":TimeText(Cup.TimeAt(race,p+1)),x+25,y+155,416,55,27,Pale,true,C);
                T("+"+Cup.Award(p+1)+" 分",x+25,y+217,416,53,26,Sand,true,C);
            }
            SeasonButton199("返回结算",SandMedals200,76,420);
        }
        void SeasonReport199(){
            if(Cup.Sand&&medals200&&Cup.Counted){SandMedalsPage200();return;}
            int n=Cup.Round;
            Head("SEASON    "+Cup.Number.ToString("00")+"    /    "+Cup.Title,Cup.Invalid?"本场无效":"第 "+Cup.Position(race)+" 名");
            T(Cup.Chapter(n)+"   /   "+R147Showroom.Names[race.Slot],843,171,671,62,24,Mint,true,R);
            Q(76,254,669,380,Plate);
            string clock=Cup.Cut(-1)?"出局时间  ·  按本场名次计分":
                Cup.Kind(n)==3?(R199SandRace.ChaseWon?"追击成功  ·  本场用时":"追击未果  ·  按本场名次计分"):"本场用时";
            T(clock,108,264,578,49,21,Pale,true);
            T(TimeText(race.Elapsed),106,310,595,80,49,Chalk,true);
            Q(109,400,601,1,Line);
            string note=Cup.Counted?"本站  +"+Cup.Award(Cup.Place(n,0))+" 分    /    总分 "+Cup.Points(0)+"    /    P"+Cup.Rank(0):
                Cup.Invalid?"原积分不变":Cup.Failed?"未能保存积分":"名次确认中    "+Cup.Finishers(race)+" / 8";
            T(note,107,413,608,63,26,Sand,true);
            string next=Cup.Invalid?"请保持比赛规则，避免复位，然后重跑本站。":Cup.Failed?"请重试保存。退出将放弃本站积分。":
                !Cup.Counted?(Cup.Sand?"等待其余对手确定名次。":"剩余 "+Cup.Remaining+" 秒。超时未完赛得 0 分。"):
                Cup.Complete?"赛季结束    ·    冠军  "+Cup.Driver(Cup.Champion):
                (n%2==1?"章节完成    /    ":"下一站    /    ")+Cup.Chapter(n+1)+"    ·    "+Cup.Event(n+1);
            T(next,107,488,608,101,25,Mint,true);
            Q(767,254,748,380,Plate);
            for(int i=1;i<=8;i++){
                int y=261+(i-1)*46,id=Cup.DriverAt(race,i);
                if(id< -1||id>=Cup.Seats-1)continue;
                int position=Cup.Counted&&Cup.Place(n,id+1)==Cup.Dnf?Cup.Dnf:i;
                if(id==-1)Q(781,y,719,44,Sub);
                T(i.ToString("00"),797,y,50,44,18,Steel,true);
                T(Cup.Driver(id+1),864,y,252,44,22,id==-1?Mint:Chalk,true);
                string display=Cup.Cut(id)?"淘汰":position==Cup.Dnf?"未完赛":Cup.TimeAt(race,i)<0?"在途":TimeText(Cup.TimeAt(race,i));
                T(display,1131,y,176,44,20,Pale,true,R);
                T(Cup.Counted?"+"+Cup.Award(position):"—",1334,y,135,44,22,Sand,true,R);
            }
            Settlement201(R196Career.Summary,639,61);
            if(Cup.Failed)SeasonButton199("重试保存",SaveRound,76,440);
            else if(Cup.Counted&&Cup.Complete)SeasonButton199("赛季颁奖",AwardsSeason,76,440);
            else SeasonButton199(Cup.Invalid?"重跑本站":Cup.Counted?"下一站":"等待冲线",NextSeason,76,440);
            SeasonButton199("积分榜",TableSeason,535,342);
            if(Cup.Sand)SeasonButton199("领奖台",SandMedals200,895,293);
            else ButtonAt("领奖台",ActionId.Podium,895,711,293,73);
            SeasonButton199("返回展厅",StopSeason,1206,308);
        }
    }
}
