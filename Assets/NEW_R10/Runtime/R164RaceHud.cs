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
        readonly Text rank,title,timer,distance,line,summary,details;
        Camera camera;
        float next;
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
        Text Label(string name,float x,float y,float w,float h,int size,Color32 color,bool right=false){
            var r=Box(name,panel,x,y,w,h);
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
            Label("Grid",79,7,35,61,18,Muted).text="/ 4";
            title=Label("Sector",123,3,228,30,17,Muted);
            timer=Label("Clock",122,27,135,44,26,White);
            distance=Label("Interval",247,29,106,42,17,Aqua,true);
            line=Label("Status",16,79,336,36,17,White);
            line.resizeTextForBestFit=true;line.resizeTextMinSize=11;line.resizeTextMaxSize=17;
            line.horizontalOverflow=HorizontalWrapMode.Wrap;
            line.verticalOverflow=VerticalWrapMode.Truncate;
            summary=Label("Personal",16,117,336,33,17,Gold);
            details=Label("Sector times",16,151,336,84,16,White);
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
        void Result(R164Race race){
            result=true;
            panel.sizeDelta=new Vector2(368,246);
            summary.text=race.Practising?"练习结束    不计入纪录":
                (race.NewBest?"个人新纪录    ":"个人最佳    ")+Stamp(race.NewBest?race.Elapsed:race.PreviousBest)
                +"     超越 "+race.Passes+" 次";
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
            if(Time.unscaledTime<next&&previous==message&&race.Finished==result&&race.Position==place&&level==R164Race.Difficulty)return;
            next=Time.unscaledTime+.085f;
            previous=message;
            if(place!=race.Position){place=race.Position;rank.text="P"+place;}
            level=R164Race.Difficulty;
            if(race.Finished&&!result)Result(race);
            if(!race.Finished&&result){
                result=false;summary.text=details.text="";panel.sizeDelta=new Vector2(368,118);
            }
            title.text=(race.Practising?"练习   ":race.Finished?"完赛   ":"0"+(race.Stage+1)+" / 07   ")+
                R164Race.StageName(race.Stage)+"   ·   "+R164Race.DifficultyName(level);
            timer.text=Stamp(race.Elapsed);
            distance.text=race.Finished?(place==1?"冠军":"+"+race.FinalGap.ToString("F2")+" s"):
                !race.Started?"待发车":!race.HasGap?"":(place==1?"领先 ":"距前 ")+Mathf.RoundToInt(Mathf.Abs(race.Gap))+" m";
            bar.sizeDelta=new Vector2(336*Mathf.Clamp01(race.Finished?1:race.Progress/R164Course.Finish),3);
            string hint=R164Finish.Current?.Hint;
            line.text=race.Finished?(string.IsNullOrEmpty(hint)?"驶入停车区":hint):
                message??(!race.Started?((xr?"左手 X 长按 1 秒":"F1")+" 切换难度    踩油门发车"):
                    "分段    "+Stamp(race.StageTime)+"       全程    "+(race.Progress*.001f).ToString("F2")+" km");
            line.color=message!=null?Gold:White;
        }
    }
}
