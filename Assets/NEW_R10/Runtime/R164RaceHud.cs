using UnityEngine;
using UnityEngine.UI;
using System.Globalization;

namespace VRRacing.Desktop
{
    // One canvas per race. The binocular sign is fixed to the driving position,
    // without following headset motion. Reflection cameras exclude UI layer 5.
    internal sealed class R164RaceHud
    {
        static readonly Color32 White=new Color32(246,249,248,255),Gold=new Color32(255,182,95,255),
            Aqua=new Color32(104,237,218,255),Muted=new Color32(187,211,222,255);
        readonly Canvas canvas;
        readonly RectTransform root,panel,bar;
        readonly Font font;
        readonly Material ink;
        readonly XrViewDirector view;
        readonly VrCockpitRig rig;
        readonly Text nav,goal,reference;
        int shownPart=-1;
        float untilPart;
        readonly Text rank,title,timer,distance,line,summary,details,grid;
        readonly Text[] signals=new Text[3];
        readonly Text[] order=new Text[8],intervals=new Text[8];
        readonly int[] lastDrivers={-2,-2,-2,-2,-2,-2,-2,-2};
        readonly int[] lastValues={-1,-1,-1,-1,-1,-1,-1,-1};
        readonly RectTransform lights,board,playerRow;
        readonly Text go,completed,choices,safety,driftSummary;
        readonly string[] drivers=new string[7];
        static readonly string[] Labels={"812 GTS","V8 FASTBACK","ELECTRIC GT","HYPERCAR","POCKET ROCKET","RALLY HATCH",
            "TARGA","TRACK DAY","WIDEBODY","PG86","S34","GMS 4×4"};
        static readonly Color32[] Colours={new Color32(128,194,255,255),new Color32(255,152,141,255),
            new Color32(222,232,240,255),new Color32(255,213,103,255),new Color32(103,229,200,255),
            new Color32(255,122,91,255),new Color32(190,155,255,255)};
        int oldSize=-1,signal=-1,known=-1,contact=-1;
        Camera camera;
        float next,absUntil,skimUntil;
        string previous;
        bool result;
        int titleState=-1,intervalMetres=-1,intervalSign;
        static readonly string[] P={"","P1","P2","P3","P4","P5","P6","P7","P8"};
        // NEW R14.43. Prime the exact sizes used during the first overtakes
        // while the HUD is still hidden. Glyph uploads can rebuild all labels
        // sharing this dynamic font, including those on the results board.
        void PrimeGrid(){
            if(!font||!font.dynamic)return;
            font.RequestCharactersInTexture("P12345678计时漂移漫游",39);
            font.RequestCharactersInTexture("0123456789:.",26);
            font.RequestCharactersInTexture("0123456789:.mPk/ 领先距前分段全程发车完成超越被锁定位已准备倒计时保持油门积水滑平稳收调节制动ABS·漂移分连×+",17);
            font.RequestCharactersInTexture("0123456789 ·普通标准轻松休闲激烈对抗城市雨夜八车稳健练习高手善于超越弯道新秀漂移最佳连×分",16);
        }
        int place,level=-1;
        public bool Visible=>canvas&&canvas.enabled;
        public bool Stereo{get;private set;}
        static RectTransform Box(string name,Transform parent,float x,float y,float w,float h){
            var g=new GameObject(name,typeof(RectTransform)){layer=5};
            var r=(RectTransform)g.transform;
            if(parent)r.SetParent(parent,false);
            r.anchorMin=r.anchorMax=r.pivot=Vector2.up;
            r.anchoredPosition=new Vector2(x,-y);
            r.sizeDelta=new Vector2(w,h);
            return r;
        }
        RectTransform Block(string name,Transform parent,float x,float y,float w,float h,Color32 tint){
            var r=Box(name,parent,x,y,w,h);
            var image=r.gameObject.AddComponent<Image>();
            image.color=tint;image.raycastTarget=false;image.material=ink;
            return r;
        }
        Text Label(string name,float x,float y,float w,float h,int size,Color32 color,bool right=false,Transform parent=null){
            var r=Box(name,parent?parent:panel,x,y,w,h);
            var text=r.gameObject.AddComponent<Text>();
            text.raycastTarget=false;text.material=ink;text.font=font;text.fontSize=size;
            text.color=color;text.supportRichText=false;
            text.alignment=right?TextAnchor.MiddleRight:TextAnchor.MiddleLeft;
            text.verticalOverflow=VerticalWrapMode.Overflow;
            text.horizontalOverflow=HorizontalWrapMode.Overflow;
            return text;
        }
        internal R164RaceHud(Transform owner,XrViewDirector director){
            view=director;
            rig=Object.FindObjectOfType<VrCockpitRig>(true);
            ink=new Material(Resources.Load<Shader>("R149Text"));
            font=Font.CreateDynamicFontFromOSFont(new[]{"Microsoft YaHei UI","Microsoft YaHei","SimHei","Arial"},28);
            PrimeGrid();
            root=Box("Race timing",owner,0,0,368,118);
            canvas=root.gameObject.AddComponent<Canvas>();
            canvas.enabled=false;
            panel=Block("Standings",root,0,0,368,118,new Color32(6,21,34,217));
            Block("Accent",panel,0,0,4,76,Gold);
            Block("Track",panel,16,76,336,3,new Color32(95,132,150,133));
            bar=Block("Progress",panel,16,76,1,3,Aqua);
            rank=Label("Place",15,0,68,73,39,Gold);
            grid=Label("Grid",79,7,40,61,18,Muted);
            title=Label("Sector",122,3,233,30,16,Muted);
            timer=Label("Clock",122,27,135,44,26,White);
            distance=Label("Interval",247,29,106,42,17,Aqua,true);
            line=Label("Status",16,79,336,36,17,White);
            line.resizeTextForBestFit=true;line.resizeTextMinSize=11;line.resizeTextMaxSize=17;
            line.horizontalOverflow=HorizontalWrapMode.Wrap;
            line.verticalOverflow=VerticalWrapMode.Truncate;
            nav=Label("Bend",16,111,336,33,18,Aqua);
            goal=Label("Objective",16,145,336,31,16,Muted);
            reference=Label("Ghost gap",16,175,336,34,17,Aqua);
            reference.resizeTextForBestFit=true;reference.resizeTextMinSize=13;reference.resizeTextMaxSize=17;
            reference.horizontalOverflow=HorizontalWrapMode.Wrap;
            reference.verticalOverflow=VerticalWrapMode.Truncate;
            reference.enabled=false;
            summary=Label("Personal",16,117,336,33,17,Gold);
            details=Label("Sector times",16,149,336,84,16,White);
            choices=Label("Grid controls",16,107,336,31,16,Muted);
            safety=Label("Contact mode",16,135,336,28,16,Aqua);
            lights=Block("Starting signals",panel,0,118,368,68,new Color32(7,18,30,232));
            for(int i=0;i<3;i++)
                signals[i]=Label("Lens",16+51*i,0,51,63,41,Muted,false,lights);
            go=Label("Launch",164,0,185,65,24,White,true,lights);
            lights.gameObject.SetActive(false);
            driftSummary=Label("Drive",16,232,336,28,16,Aqua);
            driftSummary.resizeTextForBestFit=true;driftSummary.resizeTextMinSize=12;driftSummary.resizeTextMaxSize=16;
            driftSummary.gameObject.SetActive(false);
            board=Block("Race classification",panel,0,264,368,200,new Color32(4,17,27,135));
            Block("Rule",board,16,0,336,2,new Color32(87,143,168,144));
            completed=Label("Finishers",16,4,196,30,16,Muted,false,board);
            Label("Leader gap",216,4,136,30,15,Muted,true,board).text="用时 / 距榜首";
            playerRow=Block("Player row",board,7,34,354,22,new Color32(248,149,66,39));
            for(int i=0;i<8;i++){
                int y=34+i*22;
                order[i]=Label("Driver",16,y,222,22,16,White,false,board);
                intervals[i]=Label("Gap",234,y,118,22,16,Aqua,true,board);
            }
            board.gameObject.SetActive(false);
        }
        public void Hide(){if(canvas)canvas.enabled=false;}
        public void Dispose(){
            if(root)Object.Destroy(root.gameObject);
            if(ink)Object.Destroy(ink);
            if(font)Object.Destroy(font);
        }
        static readonly char[] clockText="00:00.00".ToCharArray();
        static void Digits(int index,int value){
            clockText[index]=(char)('0'+value/10);
            clockText[index+1]=(char)('0'+value%10);
        }
        internal static string Stamp(float seconds){
            if(seconds<0)return "--:--.--";
            int h=Mathf.RoundToInt(seconds*100);
            if(h>=600000)return string.Format(CultureInfo.InvariantCulture,"{0:00}:{1:00}.{2:00}",h/6000,h/100%60,h%100);
            // Unity main thread. One immutable result, no boxed parameters.
            Digits(0,h/6000);Digits(3,h/100%60);Digits(6,h%100);
            return new string(clockText);
        }
        void Mount(Camera eye,bool xr){
            camera=eye;Stereo=xr;
            canvas.renderMode=xr?RenderMode.WorldSpace:RenderMode.ScreenSpaceCamera;
            canvas.worldCamera=eye;canvas.sortingOrder=30;
            if(xr){
                root.pivot=new Vector2(.5f,.5f);root.sizeDelta=new Vector2(368,118);
                root.localScale=Vector3.one*.00164f;
                panel.anchoredPosition=Vector2.zero;panel.localScale=Vector3.one;
            }else{
                // The finish is over 12 km from the origin. At the near clip
                // plane a single world-space float step spans many glyph pixels.
                // The overlay shader uses ZTest Always at this larger distance.
                canvas.planeDistance=Mathf.Clamp(12f,eye.nearClipPlane+.035f,eye.farClipPlane-.1f);
                panel.anchoredPosition=new Vector2(22,-20);
            }
            next=0;
        }
        void Signal(int value){
            signal=value;
            lights.gameObject.SetActive(value!=0);
            if(value==0)return;
            bool launch=value==4;
            go.text=launch?"绿灯    发车":"准备    "+value;
            go.color=launch?Aqua:White;
            for(int i=0;i<3;i++){
                bool on=launch||i<4-value;
                signals[i].text=on?"●":"○";
                signals[i].color=launch?new Color32(90,255,158,255):on?
                    new Color32(255,84,71,255):new Color32(122,151,169,255);
            }
        }
        void RefreshRows(R164Race race){
            if(known==race.Finishers&&known==R164Race.FieldSize)return;
            if(known!=race.Finishers){
                known=race.Finishers;
                completed.text="完赛    "+known+" / "+R164Race.FieldSize;
            }
            for(int i=0;i<R164Race.FieldSize;i++){
                int id=race.StandingDriver(i+1);
                float gap=race.StandingGap(i+1);
                int value=gap<0? -Mathf.CeilToInt(race.Remaining(i+1))-1:Mathf.RoundToInt(gap*1000);
                if(id==lastDrivers[i]&&value==lastValues[i])continue;
                if(id!=lastDrivers[i]){
                    if(id<0)playerRow.anchoredPosition=new Vector2(7,-34-i*22);
                    order[i].text="P"+(i+1)+"    "+(id<0?"你    "+Labels[Mathf.Clamp(race.Slot,0,11)]:drivers[id]);
                    order[i].color=id<0?Gold:Colours[id];
                    lastDrivers[i]=id;
                }
                lastValues[i]=value;
                intervals[i].text=gap<0?("剩余 "+(-1-value)+" m"):i==0?Stamp(race.StandingTime(1)):
                    "+"+gap.ToString("F3",CultureInfo.InvariantCulture)+" s";
                intervals[i].color=id<0?Gold:gap<0?Muted:White;
            }
        }
        void Result(R164Race race){
            result=true;
            known=-1;
            int size=R164Race.FieldSize;
            for(int i=0;i<8;i++){
                if(i<size-1){
                    int slot=R162Rivals.SlotFor(i);
                    drivers[i]="#"+R162Rivals.NumberFor(i)+"  "+((uint)slot<Labels.Length?Labels[slot]:"待定");
                }
                lastDrivers[i]=-2;
                order[i].gameObject.SetActive(i<size);intervals[i].gameObject.SetActive(i<size);
            }
            board.sizeDelta=new Vector2(368,45+22*size);
            board.gameObject.SetActive(size>1);
            panel.sizeDelta=new Vector2(368,size>1?309+22*size:264);
            driftSummary.gameObject.SetActive(true);
            driftSummary.text=race.DrivingGrade+"    漂移 "+race.DriftScore+" 分    最佳连漂 ×"+race.DriftChain;
            if(race.EventMode==3){
                summary.text="旅途结束    自由驾驶不记录成绩";
                details.text="城市   /   盘山   /   石林   /   山口\n大桥   /   海底   /   终章";
                driftSummary.text="";
                return;
            }
            string personal;
            if(race.EventMode==2)personal=race.DriftScore==0?"未完成有效漂移":
                race.NewBest?"刷新纪录    "+race.DriftScore+" 分":
                "个人最佳    "+Mathf.RoundToInt(race.PreviousBest)+" 分";
            else {
                float delta=race.PreviousBest-race.Elapsed;
                personal=race.PreviousBest<0?"首次完赛    "+Stamp(race.Elapsed):
                    Mathf.Abs(delta)<.0005f?"追平个人纪录":(race.NewBest?"新纪录    快 ":"距最佳    慢 ")+Mathf.Abs(delta).ToString("F3",CultureInfo.InvariantCulture)+" s";
            }
            summary.text=race.Practising?"练习结束    不计入纪录":size==1?personal:personal+"     超越 "+race.Passes+" 次";
            var sb=new System.Text.StringBuilder(140);
            for(int i=0;i<7;i++){
                if(i>0)sb.Append(i%2==0?"\n":"          ");
                sb.Append(R164Race.StageName(i)).Append("   ").Append(Stamp(race.Split(i)));
            }
            details.text=sb.ToString();
        }
        // NEW R14.55. Retain the same seat-fixed VR canvas and update cadence.
        // Never show a podium or rival spacing in an empty field.
        void Solo(R164Race race,bool xr,bool waiting,string message){
            bool drift=race.EventMode==2,free=race.EventMode==3;
            int key=race.Stage+8*R170Weather.Mode+(race.Finished?40:0)+(race.Practising?80:0);
            if(titleState!=key){
                titleState=key;
                string leg=R198Desert.Active?R200Event.Title:race.Finished?"抵达终点":"0"+(race.Stage+1)+" "+R164Race.StageName(race.Stage);
                title.text=leg+"   ·   "+R170Weather.Name+(race.Practising&&!free?"   ·   练习":"");
            }
            timer.text=free?(race.Progress*.001f).ToString("F2",CultureInfo.InvariantCulture)+" km":
                drift?race.DriftScore+" 分":Stamp(race.Elapsed);
            distance.text=waiting?"准备出发":race.CountingDown?"倒计时":race.Finished?
                (race.NewBest?"新纪录":"已抵达"):free?"自由驾驶":drift?
                (race.DriftMultiplier>0?"连漂 ×"+race.DriftMultiplier:race.CleanDrifts+" 次"):
                "第 "+(race.Stage+1)+" / 7 段";
            choices.text=waiting?(free?"不计排名和成绩    沿路线自由探索":
                drift?"可控侧滑后回正得分    连漂最高 ×4":"依次通过七段    挑战最短用时"):"";
            safety.text=waiting?(free?(xr?"沿赛道标记前进":"F4 切换天气    沿赛道标记前进"):
                race.PreviousBest>0?"个人最佳    "+(drift?Mathf.RoundToInt(race.PreviousBest)+" 分":Stamp(race.PreviousBest)):
                "首次挑战    完整跑完即可结算"):"";
            if(waiting&&race.EventMode==1&&!R198Desert.Active){
                safety.text=!R197Ghost.Enabled?"影子隐藏    仍记录最快轨迹":R197Ghost.HasGhost?"影子目标    "+Stamp(R197Ghost.BestTime):"有效完赛后保存首条影子轨迹";
            }
            if(race.Finished){
                var guide=R164Finish.Current?.Hint;
                line.text=string.IsNullOrEmpty(guide)?"驶入停车区":guide;
            }else if(message!=null)line.text=message;
            else if(waiting)line.text=free?"踩油门直接出发":"踩油门开始倒计时";
            else if(race.CountingDown)line.text="已锁定发车位    可保持油门";
            else if(drift)line.text=race.DriftPending>0?"本次漂移    +"+race.DriftPending+"    平稳回正结算":
                "有效漂移 "+race.CleanDrifts+" 次    最佳连漂 ×"+race.DriftChain;
            else if(free)line.text=race.Stage<6?"下一站    "+R164Race.StageName(race.Stage+1):"终点站    沿标线驶向车库";
            else line.text="本段 "+Stamp(race.StageTime)+"    "+(race.PreviousBest>0?
                "最佳 "+Stamp(race.PreviousBest):"已完成 "+race.CompletedStages+" / 7");
            line.color=message!=null?Gold:drift&&race.DriftPending>0?Aqua:White;
            bar.sizeDelta=new Vector2(336*Mathf.Clamp01(race.Finished?1:race.Progress/R164Course.Finish),3);
        }
        float readAt,readStation=-999;
        int lastRoad=-1;
        string ReadRoad(int stage,Vector3 vehicle){
            float s=R164Course.PlayerMetres;
            float end=R196Practice.Active?R196Practice.EndMetres:stage==6?R164Course.Finish:R164Course.End(stage);
            float ahead=end-s;
            if(ahead<165)return (R198Desert.Active?"沙海终点":R196Practice.Active?"练习终点":stage==6?"冲线后减速入库":"下一段   "+R164Race.StageName(stage+1))+"    "+Mathf.Max(0,Mathf.RoundToInt(ahead))+" m";
            if(stage==5&&s>14465&&s<14685)return "海底分岔    两侧均可通行";
            var flight=R161Flight.Current;
            if(stage==6&&flight&&flight.Frame){
                float z=flight.Frame.InverseTransformPoint(vehicle).z;
                if(flight.InAir)return "飞跃中    回正方向，准备落地";
                if(z>=R161Isles.StartZ-90&&z<R161Isles.SplitZ)
                    return flight.Mode==2?"浮岛三线    连续桥面":"浮岛三线    中路直行，右路可飞跃";
                if(z>=R161Isles.SplitZ&&z<R161Isles.MergeZ&&flight.Lane==1)
                    return flight.Armed?"保持方向    准备飞跃":"沿桥面前进    保持车距";
                if(z>=R161Isles.MergeZ&&z<R161Isles.EndZ)return "三路汇合    留意侧后方来车";
            }
            bool right=s>14676&&s<16376&&(vehicle-R164Course.AltPoint(s)).sqrMagnitude<(vehicle-R164Course.Point(s)).sqrMagnitude;
            Vector3 Point(float f)=>Vector3.ProjectOnPlane(right?R164Course.AltPoint(f):R164Course.Point(f),Vector3.up);
            Vector3 first=Point(s+10)-Point(s);
            for(int n=0;n<130;n+=20){
                Vector3 direction=Point(s+n+32)-Point(s+n+18);
                float bend=Vector3.SignedAngle(first,direction,Vector3.up);
                if(Mathf.Abs(bend)<15)continue;
                string arrow=bend>0?"右弯":"左弯";
                float angle=Vector3.Angle(first,Point(s+n+42)-Point(s+n+23));
                return (n==0?"当前":n+" m 后")+"    "+arrow+(angle>38?"    入弯减速":"    留意弯心");
            }
            return R196Practice.Active?"沿赛道前行    留意路侧标线":"本段剩余    "+(ahead*.001f).ToString("0.00")+" km";
        }
        void Navigate(R164Race r,Transform car,bool driving){
            bool show=driving&&R164Course.Ready&&R195Session.Enabled;
            if(show&&(Time.unscaledTime>=readAt||Mathf.Abs(readStation-R164Course.PlayerMetres)>8||
                    lastRoad!=R164Course.PlayerStage||R164Course.Relocated)){
                readStation=R164Course.PlayerMetres;lastRoad=R164Course.PlayerStage;
                readAt=Time.unscaledTime+.18f;
                nav.text=ReadRoad(R164Course.PlayerStage,car.position);
                goal.text=R196Career.Progress;
            }
            if(nav.enabled!=show)nav.enabled=show;
            bool challenge=show&&!string.IsNullOrEmpty(goal.text);
            if(goal.enabled!=challenge)goal.enabled=challenge;
            bool timed=show&&R197Times.Timed(r);
            if(timed&&r.CompletedStages!=shownPart){
                shownPart=r.CompletedStages;
                untilPart=shownPart>0?Time.unscaledTime+3.2f:0;
            }
            bool split=timed&&shownPart>0&&shownPart<7&&Time.unscaledTime<untilPart;
            bool trial=show&&!R200Event.Timed&&!R199SandRace.Racing&&R197Ghost.Enabled&&
                (timed&&r.EventMode==1||R196Practice.Active&&!R195Session.Recovered);
            bool extra=split||trial;
            if(reference.enabled!=extra)reference.enabled=extra;
            if(extra){
                reference.rectTransform.anchoredPosition=new Vector2(16,challenge?-175:-145);
                float dt=0;
                bool comparable=false;
                if(split){
                    int part=shownPart-1;
                    float best=R197Times.Old(part);
                    dt=r.Split(part)-best;comparable=best>0;
                    reference.text=R164Race.StageName(part)+"    "+Stamp(r.Split(part))+"   "+(comparable?R197Times.Difference(dt):"首次计时");
                }else if(R197Ghost.HasDelta&&R197Ghost.HasGhost){
                    dt=R197Ghost.Delta;comparable=true;
                    reference.text="影子    "+(Mathf.Abs(dt)<.005f?"并驾齐驱":(dt>0?"落后 ":"领先 ")+Mathf.Abs(dt).ToString("0.00",CultureInfo.InvariantCulture)+" s");
                }else reference.text=R197Ghost.HasGhost?"影子    等待同里程参照":"影子    完赛后生成首条轨迹";
                reference.color=comparable&&dt>.005f?Gold:Aqua;
            }
            if(show)panel.sizeDelta=new Vector2(368,(challenge?181:151)+(extra?32:0));
        }
        internal void Tick(R164Race race,PG.CarController car,bool xr){
            if(R195Session.Blocked){Hide();return;}
            var eye=view?view.ActiveCamera:null;
            if(!eye){Hide();return;}
            if(camera!=eye||Stereo!=xr)Mount(eye,xr);
            if(xr){
                var seat=rig&&rig.PlayerTarget?rig.PlayerTarget:null;
                var pose=seat?seat:car.transform;
                Vector3 origin=seat?seat.position:pose.position+pose.up*1.15f;
                Quaternion rotation=pose.rotation;
                if(R161Flight.Comfort>0){
                    Vector3 flat=Vector3.ProjectOnPlane(pose.forward,Vector3.up);
                    if(flat.sqrMagnitude>.0001f)rotation=Quaternion.Slerp(rotation,Quaternion.LookRotation(flat),.86f*R161Flight.Comfort);
                }
                Vector3 offset=rotation*new Vector3(-.614f,.334f,1.66f);
                root.SetPositionAndRotation(origin+offset,Quaternion.LookRotation(offset,rotation*Vector3.up));
                if((root.position-eye.transform.position).sqrMagnitude<1){Hide();return;}
            }else{
                float k=Mathf.Clamp(Mathf.Min(eye.pixelWidth/1536f,eye.pixelHeight/864f),.5f,2.5f);
                if(Mathf.Abs(panel.localScale.x-k)>.0001f)panel.localScale=Vector3.one*k;
            }
            if(!canvas.enabled){canvas.enabled=true;next=0;}
            string message=race.Message;
            // Latch short pulses. No head motion or flashing high-contrast overlays.
            if(race.Started&&!race.Finished){
                float now=Time.unscaledTime;
                if(R171ABS.Pulse>.03f)absUntil=now+.38f;
                if(R171ABS.Hydro>.14f)skimUntil=now+.62f;
                if(now<skimUntil)message=now<absUntil?"积水滑水   ·   ABS 调节制动":"积水滑水   ·   平稳收油";
                else if(now<absUntil)message="ABS   ·   调节制动";
            }else absUntil=skimUntil=0;
            if(Time.unscaledTime<next&&(!race.Started||race.Finished||!R195Session.Enabled||Mathf.Abs(readStation-R164Course.PlayerMetres)<10)&&previous==message&&race.Finished==result&&race.Position==place&&
                level==R164Race.Difficulty&&contact==R164Race.ContactLevel&&oldSize==R164Race.FieldSize&&signal==race.StartSignal)return;
            if(signal!=race.StartSignal)Signal(race.StartSignal);
            if(oldSize!=R164Race.FieldSize){
                oldSize=R164Race.FieldSize;
                grid.text=oldSize==1?"":"/ "+oldSize;
            }
            next=Time.unscaledTime+.085f;
            previous=message;
            if(place!=race.Position){
                place=race.Position;
                rank.text=race.EventMode==1?"计时":race.EventMode==2?"漂移":race.EventMode==3?"漫游":
                    (uint)place<P.Length?P[place]:"P"+place;
            }
            level=R164Race.Difficulty;contact=R164Race.ContactLevel;
            if(race.Finished&&!result)Result(race);
            if(!race.Finished&&result){
                result=false;driftSummary.gameObject.SetActive(false);summary.text=details.text="";board.gameObject.SetActive(false);
            }
            if(result&&oldSize>1)RefreshRows(race);
            bool waiting=!race.Started&&!race.CountingDown;
            if(!result&&(!race.Started||signal!=0||!R195Session.Enabled)&&panel.sizeDelta.y!=(waiting?171:118))panel.sizeDelta=new Vector2(368,waiting?171:118);
            Navigate(race,car.transform,race.Started&&!race.Finished&&signal==0);
            if(oldSize==1){
                Solo(race,xr,waiting,message);
                if(R196Practice.Active){
                    bool sand=R199SandRace.Racing;
                    rank.text=sand?"P"+R199SandRace.Rank:R198Desert.Active?"沙海":"练习";timer.text=Stamp(R196Practice.Elapsed);
                    float left=Mathf.Max(0,R196Practice.EndMetres-R164Course.PlayerMetres);
                    distance.text=Mathf.RoundToInt(left)+" m";
                    line.text=message??(waiting?"踩油门开始计时":"单段计时    不写入全程纪录");
                    choices.text=waiting?"到达段尾自动结算，可重试":"";
                    if(sand){
                        choices.text=waiting?R164Race.DifficultyName(R164Race.Difficulty)+"难度    "+R199SandRace.Cars+" 车参赛":"";
                        line.text=message??(waiting?"踩油门开始倒计时":race.CountingDown?"保持油门，等待绿灯":
                            "第 "+R199SandRace.Rank+" / "+R199SandRace.Cars+" 名    超车 "+R199SandRace.Passes+" 次");
                        safety.text=waiting?(xr?"VR 保护开启    对手会避让":"注意两侧来车    先择线再加速"):"";
                    }
                    else if(waiting)
                        safety.text=!R197Ghost.Enabled?"影子隐藏    仍记录本段轨迹":
                            R197Ghost.HasGhost?"同步目标    "+Stamp(R197Ghost.BestTime):"完成一段即可生成影子";
                    else safety.text=waiting?"暂停菜单可复位或返回展厅":"";
                    if(R200Event.Kind>0){
                        var mode=R200Event.Kind;
                        if(R200Event.Timed){
                            rank.text="限时";
                            timer.text=Stamp(R200Event.Remaining);
                            distance.text="门 "+Mathf.Min(5,R200Event.Checks+1)+" / 5";
                        }
                        if(!waiting&&race.Started){
                            string raceHint;
                            if(mode==1){
                                raceHint="第 "+R200Event.LapNumber+" / "+R200Event.Laps+" 圈    距计圈线 "+Mathf.Max(0,Mathf.RoundToInt(R200Event.Next-race.Progress))+" m";
                            }else if(mode==2){
                                raceHint=R199SandRace.Remaining<=2?"决胜冲刺    先冲线获胜":
                                    "剩 "+R199SandRace.Remaining+" 辆    淘汰倒数 "+Mathf.CeilToInt(Mathf.Max(0,R199SandRace.GateGap))+" m";
                            }else if(mode==3){
                                float gap=R199SandRace.TargetGap;
                                raceHint="目标 "+R198Drivers.Name(R199SandRace.Target)+"    "+(gap>0?"落后 ":"领先 ")+Mathf.Abs(gap).ToString("0.0")+" m";
                            }else raceHint="距"+(R200Event.Checks==4?"终点":"计时门")+" "+Mathf.Max(0,Mathf.RoundToInt(R200Event.Next-race.Progress))+" m    已用 "+Stamp(race.Elapsed);
                            bool danger=mode==2&&R199SandRace.Rank==R199SandRace.Remaining;
                            line.text=message??(danger?"末位    距淘汰线 "+Mathf.CeilToInt(R199SandRace.GateGap)+" m":raceHint);
                            line.color=message!=null||danger||(mode==4&&R200Event.Remaining<=6)?Gold:White;
                            choices.text=safety.text="";
                        }else if(R200Event.Timed){
                            line.text=race.CountingDown?"保持油门，等待绿灯":"踩油门开始倒计时";
                            safety.text="逐门增加时间    余量可累积";choices.text="限时穿越    5 座计时门";
                        }
                    }
                    bar.sizeDelta=new Vector2(336*Mathf.InverseLerp(R196Practice.StartMetres,R196Practice.EndMetres,R164Course.PlayerMetres),3);
                }
                return;
            }
            choices.text=!waiting?"":race.ConfiguredRace?"油门触发倒计时    绿灯后自动松闸":(xr?"长按 X 难度  A 车数  B 对抗  X+A 天气":"F1 难度  F11 车数  F12 对抗  F4 天气");
            string intensity=R164Race.ContactName(contact);
            if(waiting){
                var flight=R161Flight.Current;
                bool soft=flight&&(flight.Mode==2||flight.Mode==1&&contact<2);
                safety.text=R170Weather.Name+"   ·   "+intensity+"对抗   ·   "+(xr?"VR 车身保护开启":soft?"车身保护开启":"允许有限接触");
            }else safety.text="";
            int status=race.Practising?8:race.Finished?9:race.Stage;
            int signature=status+16*(level+4*(contact+(waiting?4:0)));
            if(titleState!=signature){
                titleState=signature;
                string leg=race.Practising?"练习":race.Finished?"完赛":"0"+(race.Stage+1)+" "+R164Race.StageName(race.Stage);
                title.text=leg+"   ·   "+R164Race.DifficultyName(level)+(waiting?"难度":"   ·   "+intensity+"对抗");
            }
            string elapsed=Stamp(race.Elapsed);
            timer.text=elapsed;
            if(!race.Finished&&race.Started&&race.HasGap){
                int gap=Mathf.RoundToInt(Mathf.Abs(race.Gap));
                int sign=place==1?1:-1;
                if(intervalMetres!=gap||intervalSign!=sign){
                    intervalMetres=gap;intervalSign=sign;
                    distance.text=(sign==1?"领先 ":"距前 ")+gap+" m";
                }
            }else{
                intervalSign=0;
                distance.text=race.Finished?(place==1?"冠军":"+"+race.FinalGap.ToString("F2")+" s"):
                    race.CountingDown?"发车倒计时":!race.Started?"待发车":"";
            }
            bar.sizeDelta=new Vector2(336*Mathf.Clamp01(race.Finished?1:race.Progress/R164Course.Finish),3);
            string hint=R164Finish.Current?.Hint;
            line.text=race.Finished?(string.IsNullOrEmpty(hint)?"驶入停车区":hint):
                message??(race.CountingDown?(xr?"VR 保护开启    可保持油门":"已锁定发车位    可保持油门"):!race.Started?
                    (!race.ConfiguredRace&&!xr&&!R171Event.Active?"N 雨夜八车  ·  踩油门发车":"踩油门开始倒计时")+(race.PreviousBest>0?"    最佳 "+Stamp(race.PreviousBest):!xr&&R171Event.Active?"    I 雨刮":"    准备 3 秒"):
                    "分段    "+(race.StageTime==race.Elapsed?elapsed:Stamp(race.StageTime))+"       全程    "+(race.Progress*.001f).ToString("F2")+" km");
            // Safety and race messages always have priority. No new headset panels.
            bool driftLine=message==null&&!race.Finished&&race.Started&&race.ShowDrift;
            if(driftLine)line.text=race.DriftPending>0?"漂移    "+race.DriftScore+"   +"+race.DriftPending:
                "漂移    "+race.DriftScore+" 分      连漂 ×"+race.DriftMultiplier;
            line.color=message!=null?Gold:driftLine?Aqua:White;
        }
    }
}
