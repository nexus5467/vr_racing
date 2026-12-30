using UnityEngine;
using S=VRRacing.Desktop.R195Session;

namespace VRRacing.Desktop
{
    // NEW R14.58. Roster identities are keyed by the simulation's persistent driver id.
    internal static class R198Drivers
    {
        static readonly string[] Names={"林澈","温岚","顾衡","陈越","程墨","许遥","郁青"};
        public static string Name(int id)=>id<0?(id==-1?"你":"待定"):Names[id];
        public static int Style(int k)=>k==0||k==3||k==5?2:k==1||k==4||k==6?1:0;
        public static string Approach(int id)=>id<0?"玩家":Style(id)==1?"进攻    /    晚刹抢线":Style(id)==2?"技术    /    连弯侧滑":"稳健    /    保持间距";
        public static string Car(int id)=>id==-2?"—":R147Showroom.Names[id==-1?S.Car:R162Rivals.SlotFor(id)];
    }
    public sealed partial class R195Menu
    {
        void Opacity198(int x,int y,int w,int h){
            ButtonAt("影子不透明度",ActionId.Opacity,x,y,w,h,R197Ghost.Opacity+"%",true);
        }
        void Grid198(bool podium){
            Head(podium?"FINISH    /    "+race.Finishers+" 辆已冲线":"GRID    /    "+S.Field+" 辆    ·    "+WeatherNames[S.Weather],
                podium?(race.Finishers<3?"等待前三名冲线":"领奖台"):"发车阵容");
            if(podium){
                for(int k=1;k<=3;k++){
                    int id=race.StandingDriver(k);
                    int x=k==1?565:k==2?74:1056;
                    int y=k==1?251:k==2?318:354;
                    float time=race.StandingTime(k);
                    Color ink=k==1?Sand:Chalk;
                    Q(x,y,468,654-y,Plate);Q(x,y,468,5,k==1?Sand:Steel);
                    T("0"+k,x+28,y+28,412,87,71,ink,true,C,true);
                    T(time<0?"在途":R198Drivers.Name(id),x+26,y+128,416,56,38,id==-1?Mint:Chalk,true,C);
                    T(time<0?"—":R198Drivers.Car(id),x+25,y+190,418,44,22,Pale,false,C);
                    T(time<0?"":TimeText(time),x+26,y+231,416,57,28,ink,true,C,true);
                }
                ButtonAt("返回结算",ActionId.Back,76,706,440,74);
                T(R196Career.Summary,554,696,965,88,21,Pale,true);
            }else{
                int player=S.Field==8?3:2;
                for(int i=0;i<S.Field;i++){
                    int id=i==player?-1:i<player?i:i-1,y=250+i*54;
                    bool me=id==-1;
                    Q(74,y,1453,50,me?Sub:Plate);
                    T("P"+(i+1),104,y,100,50,22,me?Mint:Pale,true);
                    T(me?"你":"#"+R162Rivals.NumberFor(id)+"    "+R198Drivers.Name(id),246,y,350,50,24,me?Mint:Chalk,true);
                    T(R198Drivers.Car(id),622,y,460,50,23,Chalk,true);
                    T(R198Drivers.Approach(id),1094,y,400,50,22,me?Mint:Pale);
                }
                ButtonAt("返回赛前设置",ActionId.Back,76,706,440,74);
                T("对手按各自的驾驶风格选择制动点、路线和超车时机。",599,705,921,76,21,Pale);
            }
        }
    }
}
