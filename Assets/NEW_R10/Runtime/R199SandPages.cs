using UnityEngine;
using G=VRRacing.Desktop.R197Ghost;
using E=VRRacing.Desktop.R200Event;
using S=VRRacing.Desktop.R195Session;
using GridSand=VRRacing.Desktop.R199SandRace;

namespace VRRacing.Desktop
{
    // NEW R14.59. The shared menu owns focus, pause, XR pointing and retry.
    public sealed partial class R195Menu
    {
        void SandGrid199(){
            if(E.Timed){TimeGrid200();return;}
            if(!R199Season.Sand){
            ButtonAt("参赛规模",ActionId.SandField,76,264,548,66,GridSand.Racing?GridSand.Cars+" 车竞速":"单人计时",true);
            ButtonAt("路况天气",ActionId.Weather,76,338,548,66,WeatherNames[S.Weather],true);
            }else{
                Q(76,265,548,211,Plate);
                T(E.Title+"    /    "+(E.Circuit?E.Laps+" 圈":"5.20 km"),107,287,481,62,27,Mint,true);
                T(WeatherNames[S.Weather]+"    ·    "+R164Race.DifficultyName(S.Difficulty)+"    ·    八车",107,359,490,67,23,Chalk,true);
            }
            if(GridSand.Racing){
                if(!R199Season.Sand)ButtonAt("对手难度",ActionId.Level,76,412,548,66,R164Race.DifficultyName(S.Difficulty),true);
                Q(752,253,768,460,Plate);Q(752,253,768,4,Mint);
                T("发车阵容    /    "+GridSand.Cars+" 辆",785,273,690,54,25,Mint,true);
                int before=GridSand.Cars==8?3:2;
                for(int i=0;i<GridSand.Cars;i++){
                    int id=i<before?i:i==before?-1:i-1;
                    int y=334+44*i;
                    bool me=id==-1;
                    if(me)Q(768,y,736,41,Sub);
                    T("P"+(i+1),786,y,70,41,20,me?Mint:Pale,true);
                    T(me?"你":"#"+R162Rivals.NumberFor(id)+"    "+R198Drivers.Name(id),870,y,168,41,22,me?Mint:Chalk,true);
                    T(R198Drivers.Car(id),1040,y,244,41,21,Chalk,true);
                    T(me?"玩家":R198Drivers.Style(id)==1?"进攻型":R198Drivers.Style(id)==2?"技术型":"稳健型",1310,y,164,41,21,me?Mint:Pale);
                }
                if(E.Circuit&&!R199Season.Sand)ButtonAt("比赛圈数",ActionId.LapCount,76,486,548,66,E.Laps+" 圈",true);
                else T(E.Title+"    /    "+(R199Season.Sand?"锦标赛":"5.20 km"),82,483,535,67,26,Mint,true);
                if(!R199Season.Sand)ButtonAt("碰撞对抗",ActionId.Contact,76,559,548,61,R164Race.ContactName(S.Contact),true);
                T(xr?"VR 防撞开启    /    对手避让，不推动车身":S.Contact==0?"休闲保护    /    对手主动留出车距":"近身争线    /    车身接触后柔和分离",84,624,558,60,21,Pale,true);
            }else{
                ButtonAt("影子赛车",ActionId.Ghost,76,412,548,66,G.Enabled?"显示":"隐藏",true);
                Opacity198(76,486,548,66);
                float best=G.PreviewSand(S.Car,S.Weather);
                T(best>0?"沙海最快影子    "+TimeText(best):"暂无同车型、同天气的沙海影子",80,572,540,65,22,Mint,true);
                Q(752,557,768,226,Plate);
                T("绯红沙海    /    5.20 km",790,571,695,56,28,Mint,true);
                T("踏下油门同步起跑。复位或中途续赛不会改写最快轨迹。",790,638,670,61,22,Chalk);
                T("切换参赛规模可进入四、六、八车竞速。",790,709,680,51,21,Pale,true);
            }
        }
        void SandResult199(){
            if(E.Timed)TimedResult200();
            else{
            string subject=GridSand.Racing?GridSand.Cars+" 车竞速":"单人计时";
            Head(E.Title+"    /    "+subject+"    /    "+WeatherNames[S.Weather],
                GridSand.Racing?"第 "+GridSand.Rank+" 名":TimeText(race.Elapsed));
            if(GridSand.Racing){
                Q(76,255,598,395,Plate);
                T(R147Showroom.Names[S.Car],115,292,536,63,34,Chalk,true);
                T(TimeText(race.Elapsed),113,370,535,88,48,Mint,true);
                T(SandHint200(),108,465,552,82,E.Circuit?19:23,Pale,true);
                T(S.Recovered?"已复位    /    本次为练习":GridSand.Finishers==GridSand.Cars?"排名已确认":"其余车辆正在冲线",115,550,535,54,22,Pale,true);
                Q(708,255,816,395,Plate);
                T("比赛名次    "+GridSand.Finishers+" / "+GridSand.Cars,742,263,735,49,22,Mint,true);
                for(int i=0;i<GridSand.Cars;i++){
                    int id=GridSand.DriverAt(i+1),y=318+40*i;
                    float time=GridSand.FinishTime(id);
                    bool me=id==-1;
                    if(me)Q(726,y,781,39,Sub);
                    T(time>=0||GridSand.Eliminated(id)?"P"+(i+1):"—",741,y,72,39,20,me?Mint:Steel,true);
                    T(R198Drivers.Name(id),833,y,160,39,22,me?Mint:Chalk,true);
                    T(R198Drivers.Car(id),984,y,304,39,21,Pale,true);
                    T(GridSand.Eliminated(id)?"出局":time>=0?TimeText(time):"在途",1286,y,199,39,22,me?Mint:Chalk,true,R);
                }
            }else{
                Q(76,255,1444,379,Plate);Q(76,255,6,379,Mint);
                T(R147Showroom.Names[S.Car]+"    /    5.20 km",123,284,1310,75,31,Chalk,true);
                T(G.Saved?"已保存沙海最快影子":G.Status,123,383,1320,69,32,Mint,true);
                T(G.HasDelta?"较赛前影子    "+R197Times.Difference(G.Delta):"沙海成绩单独记录，可在赛事历史查看。",123,503,1250,57,24,Pale);
            }
            }
            Settlement201("",651,48);
            ButtonAt("返回展厅",ActionId.Leave,76,704,542,77);
            ButtonAt("再赛一场",ActionId.Retry,744,704,542,77);
        }
    }
}
