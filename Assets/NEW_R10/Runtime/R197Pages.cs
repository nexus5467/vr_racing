using UnityEngine;
using W=VRRacing.Desktop.R197Wheel;
using Warp=VRRacing.Desktop.R197Warp;
using G=VRRacing.Desktop.R197Ghost;
using S=VRRacing.Desktop.R195Session;
using P=VRRacing.Desktop.R196Practice;

namespace VRRacing.Desktop
{
    public sealed partial class R195Menu
    {
        int wheelGroup;
        bool quickWarp;
        Page workshopReturn;
        void Transfer(int index){
            if(!Warp.CanWarp){
                if(page!=Page.Off)Message("车辆停稳、离开传送门或飞跃区后再试");
                return;
            }
            bool panel=page==Page.Warp;
            if(panel)Close();
            if(Warp.Go(index))Switch(Page.Transfer);
            else if(panel){PauseClock();Switch(Page.Warp,index);Message(Warp.Hint);}
            else R164Race.Toast(Warp.Hint);
        }
        void WarpPanel(){
            if(page==Page.Transfer){
                Q(0,96,1600,720,Dark);
                T("自由驾驶     /     快速传送",200,309,1200,66,25,Mint,true,C);
                T("前往"+R164Race.StageName(Mathf.Clamp(Warp.Stage,0,6)),200,377,1200,103,53,Chalk,true,C);
                T("正在确认路面与车轮接地",200,503,1200,66,23,Pale,false,C);
                return;
            }
            Head("FREE DRIVE    /    "+R147Showroom.Names[S.Car],"快速传送");
            for(int i=0;i<7;i++){
                string tag=R164Course.PlayerStage==i?"当前赛段":(P.StartFor(i)*.001f).ToString("0.00")+" km";
                ButtonAt(R164Race.StageName(i),ActionId.JumpHere,76,264+i*74,556,67,tag,false,i);
            }
            int to=Mathf.Clamp(focus,0,6);
            Q(679,264,836,511,Plate);Q(679,264,836,4,Mint);
            T("0"+(to+1)+"    /    "+R164Race.StageName(to),723,286,738,69,35,Chalk,true);
            Shape(to);
            T(Tips[to],724,601,740,83,24,Pale);
            T("抵达后从静止起步。自由驾驶不刷新比赛纪录。",724,685,739,56,21,Sand,true);
        }
        void SaveBindings(){
            bool ok=W.Apply();
            if(!ok)Message("方向盘映射未能保存");
            else Paint();
        }
        void WheelBindings(){
            Head("CONTROLS    /    "+(W.Connected?"G923":"G923    ·    未连接"),"方向盘按键");
            ButtonAt("类别",ActionId.Tab,76,247,712,52,"方向盘",true);
            ButtonAt("分组",ActionId.Group,76,306,712,50,wheelGroup==0?"菜单与展厅":"驾驶与音响",true);
            for(int n=0;n<8;n++){
                int key=wheelGroup*8+n;
                ButtonAt(W.Label(key),ActionId.Bind,76,364+n*41,712,38,W.Value(key),false,key);
            }
            Q(840,247,675,441,Plate);
            for(int i=0;i<5;i++)Q(876+123*i,277,114,4,i==4?Mint:Line);
            bool row=focus>=2&&focus<10;
            int id=wheelGroup*8+Mathf.Clamp(focus-2,0,7);
            T(W.Capturing?"按下方向盘按钮":row?W.Label(id):"Logitech G923",879,309,591,69,34,Chalk,true);
            T(row?W.Hint(id):"十字键上下选项目，左右切换分组。\n确认后按下新按钮。",879,384,588,104,24,Pale);
            Q(879,505,590,1,Line);
            T(W.Status,879,512,589,79,22,Sand,true);
            T(W.Capturing?"等待按键，超时自动取消":"按键重复时会交换位置。两个分组一起保存。",879,599,588,66,20,Mint);
            ButtonAt("应用并保存",ActionId.Apply,76,711,464,74);
            ButtonAt("恢复方向盘默认",ActionId.Default,565,711,464,74);
            ButtonAt("返回",ActionId.Back,1054,711,464,74);
        }

        void Comparison(){
            bool review=race&&race.Finished;
            Head(R147Showroom.Names[S.Car]+"     /     "+WeatherNames[S.Weather]+"     /     "+R195Event.ModeName(S.Mode),
                review?"分段对比":"个人分段纪录");
            float ideal=0;
            int hits=0,faster=0;
            string[] heads=review?new[]{"赛段","本场用时","上场用时","赛前最佳","较赛前最佳"}:
                new[]{"赛段","起点","段尾","最快用时","累计最快分段"};
            Q(76,265,1440,54,Sub);
            for(int j=0;j<5;j++)T(heads[j],103+j*282,265,246,54,21,Mint,true,j==0?TextAnchor.MiddleLeft:R);
            for(int i=0;i<8;i++){
                bool whole=i==7;
                float prev=review?R197Times.Old(i):R164Race.Lookup(S.Mode,S.Car,S.Weather,S.Field,S.Difficulty,S.Contact,i);
                float here=review?(whole?race.Elapsed:race.Split(i)):-1;
                if(!whole&&prev>0){hits++;ideal+=prev;}
                int y=322+i*43;
                Q(76,y,1440,42,whole?Sub:Plate);
                T(whole?"全程":"0"+(i+1)+"    "+R164Race.StageName(i),103,y,246,42,22,whole?Mint:Chalk,true);
                float start=whole?0:R164Course.Start(i),end=i>=6?R164Course.Finish:R164Course.End(i);
                T(review?TimeText(here):(start*.001f).ToString("0.00")+" km",385,y,246,42,22,Chalk,true,R);
                T(review?TimeText(R197Times.Last(i)):(end*.001f).ToString("0.00")+" km",667,y,246,42,21,Pale,false,R);
                T(TimeText(prev),949,y,246,42,21,Pale,false,R);
                bool improved=review&&prev>0&&Mathf.RoundToInt((here-prev)*1000)<0;
                if(improved&&!whole)faster++;
                string value=review?(prev>0?R197Times.Difference(here-prev):"首次记录"):(!whole&&hits==i+1?TimeText(ideal):"—");
                T(value,1231,y,246,42,21,review&&prev>0?improved?Mint:Mathf.RoundToInt((here-prev)*1000)>0?Sand:Pale:Mint,true,R);
            }
            string caption=hits==7?(review?"赛前理论最快    ":"理论最快    ")+TimeText(ideal)+"    ·    各段最佳相加":"已有纪录    "+hits+" / 7 段";
            T(review&&R197Times.WriteFailed?"上场用时写入失败，请检查存储空间":caption+(review?"     /     提升 "+faster+" 段":""),77,689,959,90,22,Pale,true);
            ButtonAt(review?"返回结算":"返回赛前设置",ActionId.Back,1088,703,425,76);
        }
    }
}
