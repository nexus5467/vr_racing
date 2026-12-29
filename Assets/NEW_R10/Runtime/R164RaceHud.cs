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
        readonly Text rank,title,timer,distance,line,summary,details,grid;
        readonly Text[] signals=new Text[3];
        readonly Text[] order=new Text[8],intervals=new Text[8];
        readonly int[] lastDrivers={-2,-2,-2,-2,-2,-2,-2,-2};
        readonly int[] lastValues={-1,-1,-1,-1,-1,-1,-1,-1};
        readonly RectTransform lights,board,playerRow;
        readonly Text go,completed,choices,safety;
        readonly string[] drivers=new string[7];
        static readonly string[] Labels={"812 GTS","V8 FASTBACK","ELECTRIC GT","HYPERCAR","POCKET ROCKET","RALLY HATCH",
            "TARGA","TRACK DAY","WIDEBODY","PG86","S34","GMS 4×4"};
        static readonly Color32[] Colours={new Color32(128,194,255,255),new Color32(255,152,141,255),
            new Color32(222,232,240,255),new Color32(255,213,103,255),new Color32(103,229,200,255),
            new Color32(255,122,91,255),new Color32(190,155,255,255)};
        int oldSize=-1,signal=-1,known=-1,contact=-1,lastMode=-1;
        Camera camera;
        float next,absUntil,skimUntil;
        string previous;
        bool result;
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
            summary=Label("Personal",16,117,336,33,17,Gold);
            details=Label("Sector times",16,149,336,84,16,White);
            choices=Label("Grid controls",16,107,336,31,16,Muted);
            safety=Label("Contact mode",16,135,336,28,16,Aqua);
            lights=Block("Starting signals",panel,0,118,368,68,new Color32(7,18,30,232));
            for(int i=0;i<3;i++)
                signals[i]=Label("Lens",16+51*i,0,51,63,41,Muted,false,lights);
            go=Label("Launch",164,0,185,65,24,White,true,lights);
            lights.gameObject.SetActive(false);
            board=Block("Race classification",panel,0,241,368,200,new Color32(4,17,27,135));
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
        internal static string Stamp(float seconds){
            if(seconds<0)return "--:--.--";
            int h=Mathf.RoundToInt(seconds*100);
            return string.Format(CultureInfo.InvariantCulture,"{0:00}:{1:00}.{2:00}",h/6000,h/100%60,h%100);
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
            board.gameObject.SetActive(true);
            panel.sizeDelta=new Vector2(368,286+22*size);
            float delta=race.PreviousBest-race.Elapsed;
            string personal=race.PreviousBest<0?"首次完赛    "+Stamp(race.Elapsed):
                Mathf.Abs(delta)<.0005f?"追平个人纪录":(race.NewBest?"新纪录    快 ":"距最佳    慢 ")+Mathf.Abs(delta).ToString("F3",CultureInfo.InvariantCulture)+" s";
            summary.text=race.Practising?"练习结束    不计入纪录":personal+"     超越 "+race.Passes+" 次";
            var sb=new System.Text.StringBuilder(140);
            for(int i=0;i<7;i++){
                if(i>0)sb.Append(i%2==0?"\n":"          ");
                sb.Append(R164Race.StageName(i)).Append("   ").Append(Stamp(race.Split(i)));
            }
            details.text=sb.ToString();
        }
        internal void Tick(R164Race race,PG.CarController car,bool xr){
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
            int curMode=(int)RaceModeManager.Mode;
            if(Time.unscaledTime<next&&previous==message&&race.Finished==result&&race.Position==place&&
                level==R164Race.Difficulty&&contact==R164Race.ContactLevel&&oldSize==R164Race.FieldSize&&
                signal==race.StartSignal&&lastMode==curMode)return;
            bool modeChanged=lastMode!=curMode;
            lastMode=curMode;
            if(signal!=race.StartSignal)Signal(race.StartSignal);
            if(RaceModeManager.IsFreeRoam){
                if(signal!=0)Signal(0);
                result=false;summary.text=details.text="";board.gameObject.SetActive(false);
                next=Time.unscaledTime+.12f;previous=message;
                rank.text="休闲";rank.fontSize=24;rank.color=Aqua;
                grid.text="";
                panel.sizeDelta=new Vector2(368,118);
                choices.text="";safety.text="";
                title.text="0"+(race.Stage+1)+" "+R164Race.StageName(race.Stage)+"   ·   自由漫游";
                timer.text=(race.Progress*.001f).ToString("F2",CultureInfo.InvariantCulture)+" km";
                distance.text=R170Weather.Name;distance.color=Aqua;
                bar.sizeDelta=new Vector2(336*Mathf.Clamp01(race.Progress/R164Course.Finish),3);
                line.text=message??(xr?"左手 Y 键打开主菜单（模式 · 传送 · 音乐）":"Tab 打开主菜单（模式 · 传送 · 音量 · 切歌）");
                line.color=message!=null?Gold:Muted;
                return;
            }
            if(RaceModeManager.IsGhost){
                if(modeChanged){rank.text="影子";rank.fontSize=24;rank.color=Aqua;grid.text="";}
                else {rank.text="影子";rank.fontSize=24;rank.color=Aqua;grid.text="";}
            }else if(modeChanged||place!=race.Position||oldSize!=R164Race.FieldSize){
                place=race.Position;
                rank.text="P"+place;rank.fontSize=39;rank.color=Gold;
                oldSize=R164Race.FieldSize;
                grid.text="/ "+oldSize;
            }
            next=Time.unscaledTime+.085f;
            previous=message;
            level=R164Race.Difficulty;contact=R164Race.ContactLevel;
            if(race.Finished&&!result&&RaceModeManager.IsCompetitive)Result(race);
            if(!race.Finished&&result){
                result=false;summary.text=details.text="";board.gameObject.SetActive(false);
            }
            if(result&&RaceModeManager.IsCompetitive)RefreshRows(race);
            bool waiting=!race.Started&&!race.CountingDown;
            if(!result)panel.sizeDelta=new Vector2(368,waiting?171:118);
            if(RaceModeManager.IsGhost){
                var ghost=RaceGhostController.Current;
                choices.text=waiting?(xr?"左手 Y 键打开主菜单选模式与音乐":"Tab 打开主菜单（切换模式 · 音量 · 天气 · 切歌）"):"";
                safety.text=waiting?(ghost&&ghost.HasGhost
                    ?("历史最快影子  "+Stamp(ghost.GhostBestTime)+"   ·   "+R170Weather.Name)
                    :("暂无影子纪录 · 本局将自动缓存基准   ·   "+R170Weather.Name)):"";
                string gLeg=race.Practising?"练习":race.Finished?"完赛":"0"+(race.Stage+1)+" "+R164Race.StageName(race.Stage);
                title.text=gLeg+"   ·   影子对抗";
                timer.text=Stamp(race.Elapsed);
                if(ghost&&ghost.HasTimeDelta){
                    float d=ghost.TimeDeltaSeconds;
                    distance.text=(d<=0f?"领先 -":"落后 +")+Mathf.Abs(d).ToString("F2",CultureInfo.InvariantCulture)+"s";
                    distance.color=d<=0f?new Color32(92,242,156,255):new Color32(255,118,108,255);
                }else{
                    distance.text=race.CountingDown?"倒计时":!race.Started?(ghost&&ghost.HasGhost?"影子就绪":"首局基准"):(ghost&&ghost.HasGhost?"影子对比":"录制基准");
                    distance.color=Aqua;
                }
                bar.sizeDelta=new Vector2(336*Mathf.Clamp01(race.Finished?1:race.Progress/R164Course.Finish),3);
                line.text=race.Finished?"冲线完成 · 请查看结算面板":
                    message??(race.CountingDown?"已锁定发车位    可保持油门":!race.Started?"踩油门开始 3 秒倒计时":
                        "分段    "+Stamp(race.StageTime)+"       全程    "+(race.Progress*.001f).ToString("F2")+" km");
                line.color=message!=null?Gold:White;
                return;
            }
            choices.text=waiting?(xr?"左手 Y 键打开主菜单（模式 · 难度 · 音乐）":"Tab 打开主菜单（模式 · 难度 · 音量 · 天气 · 切歌）"):"";
            string intensity=R164Race.ContactName(contact);
            if(waiting){
                var flight=R161Flight.Current;
                bool soft=flight&&(flight.Mode==2||flight.Mode==1&&contact<2);
                safety.text=R170Weather.Name+"   ·   "+intensity+"对抗   ·   "+(xr?"VR 车身保护开启":soft?"车身保护开启":"允许有限接触");
            }else safety.text="";
            string leg=race.Practising?"练习":race.Finished?"完赛":"0"+(race.Stage+1)+" "+R164Race.StageName(race.Stage);
            title.text=leg+"   ·   "+R164Race.DifficultyName(level)+(waiting?"难度":"   ·   "+intensity+"对抗");
            timer.text=Stamp(race.Elapsed);
            distance.color=Aqua;
            distance.text=race.Finished?(place==1?"冠军":"+"+race.FinalGap.ToString("F2")+" s"):
                race.CountingDown?"发车倒计时":!race.Started?"待发车":!race.HasGap?"":(place==1?"领先 ":"距前 ")+Mathf.RoundToInt(Mathf.Abs(race.Gap))+" m";
            bar.sizeDelta=new Vector2(336*Mathf.Clamp01(race.Finished?1:race.Progress/R164Course.Finish),3);
            string hint=R164Finish.Current?.Hint;
            line.text=race.Finished?(string.IsNullOrEmpty(hint)?"驶入停车区":hint):
                message??(race.CountingDown?(xr?"VR 保护开启    可保持油门":"已锁定发车位    可保持油门"):!race.Started?
                    (!xr&&!R171Event.Active?"N 雨夜八车  ·  踩油门发车":"踩油门开始倒计时")+(race.PreviousBest>0?"    最佳 "+Stamp(race.PreviousBest):!xr&&R171Event.Active?"    I 雨刮":"    准备 3 秒"):
                    "分段    "+Stamp(race.StageTime)+"       全程    "+(race.Progress*.001f).ToString("F2")+" km");
            line.color=message!=null?Gold:White;
        }
    }
}
