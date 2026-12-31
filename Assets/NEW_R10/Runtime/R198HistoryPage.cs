using System.Collections.Generic;
using UnityEngine;
using S=VRRacing.Desktop.R195Session;
using H=VRRacing.Desktop.R198History;

namespace VRRacing.Desktop
{
    // NEW R14.58. All controls use the existing keyboard, wheel and XR focus path.
    public sealed partial class R195Menu
    {
        const int HistoryPageSize=5;
        const int HistoryRow=100;
        enum HistoryButton { Again=1, Favourite, Archive, Manage, Season, Approve }
        enum HistorySelector { Filter, Vehicle, Turn, Mode, Model, Conditions, Field, Level, Contact }
        static readonly string[] HistoryFilters={"全部","完赛","未完成","收藏","练习","漫游","竞速","计时","漂移","已归档"};
        readonly List<H.Entry> selectedList=new List<H.Entry>();
        int historyFilter,historyCar=-1,historyStart,historyFocus;
        int recordMode,recordCar,recordWeather,recordField,recordLevel,recordContact;
        bool restoreRecord;
        H.Entry selection;
        bool ArchivedRecord=>R164Race.Season(recordMode,recordCar,recordWeather,recordField,recordLevel,recordContact);
        float RecordValue(int i)=>R164Race.Lookup(recordMode,recordCar,recordWeather,recordField,recordLevel,recordContact,i);
        static string RecordText(float v,int mode)=>v<=0?"暂无纪录":mode==2?Mathf.RoundToInt(v)+" 分":TimeText(v);
        static string HistorySummary(H.Entry row){
            string result=row.mode==2?row.points+" 分":TimeText(row.seconds);
            if(row.mode==0&&row.position>0&&row.outcome==H.Outcome.Finish)result="P"+row.position+"   "+result;
            return row.Status+"    /    "+result;
        }
        bool Accept(H.Entry row){
            if(historyCar>=0&&row.car!=historyCar)return false;
            if(historyFilter==9)return row.archived;
            if(row.archived)return false;
            switch(historyFilter){
                case 1:return row.outcome==H.Outcome.Finish;
                case 2:return row.outcome==H.Outcome.Suspended||row.outcome==H.Outcome.Leave||row.outcome==H.Outcome.Retry||row.outcome==H.Outcome.Interrupted;
                case 3:return row.favourite;
                case 4:return row.course>=0||row.outcome==H.Outcome.Practice;
                case 5:return row.course==-1&&row.mode==3;
                case 6:case 7:case 8:return row.mode==historyFilter-6;
                default:return true;
            }
        }
        void ListHistory(){
            selectedList.Clear();
            int n=H.Count;
            for(int i=0;i<n;i++){
                var row=H.At(i);
                if(Accept(row))selectedList.Add(row);
            }
            historyStart=Mathf.Clamp(historyStart,0,Mathf.Max(0,(selectedList.Count-1)/HistoryPageSize*HistoryPageSize));
        }
        void OpenHistory(){
            H.Load();selection=null;historyStart=historyFilter=0;historyCar=-1;
            ListHistory();Switch(Page.History);
        }
        void HistoryCancel(){
            if(page==Page.History){Switch(Page.Career,3);return;}
            if(page==Page.RecordChange){Switch(Page.Records,recordMode==0?6:3);return;}
            ListHistory();Switch(Page.History,historyFocus);
        }
        void HistoryPanel(){
            if(page==Page.History)HistoryList();
            else if(page==Page.Detail)HistoryDetail();
            else if(page==Page.Records)HistoryRecords();
            else HistoryDialog();
        }
        void HistoryStep(string text,HistorySelector id,float x,float y,float w,float h,string value){
            ButtonAt(text,ActionId.HistoryStep,x,y,w,h,value,true,(int)id);
        }
        void HistoryChoice(string text,HistoryButton id,float x,float y,float w,float h){
            ButtonAt(text,ActionId.HistoryChoice,x,y,w,h,null,false,(int)id);
        }
        void HistoryList(){
            Head("CAREER    /    LOG","赛事历史");
            int n=selectedList.Count,pages=Mathf.Max(1,(n+HistoryPageSize-1)/HistoryPageSize);
            string info=H.Failed?"存档读写异常":H.Damaged>0?"已跳过损坏记录 "+H.Damaged+" 条":"本版起记录    /    "+n+" 场";
            T(info,821,169,688,73,22,H.Failed||H.Damaged>0?Sand:Pale,true,R);
            HistoryStep("筛选",HistorySelector.Filter,76,255,420,58,HistoryFilters[historyFilter]);
            HistoryStep("车款",HistorySelector.Vehicle,514,255,623,58,historyCar<0?"所有车辆":R147Showroom.Names[historyCar]);
            HistoryStep("页码",HistorySelector.Turn,1155,255,357,58,(historyStart/HistoryPageSize+1)+" / "+pages);
            if(n==0){
                Q(76,338,1436,321,Plate);
                T(H.Count>0?"没有匹配的比赛":"从第一场发车开始记录",129,394,1310,87,36,Chalk,true);
                T(H.Count>0?"更换类别或车型即可查看其他记录。":"完成、中途退出和重开的场次都能在这里查看并重新挑战。",130,505,1276,58,23,Pale);
            }
            for(int i=0;i<HistoryPageSize&&historyStart+i<n;i++){
                var item=selectedList[historyStart+i];
                string name=item.When+"     "+R147Showroom.Names[item.car]+(item.favourite?"     ★":"");
                ButtonAt(name,ActionId.HistoryChoice,76,333+i*69,1436,62,item.Title+"     ·     "+HistorySummary(item),false,HistoryRow+i);
            }
            HistoryChoice("个人纪录管理",HistoryButton.Manage,76,712,459,72);
            T("选择一场比赛查看详情或再次挑战",547,717,616,60,21,Pale,false,C);
            ButtonAt("返回生涯",ActionId.Back,1166,712,346,72);
        }
        void HistoryDetail(){
            H.Entry e=selection;
            Head(e.When+"    /    "+e.Status+(e.career?"     ·    生涯挑战":""),e.Title);
            T(R147Showroom.Names[e.car],789,163,723,77,36,Mint,true,R);
            Q(75,259,667,397,Plate);Q(760,259,753,397,Sub);
            T(WeatherNames[e.weather]+"    /    "+(e.mode==0?e.field+" 车    "+R164Race.DifficultyName(e.level)+"    "+R164Race.ContactName(e.contact)+"对抗":"单人驾驶"),
                108,286,605,50,24,Pale);
            T(TimeText(e.seconds),107,340,610,80,47,Chalk,true);
            string part=e.course==-2?R200Event.Name(e.kind):R164Race.StageName(e.stage);
            string where=e.course==-2?"":e.course>=0?"    /    单段练习":"    /    "+(e.station*.001f).ToString("0.00")+" km";
            T(part+where+(e.position>0?"    /    第 "+e.position+" 名":""),108,427,611,46,23,Mint,true);
            T("超车 "+e.passes+"    漂移 "+e.points+" 分    连段 ×"+e.chain,108,484,604,48,22,Chalk);
            bool valid=e.outcome==H.Outcome.Finish;
            T(e.kind>0&&valid?e.Label200:e.course==-2&&valid?"沙海独立成绩    "+TimeText(e.seconds):e.outcome==H.Outcome.Suspended?"在主菜单选择「继续比赛」读取当前续赛档":valid?(e.best?"刷新纪录":"赛前最佳")+"    "+(e.best?RecordText(e.mode==2?e.points:e.seconds,e.mode):RecordText(e.previous,e.mode)):
                e.outcome==H.Outcome.Interrupted?"异常中断，显示最后一次检查点":
                e.recovered?"已复位或转为练习，未更新正式纪录":"本次不计正式成绩",108,555,602,67,21,Sand);
            bool detailed=e.kind==1||e.kind==4;
            T(detailed?(e.kind==1?"每圈用时":"分段用时"):e.course==-1?"通过赛段    /    用时":"单段用时",795,278,661,42,22,Mint,true);
            for(int i=0;i<7;i++){
                if(detailed){
                    if(i>=(e.kind==1?e.laps:5))break;
                }else if(e.course!=-1&&i>0)break;
                int index=e.course>=0?e.course:i;
                string name=detailed?(e.kind==1?"第 "+(i+1)+" 圈":"分段 0"+(i+1)):e.course!=-1?part:"0"+(i+1)+"     "+R164Race.StageName(index);
                float seconds=detailed?(e.marks!=null&&i<e.marks.Length?e.marks[i]-(i==0?0:e.marks[i-1]):-1):e.course!=-1?(e.outcome==H.Outcome.Practice||e.outcome==H.Outcome.Finish?e.seconds:-1):e.parts[index];
                int y=330+i*43;
                T(name,795,y,351,41,22,Pale);
                T(TimeText(seconds),1148,y,321,41,23,seconds>0?Chalk:Steel,true,R);
            }
            T(e.career?"按原赛事条件进入普通比赛，赛前可再确认。":"重新挑战会恢复原车和比赛设置，从起点出发。",77,658,1413,46,20,Pale);
            HistoryChoice("重新挑战",HistoryButton.Again,76,716,372,69);
            HistoryChoice(e.favourite?"取消收藏":"收藏",HistoryButton.Favourite,464,716,338,69);
            HistoryChoice(e.archived?"移出归档":"归档",HistoryButton.Archive,818,716,338,69);
            ButtonAt("返回列表",ActionId.Back,1172,716,341,69);
        }
        void HistoryRecords(){
            Head("CAREER    /    PERSONAL BEST","个人纪录管理");
            HistoryStep("模式",HistorySelector.Mode,76,260,610,61,R195Event.ModeName(recordMode));
            HistoryStep("车辆",HistorySelector.Model,76,329,610,61,R147Showroom.Names[recordCar]);
            HistoryStep("天气",HistorySelector.Conditions,76,398,610,61,WeatherNames[recordWeather]);
            if(recordMode==0){
                HistoryStep("参赛车辆",HistorySelector.Field,76,467,610,61,recordField+" 辆");
                HistoryStep("难度",HistorySelector.Level,76,536,610,61,R164Race.DifficultyName(recordLevel));
                HistoryStep("对抗",HistorySelector.Contact,76,605,610,61,R164Race.ContactName(recordContact));
            }else{
                Q(76,469,610,197,Plate);
                T(recordMode==1?"计时纪录按车型和天气分组。重置不会改变影子轨迹或上场用时。":"漂移挑战单独记录最高得分。重置不会影响其他模式。",110,490,538,149,23,Pale);
            }
            bool archived=ArchivedRecord;
            Q(710,260,804,406,Plate);
            T(archived?"当前纪录     /     旧纪录已封存":"个人最佳",745,283,438,54,22,Mint,true);
            T(RecordText(RecordValue(7),recordMode),1181,277,297,66,30,Chalk,true,R);
            if(recordMode!=2){
                for(int i=0;i<7;i++){
                    float v=RecordValue(i);int y=349+i*38;
                    T("0"+(i+1)+"     "+R164Race.StageName(i),748,y,326,36,21,Pale);
                    T(TimeText(v),1097,y,380,36,21,v>0?Chalk:Steel,true,R);
                }
            }
            if(archived){
                float old=R164Race.OriginalBest(recordMode,recordCar,recordWeather,recordField,recordLevel,recordContact);
                T("封存成绩    "+RecordText(old,recordMode),747,615,709,43,20,Sand,true);
            }else T("仅影响选中组合，可在本页恢复。",747,615,728,43,20,Pale);
            HistoryChoice(archived?"恢复并合并纪录":"封存并重新计分",HistoryButton.Season,76,713,610,72);
            ButtonAt("返回历史",ActionId.Back,1080,713,434,72);
        }
        void HistoryDialog(){
            Q(254,167,1094,536,Dark);Q(254,167,1094,5,Sand);
            T(restoreRecord?"恢复封存的纪录？":"封存并重新计分？",304,211,974,82,42,Chalk,true);
            string settings=recordMode==0?"    /    "+recordField+" 车 "+R164Race.DifficultyName(recordLevel)+" "+R164Race.ContactName(recordContact):"";
            T(R147Showroom.Names[recordCar]+"    /    "+WeatherNames[recordWeather]+"    /    "+R195Event.ModeName(recordMode)+settings,
                309,311,978,65,23,Mint,true);
            T(restoreRecord?"合并后保留每段和全程的更短时间，漂移保留最高分。":"封存后仅将该组合的个人最佳重新计分。比赛历史、上场用时、影子和成就均保留，可随时恢复。",308,390,976,116,24,Pale);
            HistoryChoice(restoreRecord?"恢复并合并":"确认封存",HistoryButton.Approve,310,558,460,78);
            ButtonAt("取消",ActionId.Back,808,558,456,78);
        }

        void HistoryUse(ActionId action,int key,int delta){
            if(action==ActionId.HistoryStep){
                switch((HistorySelector)key){
                    case HistorySelector.Filter:historyFilter=(historyFilter+delta+HistoryFilters.Length)%HistoryFilters.Length;historyStart=0;ListHistory();break;
                    case HistorySelector.Vehicle:historyCar=(historyCar+1+delta+13)%13-1;historyStart=0;ListHistory();break;
                    case HistorySelector.Turn:
                        int pages=Mathf.Max(1,(selectedList.Count+HistoryPageSize-1)/HistoryPageSize);
                        historyStart=(historyStart/HistoryPageSize+delta+pages)%pages*HistoryPageSize;break;
                    case HistorySelector.Mode:recordMode=(recordMode+delta+3)%3;break;
                    case HistorySelector.Model:recordCar=(recordCar+delta+12)%12;break;
                    case HistorySelector.Conditions:recordWeather=(recordWeather+delta+5)%5;break;
                    case HistorySelector.Field:recordField=4+2*((recordField/2+delta+1)%3);break;
                    case HistorySelector.Level:recordLevel=(recordLevel+delta+3)%3;break;
                    case HistorySelector.Contact:recordContact=(recordContact+delta+3)%3;break;
                }
                Paint();return;
            }
            if(key>=HistoryRow){
                int i=historyStart+key-HistoryRow;
                if(i<selectedList.Count){selection=selectedList[i];historyFocus=focus;Switch(Page.Detail);}
                return;
            }
            switch((HistoryButton)key){
                case HistoryButton.Again:
                    S.EndPractice();R198Campaign.Active=false;R198Desert.Active=false;
                    S.Car=selection.car;S.Weather=selection.weather;S.Field=selection.field==1?8:selection.field;
                    S.Difficulty=selection.level;S.Contact=selection.contact;
                    if(selection.course==-2)R198Desert.Select(selection.mode==0?selection.field:1,selection.kind,selection.laps);
                    else if(selection.course>=0)S.BeginPractice(selection.course);
                    else S.Mode=selection.mode;
                    S.Recovered=false;S.Configured=true;Switch(Page.Grid);break;
                case HistoryButton.Favourite:
                    Message(H.Mark(selection,false)?(selection.favourite?"已收藏":"已取消收藏"):"保存失败，请检查存档目录");break;
                case HistoryButton.Archive:
                    if(!H.Mark(selection,true)){Message("保存失败，请检查存档目录");return;}
                    HistoryCancel();Message(selection.archived?"已移至「已归档」":"已移出归档");break;
                case HistoryButton.Manage:
                    historyFocus=focus;recordMode=S.Mode==3?0:S.Mode;recordCar=S.Car;
                    recordWeather=S.Weather;recordField=S.Field;recordLevel=S.Difficulty;recordContact=S.Contact;
                    Switch(Page.Records);break;
                case HistoryButton.Season:
                    restoreRecord=ArchivedRecord;
                    if(!restoreRecord&&RecordValue(7)<=0){Message("这一组合尚无成绩");return;}
                    Switch(Page.RecordChange,1);break;
                case HistoryButton.Approve:
                    bool ok=R164Race.ToggleSeason(recordMode,recordCar,recordWeather,recordField,recordLevel,recordContact,restoreRecord);
                    HistoryCancel();Message(ok?(restoreRecord?"已合并每项最佳成绩":"已封存，可以重新计分"):"未能保存，原纪录仍保留");break;
            }
        }
    }
}
