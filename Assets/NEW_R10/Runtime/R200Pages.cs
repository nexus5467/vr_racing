using UnityEngine;
using E=VRRacing.Desktop.R200Event;
using G=VRRacing.Desktop.R199SandRace;
using S=VRRacing.Desktop.R195Session;

namespace VRRacing.Desktop
{
    public sealed partial class R195Menu
    {
        static readonly string[] EventNames={"赤湾环线","末位淘汰","沙海追逐","限时穿越"};
        static readonly string[] EventTips={
            "连续驾驶两圈或三圈，按总用时排名。逆向越线不会多算一圈。",
            "领跑者每通过一道淘汰线，末位车手出局。最后两车争夺冠军。",
            "林澈领先 42 米发车。终点前超过他并守住优势，最快冲线者仍获第一。",
            "五个分段连续计时。准时通过计时门就会增加限时，剩余时间可以带到下一段。"
        };
        void Events200(){
            int index=Mathf.Clamp(focus,0,3);
            Head("CHALLENGES    /    04","特别赛事");
            for(int i=0;i<4;i++)
                ButtonAt(EventNames[i],ActionId.EnterEvent,76,261+92*i,564,82,i==0?"2 / 3 圈":i==1?"生存":i==2?"追击目标":"单人",false,i+1);
            ButtonAt("返回赛道选择",ActionId.Back,76,711,564,69);
            Q(678,254,840,529,Plate);Q(678,254,840,4,Mint);
            T(index==0?"赤湾    /    单圈 1.70 km":"绯红沙海    /    5.20 km",725,280,739,45,22,Mint,true);
            T(EventNames[index],723,321,753,62,37,Chalk,true);
            Shape(index==0?8:7);
            T(EventTips[index],725,601,733,91,24,Chalk);
            T(index==3?"可选轻松、标准、挑战三档时限":"可选 4、6、8 车    /    单场比赛不计赛季积分",725,707,738,48,21,Sand,true);
        }
        void TimeGrid200(){
            ButtonAt("时限难度",ActionId.Level,76,264,548,66,R164Race.DifficultyName(S.Difficulty),true);
            ButtonAt("路况天气",ActionId.Weather,76,338,548,66,WeatherNames[S.Weather],true);
            Q(76,427,548,232,Plate);
            T("限时穿越    /    5.20 km",106,449,485,54,26,Mint,true);
            T(EventTips[3],106,506,483,121,23,Chalk);
            Q(750,252,772,530,Plate);Q(750,252,772,5,Mint);
            T("计时门",788,277,300,61,27,Chalk,true);
            T("最晚通过时间",1121,277,357,61,23,Pale,true,R);
            for(int i=0;i<5;i++){
                float deadline=E.Budget(i,S.Difficulty);
                T((i==4?"终点":"0"+(i+1))+"      "+((E.Station(i)-1240)*.001f).ToString("0.00")+" km",790,350+64*i,372,53,24,Chalk,true);
                T(TimeText(deadline),1192,350+64*i,286,53,25,Mint,true,R);
            }
            T("三秒倒数结束后计时。超时自动结算，可直接重试。",791,688,670,58,21,Sand);
        }
        void TimedResult200(){
            Head("绯红沙海    /    "+R164Race.DifficultyName(S.Difficulty)+"    /    "+WeatherNames[S.Weather],E.Expired?"时间耗尽":"限时通过");
            Metric(76,265,428,"已通过计时门",E.Checks+" / 5");
            Metric(524,265,462,"用时",TimeText(race.Elapsed));
            Metric(1007,265,514,E.Expired?"还差":"剩余时间",E.Expired?Mathf.CeilToInt(E.Next-race.Progress)+" m":TimeText(E.Remaining));
            Q(76,432,1445,218,Plate);
            for(int i=0;i<5;i++){
                int x=112+283*i;
                T(i==4?"终点":"计时门 0"+(i+1),x,456,254,54,20,Pale,true);
                T(E.Split(i)>0?TimeText(E.Split(i)):E.Expired&&i==E.Checks?"超时":"—",x,505,255,61,31,i<E.Checks?Mint:Sand,true);
            }
            T(S.Recovered?"已复位，按练习记录":"以上为每段用时。完整成绩可在赛事历史查看。",113,579,1298,53,21,Pale);
        }
        static string SandHint200(){
            if(E.Circuit){
                string times="";
                for(int i=0;i<E.Checks;i++)times+=(i>0?"    ":"")+"L"+(i+1)+" "+TimeText(E.Split(i));
                return times;
            }
            if(E.Kind==2)return G.PlayerOut?"末位出局    已保留最终名次":"成功进入决胜";
            if(E.Kind==3)return E.Outcome+"    /    目标  "+R198Drivers.Name(G.Target);
            return "完成超越    "+G.Passes+" 次";
        }
    }
}
