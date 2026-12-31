using UnityEngine;
using G=VRRacing.Desktop.R197Ghost;
using P=VRRacing.Desktop.R196Practice;
using K=VRRacing.Desktop.R196Settings;
using J=VRRacing.Desktop.R196Career;
using S=VRRacing.Desktop.R195Session;

namespace VRRacing.Desktop
{
    // NEW R14.56. Use the same input focus, XR canvas and pools as the showroom.
    public sealed partial class R195Menu
    {
        int tab,remaining,statsSlot;
        UnityEngine.UI.Image dot;
        bool oldTrigger,usedRay;
        // Adapted from main bcffc112, VrGameMainMenu. The trigger owns the pointer.
        // A still confirms stick focus, even with a tracked controller at rest.
        bool Aim(UnityEngine.XR.InputDevice hand,out Vector2 point,out int index){
            point=default;index=-1;
            if(!mounted||!hand.isValid||
                !hand.TryGetFeatureValue(UnityEngine.XR.CommonUsages.isTracked,out bool tracked)||!tracked||
                !hand.TryGetFeatureValue(UnityEngine.XR.CommonUsages.devicePosition,out var hp)||
                !hand.TryGetFeatureValue(UnityEngine.XR.CommonUsages.deviceRotation,out var hq)||
                !R149Visitor.ReadHead(out Vector3 eye,out Quaternion direction))return false;
            Quaternion space=mounted.transform.rotation*Quaternion.Inverse(direction);
            Ray ray=new Ray(mounted.transform.position+space*(hp-eye),space*(hq*Vector3.forward));
            index=Pointed(ray,out point);
            if(index<0&&!(page==Page.Film&&OnBar202(point))){
                if(dot)dot.gameObject.SetActive(false);
                return true;
            }
            if(!dot){
                dot=RectRoot("Hand cursor",body).gameObject.AddComponent<UnityEngine.UI.Image>();
                dot.raycastTarget=false;dot.material=ink;dot.color=Sand;
            }
            Place(dot.rectTransform,point.x-6,point.y-6,12,12);
            return true;
        }
        internal int Pointed(Ray ray,out Vector2 point){
            point=default;
            var plane=new Plane(body.forward,body.position);
            if(!plane.Raycast(ray,out float t)||t<.10f||t>6)return -1;
            Vector3 p=body.InverseTransformPoint(ray.GetPoint(t));
            point=new Vector2(p.x+800,450-p.y);
            for(int i=0;i<count;i++)if(buttons[i].rect.Contains(point))return i;
            return -1;
        }
        bool PreviewSelection=>page==Page.Garage||page==Page.Events||page==Page.Warp||page==Page.Tracks||page==Page.Tasks||page==Page.Options;
        static readonly string[] Tips={
            "沿店铺前的路标转向，出城前对准传送门。",
            "弯前完成制动，过弯心再逐步加油。",
            "两侧石柱会挡住远景，提前看下一个弯的方向。",
            "窄弯先收油，方向回正后再加速。",
            "桥面视野开阔，入海前提前留出制动距离。",
            "沿发光路标选左或右支路，两条路线都会汇合。",
            "提前选定浮岛路线，飞跃前回正方向，落地再转向。"
        };
        internal static string RouteTitle=>R198Desert.Active?"独立赛道    /    "+R200Event.Title:P.Active?"分段练习    /    "+R164Race.StageName(P.Stage):"七段全程    /    "+R195Event.ModeName(S.Mode);
        internal static string Tip=>R200Event.Kind>0?EventTips[R200Event.Kind-1]:R198Desert.Active?DesertTip:Tips[P.Active?P.Stage:0];
        static string LengthText(int n)=>((P.EndFor(n)-P.StartFor(n))*.001f).ToString("0.00")+" km";
        void Options(){
            if(tab==4){WheelBindings();return;}
            Head("SYSTEM    /    "+(xr?"VR":"PC"),"设置中心");
            ButtonAt("类别",ActionId.Tab,76,257,712,61,K.Title(tab),true);
            int rows=K.Count(tab);
            for(int i=0;i<rows;i++)
                ButtonAt(K.Label(tab,i),ActionId.Edit,76,329+60*i,712,55,K.Value(tab,i),true,i);
            bool audio=tab==1&&radio;
            if(audio){
                ButtonAt("车载音响",ActionId.Power,76,569,712,55,radio.MusicOn?"开":"关",true);
                ButtonAt("切换曲目",ActionId.Station,76,629,712,55,radio.TrackTitle,true);
            }
            Q(840,257,675,421,Plate);
            for(int i=0;i<5;i++)Q(876+123*i,287,114,4,tab==i?Mint:Line);
            int row=Mathf.Clamp(focus-1,0,rows-1);
            bool edit=focus>0&&focus<=rows;
            T(K.Capturing?"请按下新按键":edit?K.Label(tab,row):K.Title(tab),878,317,594,68,37,Chalk,true);
            T(K.Capturing?"按 Esc 取消。选择已用按键可交换两项操作。":
                edit?K.Hint(tab,row):audio&&(focus==5||focus==6)?"选曲自动打开音响。恢复驾驶后开始播放。":"选中「类别」后向左或向右切换。修改设置后，选择下方的「应用并保存」。",878,398,580,116,24,Pale);
            Q(879,536,593,1,Line);
            T(K.Status.Length>0?K.Status:edit&&K.Locked(tab,row)?"当前设备下只读":"返回会放弃未应用的修改",879,554,593,93,23,Sand,true);
            ButtonAt("应用并保存",ActionId.Apply,76,711,464,74);
            ButtonAt("恢复本页默认",ActionId.Default,565,711,464,74);
            ButtonAt("返回",ActionId.Back,1054,711,464,74);
        }
        void DisplayDecision(bool accept){K.ConfirmDisplay(accept);Switch(Page.Options);if(accept)SaveBindings();}
        void DisplayCheck(){
            Q(287,211,1026,465,Dark);Q(287,211,1026,5,Mint);
            T("保留当前显示设置？",357,277,874,108,48,Chalk,true);
            T(Mathf.CeilToInt(K.PendingSeconds)+" 秒后自动恢复原显示设置",359,391,882,81,25,Sand);
            ButtonAt("保留",ActionId.Keep,361,512,402,83);
            ButtonAt("还原",ActionId.Undo,846,512,386,83);
        }
        void Stats(){
            var a=J.Car(statsSlot);
            Head("CAREER    /    03","车辆使用统计");
            ButtonAt("车辆     "+(statsSlot+1).ToString("00")+" / 12",ActionId.Vehicle,76,257,934,70,R147Showroom.Names[statsSlot],true);
            Metric(76,352,464,"出发次数",a.Starts.ToString());
            Metric(563,352,464,"累计行驶",a.Kilometres.ToString("0.00")+" km");
            Metric(1050,352,464,"驾驶时长",Mathf.FloorToInt(a.Hours*60)+" 分 "+((int)a.Seconds%60)+" 秒");
            Metric(76,506,464,"完赛    /    夺冠",a.Finishes+"   /   "+a.Wins);
            Metric(563,506,464,"最高车速",a.TopKmh.ToString("0.0")+" km/h");
            Metric(1050,506,464,"最高漂移分",a.BestDrift.ToString());
            T("自本版开始统计。练习计入出发、里程、时长和车速，完赛成绩只计正式全程。",76,650,1454,49,21,Pale);
            ButtonAt("返回生涯",ActionId.Back,76,715,484,70);
        }
        // Read only the preview polyline. Never reset the live course or move its navigator in the hall.
        byte[] route;
        void Shape(int n){
            if(route==null){
                var raw=Resources.Load<TextAsset>("R164Line");
                if(!raw)return;
                route=raw.bytes;
                Resources.UnloadAsset(raw);
            }
            if(route.Length<4+11298*20||System.BitConverter.ToInt32(route,0)!=0x34363152)return;
            const int steps=80;
            Vector2 min=Vector2.one*float.MaxValue,max=Vector2.one*float.MinValue;
            for(int i=0;i<=steps;i++){
                if(n>=7){var pt=n==8?R200Circuit.Preview(i/(float)steps):R198Desert.Preview(i/(float)steps);outline[i]=pt;min=Vector2.Min(min,pt);max=Vector2.Max(max,pt);continue;}
                int offset=4+20*Mathf.RoundToInt(Mathf.Lerp(P.StartFor(n),P.EndFor(n),i/(float)steps)*.5f);
                var p=new Vector2(System.BitConverter.ToSingle(route,offset),-System.BitConverter.ToSingle(route,offset+8));
                outline[i]=p;min=Vector2.Min(min,p);max=Vector2.Max(max,p);
            }
            float scale=Mathf.Min(633/Mathf.Max(1,max.x-min.x),173/Mathf.Max(1,max.y-min.y));
            Vector2 center=(max+min)*.5f;
            for(int i=0;i<=steps;i++){
                Vector2 p=new Vector2(1104,488)+(outline[i]-center)*scale;
                outline[i]=p;
                if(i==0)continue;
                Vector2 a=outline[i-1],v=p-a;
                if(v.sqrMagnitude<.001f)continue;
                Vector2 norm=new Vector2(v.y,-v.x).normalized*2;
                var t=Q(a.x+norm.x,a.y+norm.y,v.magnitude+1,4,Mint).rectTransform;
                t.localRotation=Quaternion.Euler(0,0,-Mathf.Atan2(v.y,v.x)*Mathf.Rad2Deg);
            }
            Q(outline[0].x-6,outline[0].y-6,12,12,Chalk);
            Q(outline[steps].x-7,outline[steps].y-7,14,14,Sand);
        }
        readonly Vector2[] outline=new Vector2[81];
        const string DesertTip="穿过沙丘与峡谷，在遗迹前减速，沿盐湖冲刺。";
        void Tracks(){
            Head("COURSE    /    RACE SELECT","赛道选择");
            ButtonAt("七段全程",ActionId.Choose,76,248,558,49,"22.09 km");
            for(int i=0;i<7;i++)ButtonAt(R164Race.StageName(i),ActionId.Choose,76,301+53*i,558,49,LengthText(i),false,i+1);
            ButtonAt("特别赛事",ActionId.Events,76,672,558,49,"四种新赛制");
            ButtonAt("绯红沙海",ActionId.Choose,76,725,558,49,"5.20 km",false,8);
            int stage=Mathf.Clamp(focus-1,-1,7);
            Q(681,254,834,522,Plate);Q(681,254,834,4,Mint);
            if(focus==8){
                T("SPECIAL EVENTS    /    04",725,276,723,45,21,Mint,true);
                T("赤湾环线与沙海挑战",724,318,731,65,36,Chalk,true);
                for(int i=0;i<4;i++){
                    T("0"+(i+1),725,406+76*i,84,65,22,Mint,true);
                    T(EventNames[i],818,406+76*i,392,65,26,Chalk,true);
                    T(i==3?"单人计时":"4 / 6 / 8 车",1200,406+76*i,256,65,22,Pale,false,R);
                }
                return;
            }
            T(stage==7?"独立路线    /    竞速与计时":stage<0?"全程    /    四种模式":"分段练习    /    0"+(stage+1),725,276,723,45,21,Mint,true);
            T(stage==7?"绯红沙海    5.20 km":stage<0?"城市出发，驶向浮空岛":R164Race.StageName(stage)+"    "+LengthText(stage),724,318,731,65,36,Chalk,true);
            if(stage>=0){
                Shape(stage);
                T("白色起点     /     橙色终点     ·     主路线示意",722,588,733,37,18,Pale,false,C);
            }else{
                Q(766,463,664,3,Line);
                for(int i=0;i<7;i++){
                    Q(762+i*110,458,13,13,i==6?Sand:Mint);
                    T(R164Race.StageName(i),722+i*110,481,94,52,23,Chalk,true,C);
                }
            }
            T(stage==7?DesertTip:stage<0?"可选全程竞速、计时挑战、漂移挑战和自由驾驶。":Tips[stage],725,636,742,56,22,Chalk,true);
            T(stage==7?"单人计时可挑战影子，也可选择 4、6 或 8 车竞速。":stage<0?"选下方任一赛段可直接开始单人练习。":"单独计时，可反复练习，不影响正式成绩。",725,699,730,46,21,Sand);
        }
        void PracticeGrid(){
            if(R198Desert.Active){SandGrid199();return;}
            ButtonAt("路况天气",ActionId.Weather,76,270,548,67,WeatherNames[S.Weather],true);
            {
                ButtonAt("影子赛车",ActionId.Ghost,76,344,548,67,G.Enabled?"显示":"隐藏",true);
                Opacity198(76,418,548,67);
                float best=G.Preview(S.Car,S.Weather,P.Stage);
                T(best>0?"本段最快影子    "+TimeText(best):"本车型和天气下尚无赛段轨迹",79,498,558,55,23,Mint,true);
                T("踩油门同步起跑。复位后本次轨迹不计。",79,560,538,66,22,Pale);
                Q(768,534,753,95,Plate);
                T(RouteTitle+"    ·    "+LengthText(P.Stage),806,551,670,59,26,Mint,true);
            }
            Q(768,640,753,147,Plate);
            T(Tip,807,659,668,102,24,Chalk,true);
        }
        void Segment(){
            if(R198Desert.Active&&page!=Page.Waiting&&!P.Failed){SandResult199();return;}
            bool waiting=page==Page.Waiting;
            Head(RouteTitle,waiting?"正在准备赛段":P.Failed?"赛道路面未就绪":"练习结束");
            Q(74,271,1440,360,Plate);Q(74,271,6,360,Mint);
            T(R147Showroom.Names[S.Car]+"    /    "+WeatherNames[S.Weather]+"    /    "+LengthText(P.Stage),118,297,1328,60,28,Mint,true);
            T(waiting?"定位车辆，等待路面就绪":P.Failed?"请重试或返回展厅":TimeText(P.Elapsed),117,365,1314,112,60,Chalk,true);
            T(waiting?Tip:P.Failed?"请检查赛道加载情况":R198Desert.Active?"独立路线成绩可在赛事历史中查看。":(G.Saved?"已保存本段最快影子":G.Status)+"    ·    不计入全程成绩",118,512,1302,67,26,Pale);
            if(waiting)return;
            ButtonAt("返回展厅",ActionId.Leave,76,704,552,76);
            ButtonAt("重试本段",ActionId.Retry,749,704,552,76);
        }
    }
}
