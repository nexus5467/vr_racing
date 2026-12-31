using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using P=VRRacing.Desktop.R196Practice;
using K=VRRacing.Desktop.R196Settings;
using J=VRRacing.Desktop.R196Career;
using W=VRRacing.Desktop.R197Wheel;
using G=VRRacing.Desktop.R197Ghost;
using S=VRRacing.Desktop.R195Session;

namespace VRRacing.Desktop
{
    // Small pool of UI quads, shared typefaces and no runtime image files.
    public sealed class R195Ink:MaskableGraphic
    {
        internal Color left,right;
        internal float cut;
        internal void Shade(Color a,Color b,float slant=0){
            left=a;right=b;cut=slant;SetVerticesDirty();
        }
        protected override void OnPopulateMesh(VertexHelper v){
            v.Clear();
            var r=rectTransform.rect;
            v.AddVert(new Vector3(r.xMin,r.yMin),left,Vector2.zero);
            v.AddVert(new Vector3(r.xMin+cut,r.yMax),left,Vector2.up);
            v.AddVert(new Vector3(r.xMax+cut,r.yMax),right,Vector2.one);
            v.AddVert(new Vector3(r.xMax,r.yMin),right,Vector2.right);
            v.AddTriangle(0,1,2);v.AddTriangle(2,3,0);
        }
    }
    public sealed partial class R195Menu
    {
        static readonly Color32 Mint=new Color32(113,248,211,255),Sea=new Color32(28,160,156,255),
            Chalk=new Color32(242,249,247,255),Pale=new Color32(188,211,219,255),
            Steel=new Color32(120,157,174,255),Line=new Color32(119,176,185,63),
            Dark=new Color32(6,17,27,255),Plate=new Color32(11,29,41,242),Sub=new Color32(20,43,56,241),
            Sand=new Color32(255,184,104,255),Void=new Color32(5,14,24,0);
        Canvas canvas;
        Font font,display;
        RectTransform body;
        Camera mounted;
        Material ink;
        int count,boxes,labels,worldCount;
        readonly List<Image> plates=new List<Image>(56);
        readonly List<R195Ink> quads=new List<R195Ink>(68);
        readonly List<Text> text=new List<Text>(82);
        struct Button {
            public Rect rect;
            public ActionId action;
            public int value;
            public bool step;
            public Graphic bg;
            public Text label,sub,tag;
        }
        readonly Button[] buttons=new Button[25];
        RectTransform RectRoot(string title,Transform parent){
            var go=new GameObject(title,typeof(RectTransform)){layer=5};
            var t=(RectTransform)go.transform;
            if(parent)t.SetParent(parent,false);
            return t;
        }
        void Create(){
            font=Font.CreateDynamicFontFromOSFont(new[]{"Microsoft YaHei UI","Microsoft YaHei","SimHei","Arial"},32);
            display=Font.CreateDynamicFontFromOSFont(new[]{"Arial","Segoe UI"},42);
            var shader=Resources.Load<Shader>("R149Text");
            if(shader)ink=new Material(shader);
            var rt=RectRoot("R195 • Race centre",null);
            canvas=rt.gameObject.AddComponent<Canvas>();
            body=RectRoot("Content",rt);
            body.anchorMin=body.anchorMax=body.pivot=Vector2.one*.5f;
            body.sizeDelta=new Vector2(1600,900);
            body.anchoredPosition=Vector2.zero;
        }
        int width,height;
        void Mount(){
            mounted=Eye;
            if(!canvas)return;
            var rect=(RectTransform)canvas.transform;
            width=Screen.width;height=Screen.height;
            canvas.renderMode=xr?RenderMode.WorldSpace:RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder=312;
            canvas.worldCamera=xr?mounted:null;
            if(xr){
                rect.sizeDelta=new Vector2(1600,900);
                rect.localScale=Vector3.one*.00132f;
                if(mounted){
                    var t=mounted.transform;
                    Vector3 f=Vector3.ProjectOnPlane(t.forward,Vector3.up);
                    if(f.sqrMagnitude<.01f)f=Vector3.forward;
                    rect.SetPositionAndRotation(t.position+f.normalized*1.68f-Vector3.up*.045f,Quaternion.LookRotation(f,Vector3.up));
                }
                body.localScale=Vector3.one;
            }else{
                rect.rotation=Quaternion.identity;
                body.localScale=Vector3.one*Mathf.Min(width/1600f,height/900f);
            }
        }
        void Place(RectTransform t,float x,float y,float w,float h){
            t.anchorMin=t.anchorMax=t.pivot=Vector2.up;
            t.localRotation=Quaternion.identity;t.SetAsLastSibling();t.sizeDelta=new Vector2(w,h);t.anchoredPosition=new Vector2(x,-y);
            if(!t.gameObject.activeSelf)t.gameObject.SetActive(true);
        }
        Graphic Q(float x,float y,float w,float h,Color a,float cut=0,Color? end=null){
            if(xr){
                if(worldCount==plates.Count){
                    var plate=RectRoot("Panel",body).gameObject.AddComponent<Image>();
                    plate.raycastTarget=false;plate.material=ink;plates.Add(plate);
                }
                var fill=plates[worldCount++];Place(fill.rectTransform,x,y,w,h);
                fill.color=end.HasValue?Color.Lerp(a,end.Value,.72f):a;
                return fill;
            }
            if(boxes==quads.Count){
                var item=RectRoot("Shape",body).gameObject.AddComponent<R195Ink>();
                item.raycastTarget=false;quads.Add(item);
            }
            var v=quads[boxes++];Place(v.rectTransform,x,y,w,h);
            v.material=xr?ink:null;v.Shade(a,end??a,cut);return v;
        }
        Text T(string s,float x,float y,float w,float h,int size,Color tint,bool bold=false,
            TextAnchor align=TextAnchor.MiddleLeft,bool latin=false,bool italic=false){
            if(labels==text.Count){
                var t=RectRoot("Type",body).gameObject.AddComponent<Text>();
                t.raycastTarget=false;t.supportRichText=false;
                t.verticalOverflow=VerticalWrapMode.Truncate;
                t.horizontalOverflow=HorizontalWrapMode.Wrap;text.Add(t);
            }
            var v=text[labels++];Place(v.rectTransform,x,y,w,h);
            v.font=latin?display:font;v.material=xr?ink:null;v.alignment=align;
            v.fontStyle=italic?FontStyle.BoldAndItalic:bold?FontStyle.Bold:FontStyle.Normal;
            v.resizeTextForBestFit=true;v.resizeTextMaxSize=xr?Mathf.Max(23,size):size;
            v.resizeTextMinSize=Mathf.Min(17,size);v.fontSize=v.resizeTextMaxSize;
            v.color=tint;v.text=s;return v;
        }
        const TextAnchor R=TextAnchor.MiddleRight,C=TextAnchor.MiddleCenter;
        void ButtonAt(string s,ActionId action,float x,float y,float w=474,float h=70,
            string val=null,bool step=false,int number=0){
            int at=count++;
            var row=new Button{rect=new Rect(x,y,w,h),action=action,value=number,step=step};
            row.bg=Q(x,y,w,h,Sub,6);
            bool narrow=w<240;
            if(!narrow)row.tag=T(page==Page.Grid?(at==0?"GO":at.ToString("D2")):(at+1).ToString("D2"),x+22,y,44,h,16,Mint,true,TextAnchor.MiddleLeft,true);
            float space=narrow?15:77;
            row.label=T(s,x+space,y,w-space-(step?w*.5f:narrow?12:70),h,narrow?21:25,Chalk,true,narrow?C:TextAnchor.MiddleLeft);
            if(!narrow)row.sub=T(step?"‹    "+val+"    ›":val??"›",x+w*.52f,y,w*.48f-20,h,step?23:val!=null?19:33,Pale,true,step?C:R);
            buttons[at]=row;
        }
        void Refresh(){
            for(int i=0;i<count;i++){
                var b=buttons[i];bool on=i==focus;
                bool negative=b.action==ActionId.Yes;
                var colour=negative?Sand:Mint;
                var tint=i==hover?Sea:Plate;
                if(b.bg is R195Ink q)q.Shade(on?colour:tint,on?colour:i==hover?Sea:Sub,b.rect.width<240?0:6);
                else b.bg.color=on?colour:tint;
                b.label.color=on?Dark:Chalk;
                if(b.tag)b.tag.color=on?Dark:Steel;
                if(b.sub)b.sub.color=on?Dark:Mint;
            }
        }
        void Rail(){
            Q(68,43,10,26,Mint,10);Q(84,43,10,26,Mint,10);Q(100,43,10,26,Mint,10);
            T("VR RACING",132,32,210,48,27,Chalk,true,TextAnchor.MiddleLeft,true,true);
            T(hall?"港湾车展":R199Season.Active?"锦标赛":R198Desert.Active?R200Event.Title:P.Active?"分段练习":R195Event.ModeName(S.Mode),337,35,180,42,20,Pale);
            string a=S.Failed||J.Failed||R201Bank.Failed||R199Profiles.Failed?"存档未写入":S.Restored?"已从备份恢复":S.Finishes+" 次完赛";
            Q(1170,32,365,50,Void,0,Plate);
            T(a+"     /     "+(xr?"VR":"PC")+"    1.0 RC1",1150,34,361,44,18,S.Failed?Sand:Pale,true,R);
            Q(68,94,1464,1,Line);
        }
        void KeysRow(){
            Q(68,822,1464,1,Line);
            string help=xr?"左摇杆 + A  选择       右手指向 + 扳机  点击       B  返回       左手菜单键  菜单":
                "方向键  选择 / 调整       Enter  确认       Esc  返回       鼠标  点击";
            if(W.Connected)help="G923    十字键选择 / 调整     "+W.Value(0)+" 确认     "+W.Value(1)+" 返回     "+W.Value(2)+" 菜单";
            T(help,69,837,1040,42,19,Pale);
            T(notice??(hall?"HARBOR   /   01":"VR RACING   /   "+(R198Desert.Active?R200Event.Title:R164Race.StageName(race.Stage))),
                955,837,574,42,notice!=null?21:17,notice!=null?Sand:Mint,true,R);
        }
        void Head(string eyebrow,string title,int w=800){
            T(eyebrow,72,121,w,35,19,Mint,true);
            T(title,68,157,w,91,54,Chalk,true);
        }
        static string TimeText(float s){
            if(s<0)return "—";
            int ms=Mathf.RoundToInt(s*1000);
            return (ms/60000).ToString("00")+":"+((ms/1000)%60).ToString("00")+"."+(ms%1000).ToString("000");
        }
        string Best(){
            if(S.Mode==3)return "不限时";
            float pb=R195Event.Best(S.Mode,S.Car,S.Weather,S.Field,S.Difficulty,S.Contact);
            return pb<0?"暂无纪录":S.Mode==2?Mathf.RoundToInt(pb)+" 分":TimeText(pb);
        }
        void FooterCar(){
            Q(830,682,700,118,Void,0,Plate);
            T((S.Car+1).ToString("D2")+"   /   12      "+R147Showroom.Types[S.Car],940,686,555,39,18,Mint,true,R);
            T(R147Showroom.Names[S.Car],880,715,615,75,48,Chalk,true,R,true,true);
            Q(1510,703,4,71,Mint);
        }
        void Home(){
            T("港湾车展    /    夜间开放",74,117,500,45,22,Mint,true);
            T("VR RACING",63,150,640,114,95,Chalk,true,TextAnchor.MiddleLeft,true,true);
            T("城市起跑     /     七段赛道     /     浮岛终点",76,256,622,47,22,Pale);
            ButtonAt("开始比赛",ActionId.Start,76,325,496,66,"全程");
            ButtonAt("赛道选择",ActionId.Routes,76,397,496,60,"特别赛事");
            ButtonAt("漫游展厅",ActionId.Gallery,76,463,496,60);
            ButtonAt("生涯与挑战",ActionId.Records,76,529,496,60,J.UnlockedCount+" / "+J.BadgeCount+"  成就");
            ButtonAt("设置中心",ActionId.Options,76,595,496,60);
            ButtonAt("驾驶指南",ActionId.Help,76,661,496,60);
            ButtonAt("退出游戏",ActionId.Exit,76,727,496,60);
            ButtonAt("赛事回放",ActionId.Cinema,1000,367,519,68,R202Tape.Ready?TimeText(R202Tape.Duration):"观赛室",false,-1);
            ButtonAt("我的车库",ActionId.Garage,1000,288,519,68,Credits201(R201Bank.Balance));
            ButtonAt("车手档案",ActionId.Profiles,1000,130,519,68,R199Profiles.Name);
            if(R199Resume.Saved!=null)ButtonAt("继续比赛",ActionId.LoadProgress,1000,209,519,68,R199Resume.Saved.Track);
            else if(R199Resume.Issue.Length>0)T(R199Resume.Issue,964,210,560,61,21,Sand,true);
            FooterCar();
        }
        void Cars(){
            Head(P.Active?RouteTitle:R198Campaign.Active?"生涯竞速    /    自有车辆":"01   /   02       选择车辆",R147Showroom.Names[S.Car],686);
            T(R147Showroom.Types[S.Car],73,245,630,48,27,Mint,true);
            T(R195Cars.Brief(S.Car),73,313,595,77,26,Chalk,true);
            Q(73,412,563,1,Line);
            T("原厂    "+R195Cars.Specs(S.Car),73,421,598,54,20,Pale);
            T(Kit201(S.Car),74,469,607,36,19,Mint,true);
            T("驾驶建议",73,504,248,39,20,Sand,true);
            T(R195Cars.Advice(S.Car),73,545,566,100,23,Chalk);
            ButtonAt("赛前设置",ActionId.Go,76,690,528,80);
            ButtonAt("上一辆",ActionId.Prev,959,711,160,62);
            ButtonAt("下一辆",ActionId.Next,1360,711,160,62);
            Q(1120,711,240,62,Plate);T((S.Car+1).ToString("D2")+"    /    12",1120,711,240,62,24,Chalk,true,C,true);
            T(R198Campaign.Active?"左右切换自有车辆":W.Connected?"拨片选车    "+W.Value(5)+" 改装":"左右切换车辆",987,773,500,38,18,Pale,false,C);
        }
        void Grid(){
            Head("02   /   02       "+R147Showroom.Names[S.Car],R199Season.Active?R199Season.Title:finalGrid202?"冠军决战":"赛前设置");
            ButtonAt(xr?"前往车门":"上车出发",ActionId.Drive,76,709,548,77);
            if(P.Active){PracticeGrid();return;}
            ButtonAt("比赛模式",ActionId.Mode,76,270,548,67,R198Campaign.Active?"生涯竞速":R195Event.ModeName(S.Mode),!R198Campaign.Active);
            ButtonAt("路况天气",ActionId.Weather,76,344,548,67,WeatherNames[S.Weather],true);
            if(S.Mode==0){
                ButtonAt("参赛车辆",ActionId.Field,76,418,548,67,S.Field+" 辆",true);
                ButtonAt("对手难度",ActionId.Level,76,492,548,67,R164Race.DifficultyName(S.Difficulty),true);
                ButtonAt("碰撞对抗",ActionId.Contact,76,566,548,67,R164Race.ContactName(S.Contact),true);
            }else if(S.Mode==1){
                ButtonAt("影子赛车",ActionId.Ghost,76,418,548,67,G.Enabled?"显示":"隐藏",true);
                float t=G.Preview(S.Car,S.Weather);
                Q(76,569,548,61,Plate);
                T(t>0?"最快轨迹    "+TimeText(t):"尚无同车同天气轨迹",101,573,497,52,24,Mint,true);
            }else{
                Q(76,425,548,172,Plate);
                T("单人路线",108,444,464,45,24,Mint,true);
                T(S.Mode==3?(xr||W.Connected?"从暂停菜单选择快速传送，无需返回展厅。":"按 F2 选段，或按 1 至 7 直接传送。"):"没有 AI 对手。回到全程竞速时，沿用上次的车数、难度和对抗设置。",108,491,465,85,21,Pale);
            }
            if(S.Mode<2)ButtonAt("分段纪录",ActionId.Times,1220,139,305,77);
            if(S.Mode==0)ButtonAt("发车阵容",ActionId.Lineup,810,139,386,77,S.Field+" 辆");
            if(S.Mode==1)Opacity198(75,495,548,65);
            T("当前最佳    "+Best(),80,644,550,53,21,Pale);
            if(J.Selected>=0){
                bool fits=J.Fits(J.Selected);
                Q(762,536,766,78,Plate,6);
                T((fits?"追踪中    /    ":"条件不符    /    ")+J.TaskGoal(J.Selected),797,543,690,62,23,fits?Mint:Sand,true);
            }
            Q(762,622,766,169,Plate,6);
            Q(787,650,4,114,Mint);
            T(R195Event.ModeName(S.Mode),815,642,670,53,31,Chalk,true);
            T(Rule[S.Mode],815,698,662,67,22,Pale);
        }
        void Guide(){
            Head("DRIVING SCHOOL    /    0"+(slide+1)+"    ·    03",slide==0?"准备出发":slide==1?"驾驶与路线":"冲线与下一局");
            string[] l,r;
            if(slide==0){
                l=new[]{xr?"左摇杆":"W A S D",xr?"A / 右扳机":"E  上车",xr?"坐稳后再确认":"F  改装",xr?"左手菜单键":"Tab"};
                r=new[]{"在展厅漫游，靠近车辆查看车型",xr?"在车门旁确认，按提示入座":"走近车辆后按 E，等待车门关闭与点火",xr?"面朝车辆正前方，等待淡入完成":"在车旁打开改装台，确认后保存外观","漫游中返回主菜单，可重新选车和设置比赛"};
            }else if(slide==1){
                l=new[]{K.KeyLabel(0)+" / "+K.KeyLabel(1),K.KeyLabel(2)+" / "+K.KeyLabel(3),K.KeyLabel(4),"R"};
                r=new[]{"踩油门发车，停稳后保持刹车可倒车","控制方向。过弯前先减速，入弯后逐步加油","转向时短拉手刹，松开后控制油门，反打回正","异常时回到本段安全位置。本局转为练习，不刷新纪录"};
            }else{
                l=new[]{xr?"左手菜单键":"Esc",xr?"右手 A":"B",xr?"左摇杆 + A":"Enter",xr?"长按右手 B":"停稳后返回"};
                r=new[]{"暂停后可继续、返回安全位置、重新开始或退出比赛","冲线后辅助入库。也可手动把车停入中央车位","结算页查看成绩，可重新挑战、展示车辆或返回展厅","错过车位时停稳一秒，按界面提示返回展厅"};
            }
            for(int i=0;i<4;i++){
                int y=279+i*89;
                Q(73,y,1454,82,i%2==0?Plate:Sub);
                T(l[i],107,y,326,82,26,Mint,true);
                T(r[i],467,y,1023,82,24,Chalk);
            }
            T(slide==1&&xr?"驾驶操作以车辆当前输入设备为准。上表列出键盘操作。":"顺着路标和传送门前进，中途可在暂停菜单重看指南。",78,646,1420,47,21,Pale);
            ButtonAt(slide<2?"下一页":guideFrom==Page.Grid?"准备出发":"完成",ActionId.Next,76,712,478,74);
            if(slide<2)ButtonAt(guideFrom==Page.Grid?"跳过并出发":"跳过",ActionId.Drive,635,715,229,68);
            ButtonAt("返回",ActionId.Back,1287,715,218,68);
        }
        void Metric(int x,int y,int w,string caption,string value){
            Q(x,y,w,134,Sub);
            T(caption,x+28,y+14,w-56,35,19,Pale);
            T(value,x+28,y+49,w-56,68,39,Chalk,true);
        }
        void Career(){
            Head("DRIVER    /    PROFILE","生涯纪录");
            Metric(73,268,461,"有效完赛",S.Finishes.ToString());
            Metric(554,268,461,"竞速冠军",S.Wins.ToString());
            Metric(1035,268,487,"最高连漂","× "+S.Longest);
            Q(73,428,1449,187,Plate);
            if(S.Finishes>0){
                T("上次完赛     /     "+R195Event.ModeName(S.LastMode),112,449,620,55,22,Mint,true);
                T(R147Showroom.Names[S.LastCar],111,509,670,77,43,Chalk,true);
                T(TimeText(S.LastSeconds),845,449,613,64,36,Chalk,true,R,true);
                T(S.LastMode==0?"第 "+S.LastPosition+" 名":S.LastMode==2?S.LastPoints+" 分":"计时挑战",856,513,600,60,23,Pale,true,R);
            }else{
                T("第一场正式完赛后，这里会留下你的成绩。",112,455,1335,65,31,Chalk,true);
                T("自由驾驶和复位后的练习不写入正式纪录。",112,525,1335,46,22,Pale);
            }
            T(J.Selected>=0?"追踪挑战    /    "+J.TaskName(J.Selected)+"      "+J.TaskGoal(J.Selected):"选择一项挑战，在赛前自动匹配比赛模式。",75,632,1380,49,21,Pale);
            ButtonAt("挑战任务",ActionId.Tasks,76,716,231,72);
            ButtonAt("成就  "+J.UnlockedCount+"/"+J.BadgeCount,ActionId.Badges,319,716,231,72);
            ButtonAt("车辆统计",ActionId.Stats,562,716,231,72);
            ButtonAt("赛事历史",ActionId.History,805,716,231,72);
            ButtonAt("生涯  Lv."+R198Campaign.Level,ActionId.Campaign,1048,716,231,72);
            ButtonAt("返回主菜单",ActionId.Back,1291,716,231,72);
            ButtonAt("我的车库",ActionId.Garage,980,152,541,71,Credits201(R201Bank.Balance));
            ButtonAt("荣誉室",ActionId.Finale,627,152,332,71,"决战");
        }
        void Pause(){
            Head("PAUSED    /    "+(P.Active?"分段练习":R195Event.ModeName(S.Mode)),"已暂停");
            ButtonAt("继续驾驶",ActionId.Resume,76,257,506,58);
            if(!race.Finished)ButtonAt("复位到安全位置",ActionId.Reset,76,322,506,58);
            ButtonAt("重新开始",ActionId.Restart,76,387,506,58);
            ButtonAt("驾驶指南",ActionId.Help,76,452,506,58);
            ButtonAt("设置中心",ActionId.Options,76,517,506,58);
            if(race.Started&&!race.Finished&&!P.Completed)ButtonAt("保存并返回展厅",ActionId.SaveProgress,945,143,575,72);
            ButtonAt("赛道小地图",ActionId.Map,76,582,506,58,R196Map.Visible?"开":"关",true);
            bool jump=S.Mode==3&&!P.Active&&!race.Finished;
            bool ghost=(S.Mode==1||P.Active)&&!R200Event.Timed&&!R199SandRace.Racing&&!race.Finished;
            if(jump)ButtonAt("快速传送",ActionId.Jump,76,647,506,58);
            if(ghost)ButtonAt("影子赛车",ActionId.Ghost,76,647,506,58,G.Enabled?"显示":"隐藏",true);
            Q(736,279,776,402,Plate);
            if(ghost)Opacity198(786,603,648,63);
            ButtonAt("返回展厅",ActionId.Leave,76,jump||ghost?712:647,506,58);
            T(jump?"传送后车辆停稳，再踩油门继续探索。":"复位后本场转为练习，保留已存纪录。",747,700,766,60,21,Sand);
            T(R147Showroom.Names[S.Car],786,314,687,77,45,Chalk,true);
            T(WeatherNames[S.Weather]+"    /    "+(R199SandRace.Racing?R199SandRace.Cars+" 车  "+R200Event.Title:S.Mode==0?S.Field+" 车竞速":"单人路线"),788,407,682,45,24,Pale);
            T((R198Desert.Active?R200Event.Title:R164Race.StageName(race.Stage))+"     ·     "+(Mathf.Max(0,race.Progress-(R198Desert.Active?R198Desert.StartAt:0))*.001f).ToString("0.00")+" km",788,470,681,59,29,Mint,true);
            T(S.Mode==3&&!P.Active?"自由驾驶":TimeText(P.Active?P.Elapsed:race.Elapsed),787,535,651,63,48,Chalk,true);
        }
        void Report(){
            if(R199Season.Active){SeasonReport199();return;}
            bool valid=!race.Practising&&!S.Recovered&&S.Mode!=3;
            var hud=R164Finish.Current;
            Head(R195Event.ModeName(S.Mode)+"    /    "+R147Showroom.Names[S.Car],
                S.Mode==3?"旅程结束":!valid?"练习完成":S.Mode==0?"第 "+race.Position+" 名":S.Mode==2?race.DriftScore+" 分":TimeText(race.Elapsed));
            Metric(73,267,382,"全程用时",TimeText(race.Elapsed));
            Metric(473,267,325,"最长连漂","× "+race.DriftChain);
            Q(73,417,725,231,Plate);
            T(valid?(race.NewBest?"刷新个人最佳":"本场完成"):"未计入正式纪录",105,438,621,59,31,race.NewBest?Sand:Mint,true);
            T(valid?"上次最佳     "+(race.PreviousBest<=0?"暂无纪录":S.Mode==2?Mathf.RoundToInt(race.PreviousBest)+" 分":TimeText(race.PreviousBest)):
                S.Mode==3?"自由驾驶不计名次与纪录":"本场为练习，上次纪录保持不变",105,503,647,50,22,Pale);
            if(valid&&S.Mode<=1){
                string diff=race.PreviousBest>0?"较最佳    "+R197Times.Difference(race.Elapsed-race.PreviousBest):"首次完赛";
                if(S.Mode==1)diff+="     /     "+(G.Saved?"影子轨迹已保存":G.Status);
                else diff+="     /     超车 "+race.Passes+" 次";
                T(diff,105,561,652,56,22,Chalk);
            }else T("漂移 "+race.DriftScore+" 分     /     超车 "+race.Passes+" 次",105,561,652,56,22,Chalk);
            Q(828,267,697,381,Plate);
            bool multi=S.Mode==0;
            T(multi?"完赛顺序     "+race.Finishers+" / "+R164Race.FieldSize:"分段用时",858,278,638,47,23,Mint,true);
            int n=multi?R164Race.FieldSize:7;
            for(int i=0;i<n;i++){
                int y=328+38*i;
                int id=multi?race.StandingDriver(i+1):-2;
                float time=multi?race.StandingTime(i+1):race.Split(i);
                bool me=multi&&id==-1;
                string who=multi?(me?"你   /   "+R147Showroom.Names[S.Car]:
                    id>=0?R198Drivers.Name(id)+"  ·  "+R147Showroom.Names[Mathf.Clamp(R162Rivals.SlotFor(id),0,11)]:"待确认"):R164Race.StageName(i);
                if(me)Q(843,y,667,37,Sub);
                T((i+1).ToString("D2"),858,y,48,37,18,me?Mint:Steel,true);
                T(who,919,y,366,37,21,me?Mint:Chalk,true);
                T(time<0?"在途":TimeText(time),1279,y,214,37,21,me?Mint:Pale,false,R);
            }
            if(valid)Settlement201(J.Summary,649,48);
            if(valid&&S.Mode<=1){
                ButtonAt("返回展厅",ActionId.Leave,76,700,343,78);
                ButtonAt("分段对比",ActionId.Times,446,700,343,78);
                ButtonAt("再来一局",ActionId.Restart,816,700,343,78);
                ButtonAt(hud&&hud.Showing?"回到驾驶位":"展示车辆",ActionId.Show,1186,700,332,78);
                if(multi)ButtonAt("领奖台",ActionId.Podium,1100,148,423,72);
                if(R202Finale.FinishedNow)ButtonAt("通关仪式",ActionId.Finale,730,148,350,72,null,false,5);
                return;
            }
            ButtonAt("返回展厅",ActionId.Leave,76,700,425,78);
            ButtonAt("再来一局",ActionId.Restart,568,700,426,78);
            ButtonAt(hud&&hud.Showing?"回到驾驶位":"展示车辆",ActionId.Show,1060,700,451,78);
        }
        void Dialog(){
            bool quit=page==Page.Exit,restart=page==Page.Restart;
            Q(287,211,1026,465,Dark);Q(287,211,1026,5,Mint);
            T(quit?"退出游戏？":restart?"重新开始？":"返回展厅？",357,277,874,108,48,Chalk,true);
            T(quit?"已保存的纪录和车辆改装将保留。":race&&race.Finished?"本场结算已完成，已保存的纪录将保留。":"本场尚未完成，当前比赛进度将丢失。",
                359,391,882,81,25,Pale);
            ButtonAt(quit?"退出游戏":restart?"重新开始":"返回展厅",ActionId.Yes,361,512,402,83);
            ButtonAt("取消",ActionId.No,846,512,386,83);
        }
        void Paint(){
            boxes=labels=count=worldCount=0;
            bool preview=hall&&(page==Page.Workshop||page==Page.Home||page==Page.Cars||page==Page.Grid);
            if(filmScreen202)filmScreen202.gameObject.SetActive(false);
            if(page==Page.Film){FilmPanel202();}
            else if(preview&&!xr){
                Q(-1600,-960,1600,2820,Dark);
                Q(0,-960,508,2820,new Color32(5,15,25,252),0,new Color32(5,15,25,235));
                Q(508,-960,490,2820,new Color32(5,15,25,235),0,Void);

                Q(0,817,3200,1280,new Color32(5,15,25,239));
                Q(0,-1100,3200,1195,new Color32(5,15,25,222));
            }else{
                if(xr)Q(0,0,1600,900,new Color32(5,15,24,241));
                else Q(-1600,-900,4800,2700,new Color32(5,15,24,223));
            }
            if(page!=Page.Film)Rail();
            switch(page){
                case Page.Honours:case Page.FinalBrief:case Page.Credits:case Page.Goals:case Page.Trophies:Paint202Career();break;
                case Page.Reel:case Page.Screening:ReelPanel202();break;
                case Page.Film:break;
                case Page.Home:Home();break;
                case Page.Garage:Garage201();break;
                case Page.Workshop:Workshop201();break;
                case Page.Parts:Parts201();break;
                case Page.Invoice:Invoice201();break;
                case Page.Prize:Prize201();break;
                case Page.Season:case Page.SeasonTable:case Page.SeasonCup:SeasonPage199();break;
                case Page.Profiles:case Page.DriverName:case Page.BackupConfirm:ProfilesPage199();break;
                case Page.Suspend:case Page.Continue:case Page.Restoring:case Page.Lost:ResumePanel199();break;
                case Page.Tracks:Tracks();break;
                case Page.Events:Events200();break;
                case Page.Warp:case Page.Transfer:WarpPanel();break;
                case Page.Times:Comparison();break;
                case Page.Options:Options();
                    ButtonAt("设备与校准",ActionId.Devices,936,143,304,69);
                    ButtonAt("音乐库",ActionId.Library,1255,143,265,69);break;
                case Page.Library:Library198();break;
                case Page.Setup:case Page.Calibration:DevicePage198();break;
                case Page.Campaign:CampaignPage198();break;
                case Page.Lineup:case Page.Podium:Grid198(page==Page.Podium);break;
                case Page.History:case Page.Detail:case Page.Records:case Page.RecordChange:HistoryPanel();break;
                case Page.Display:DisplayCheck();break;
                case Page.Tasks:Tasks198();break;
                case Page.Badges:Badges198();break;
                case Page.Stats:Stats();break;
                case Page.Waiting:case Page.Segment:Segment();break;
                case Page.Cars:Cars();break;
                case Page.Grid:Grid();break;
                case Page.Guide:Guide();break;
                case Page.Career:Career();break;
                case Page.Pause:Pause();break;
                case Page.Results:Report();break;
                default:Dialog();break;
            }
            if((page==Page.Results||page==Page.Segment)&&R202Tape.Ready&&R202Tape.ThisRace&&
                !medals200&&(!R199Season.Active||R199Season.Counted||R199Season.Invalid))
                ButtonAt("赛事回放",ActionId.Cinema,604,24,393,61,TimeText(R202Tape.Duration),false,-1);
            if(page!=Page.Film&&page!=Page.Waiting&&page!=Page.Transfer&&page!=Page.Restoring)KeysRow();
            for(int i=worldCount;i<plates.Count;i++)plates[i].gameObject.SetActive(false);
            for(int i=boxes;i<quads.Count;i++)quads[i].gameObject.SetActive(false);
            for(int i=labels;i<text.Count;i++)text[i].gameObject.SetActive(false);
            focus=Mathf.Clamp(focus,0,Mathf.Max(0,count-1));
            Refresh();
        }
    }
}
