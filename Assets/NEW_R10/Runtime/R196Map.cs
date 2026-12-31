using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using S=VRRacing.Desktop.R195Session;

namespace VRRacing.Desktop
{
    // NEW R14.56. Adapted from this team's RaceMinimapHud.cs (nexus5467/vr_racing,
    // main bcffc112): per-stage projection, two-pass road drawing and same-stage
    // world markers. R195 owns menus and music. No extra camera or input module.
    [DisallowMultipleComponent, DefaultExecutionOrder(2060)]
    public sealed class R196Map : MonoBehaviour
    {
        const int Width=224,Height=182,Header=30,Pad=15,MaxSamples=720;
        const int OceanFork=7,IslandFork=8;
        // R164Line rightFork occupies indices 7338..8188 at 2 m per sample.
        const float Fork=14676,Join=16376;
        static readonly Color32 Card=new Color32(6,21,34,208),Rim=new Color32(9,39,58,255),
            Road=new Color32(101,227,213,250),Spur=new Color32(143,194,255,250),
            Gold=new Color32(255,207,90,255),White=new Color32(240,247,248,255),
            Red=new Color32(255,99,80,255),StartDot=new Color32(102,234,150,255);
        public static bool Visible {get;set;}=true;
        public bool Showing=>canvas&&canvas.enabled;
        public bool Stereo {get;private set;}
        public int ChartId {get;private set;}=-1;
        public int VisibleRivals {get;private set;}

        R164Race race;
        XrViewDirector view;
        PlayerVehicleSwitcher roster;
        VrCockpitRig rig;
        Camera eye;
        Canvas canvas;
        RectTransform root,card,player,ghost;
        Text title,progress;
        RawImage road;
        Font font;
        Material ink;
        Texture2D surface,pins;
        readonly RectTransform[] dots=new RectTransform[7];
        readonly Vector2[] line=new Vector2[MaxSamples+1],right=new Vector2[240],left=new Vector2[240];
        readonly Color32[] pixels=new Color32[Width*Height];
        Vector2 offset;
        float scale,nextPin,crop;
        int percent=-1,lapNumber=-1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetPreference(){Visible=true;}
        public static void Bind(R164Race owner){
            if(!owner||owner.GetComponent<R196Map>())return;
            owner.gameObject.AddComponent<R196Map>().race=owner;
        }
        void Start(){
            roster=FindObjectOfType<PlayerVehicleSwitcher>();
            view=FindObjectOfType<XrViewDirector>();
            rig=FindObjectOfType<VrCockpitRig>(true);
            var shader=Resources.Load<Shader>("R149Text");
            if(!race||!shader||!roster||!view){enabled=false;return;}
            ink=new Material(shader);
            font=Font.CreateDynamicFontFromOSFont(new[]{"Microsoft YaHei UI","Microsoft YaHei","SimHei","Arial"},20);
            if(font&&font.dynamic)font.RequestCharactersInTexture("0123456789%/城市盘山石林山口大桥海底终章分流浮岛岔路绯红沙海赤湾环线圈",16);
            root=Box("R196 route",transform,Width,Height+Header);
            canvas=root.gameObject.AddComponent<Canvas>();
            canvas.enabled=false;
            card=Box("Stage",root,Width,Height+Header);
            surface=NewTexture("R196 route map",Width,Height);
            var map=Box("Road",card,Width,Height);
            map.anchoredPosition=new Vector2(0,-Header);
            road=ImageAt(map,surface);
            var header=Box("Header",card,Width,Header);
            ImageAt(header,Texture2D.whiteTexture).color=Card;
            title=Label(header,false);progress=Label(header,true);
            pins=Symbols();
            for(int i=0;i<dots.Length;i++){
                dots[i]=Marker(map,false);
                dots[i].gameObject.SetActive(false);
            }
            if(!R199SandRace.Racing&&(race.EventMode==1||R196Practice.Active)){
                ghost=Marker(map,false);
                ghost.GetComponent<RawImage>().uvRect=new Rect(2f/3,0,1f/3,1);
                ghost.GetComponent<RawImage>().color=new Color32(80,255,240,255);
                ghost.gameObject.SetActive(false);
            }
            player=Marker(map,true);
        }
        static RectTransform Box(string name,Transform parent,float w,float h){
            var go=new GameObject(name,typeof(RectTransform)){layer=5};
            var rect=(RectTransform)go.transform;
            rect.SetParent(parent,false);
            rect.anchorMin=rect.anchorMax=rect.pivot=Vector2.up;
            rect.sizeDelta=new Vector2(w,h);
            rect.anchoredPosition=Vector2.zero;
            return rect;
        }
        RawImage ImageAt(RectTransform rect,Texture texture){
            var image=rect.gameObject.AddComponent<RawImage>();
            image.texture=texture;image.material=ink;image.raycastTarget=false;
            return image;
        }
        Text Label(RectTransform parent,bool end){
            var rect=Box(end?"Percent":"Section",parent,Width-24,Header);
            rect.anchoredPosition=new Vector2(12,0);
            var t=rect.gameObject.AddComponent<Text>();
            t.material=ink;t.font=font;t.fontSize=16;t.color=end?Road:White;
            t.alignment=end?TextAnchor.MiddleRight:TextAnchor.MiddleLeft;
            t.raycastTarget=t.supportRichText=false;
            return t;
        }
        RectTransform Marker(RectTransform parent,bool driver){
            float size=driver?21:11;
            var rect=Box(driver?"Driver":"Rival",parent,size,size);
            rect.anchorMin=rect.anchorMax=Vector2.zero;
            rect.pivot=new Vector2(.5f,.5f);
            ImageAt(rect,pins).uvRect=new Rect(driver?1f/3:0,0,1f/3,1);
            return rect;
        }
        static Texture2D NewTexture(string name,int width,int height){
            return new Texture2D(width,height,TextureFormat.RGBA32,false){
                name=name,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp
            };
        }
        static Texture2D Symbols(){
            // Both marker kinds share a texture and draw after the chart.
            var tex=NewTexture("R196 map symbols",96,32);
            var data=new Color32[96*32];
            for(int y=0;y<32;y++)for(int x=0;x<96;x++){
                float dx=Mathf.Abs((x%32)-15.5f),dy=y-15.5f;
                bool arrow=x>=32&&x<64;
                float edge=arrow?Mathf.Min((14-dy)*.48f-dx,dy+5+.52f*dx):14-Mathf.Sqrt(dx*dx+dy*dy);
                Color32 col=edge<1.9f?Rim:arrow?Gold:x>=64||edge<4.8f?White:Red;
                col.a=(byte)(255*Mathf.Clamp01(edge+.5f));
                data[y*96+x]=col;
            }
            tex.SetPixels32(data);tex.Apply(false,true);
            return tex;
        }

        void Mount(Camera camera,bool stereo){
            eye=camera;Stereo=stereo;
            canvas.renderMode=stereo?RenderMode.WorldSpace:RenderMode.ScreenSpaceCamera;
            canvas.worldCamera=eye;canvas.sortingOrder=31;
            if(stereo){
                root.pivot=new Vector2(.5f,.5f);
                root.sizeDelta=new Vector2(Width,Height+Header);
                root.localScale=Vector3.one*.0015f;
                card.anchorMin=card.anchorMax=card.pivot=Vector2.up;
                card.anchoredPosition=Vector2.zero;
                card.localScale=Vector3.one;
            }else{
                canvas.planeDistance=Mathf.Clamp(12,eye.nearClipPlane+.035f,eye.farClipPlane-.1f);
                card.anchorMin=card.anchorMax=card.pivot=Vector2.one;
                card.anchoredPosition=new Vector2(-22,-20);
            }
        }
        void Hide(){if(Showing)canvas.enabled=false;}
        void LateUpdate(){
            if(!race||!race.isActiveAndEnabled||!roster||!roster.CurrentCar||!view||!view.ActiveCamera||
                !R164Course.Ready||S.Blocked||R148Drive.Starting||race.Finished||Time.timeScale<=0||
                AudioListener.pause||(R196Practice.Active&&(!R196Practice.Ready||R196Practice.Completed))){
                Hide();return;
            }
            var k=Keyboard.current;
            if(!S.Consumes&&k!=null&&k.slashKey.wasPressedThisFrame)Visible=!Visible;
            if(!Visible){Hide();return;}
            var car=roster.CurrentCar.transform;
            bool stereo=view.XrActive||race.VRHUD;
            if(eye!=view.ActiveCamera||Stereo!=stereo)Mount(view.ActiveCamera,stereo);
            if(Stereo){
                // Match R164RaceHud's seat frame, not the tracked eye rotation.
                var seat=rig&&rig.PlayerTarget?rig.PlayerTarget:null;
                var pose=seat?seat:car;
                Vector3 origin=seat?seat.position:pose.position+pose.up*1.15f;
                Quaternion rotation=pose.rotation;
                if(R161Flight.Comfort>0){
                    Vector3 flat=Vector3.ProjectOnPlane(pose.forward,Vector3.up);
                    if(flat.sqrMagnitude>.0001f)
                        rotation=Quaternion.Slerp(rotation,Quaternion.LookRotation(flat),.86f*R161Flight.Comfort);
                }
                Vector3 delta=rotation*new Vector3(.655f,.323f,1.66f);
                root.SetPositionAndRotation(origin+delta,Quaternion.LookRotation(delta,rotation*Vector3.up));
                if((root.position-eye.transform.position).sqrMagnitude<1){Hide();return;}
            }else{
                float kScale=Mathf.Clamp(Mathf.Min(eye.pixelWidth/1536f,eye.pixelHeight/864f),.5f,2.5f);
                if(Mathf.Abs(card.localScale.x-kScale)>.0001f)card.localScale=Vector3.one*kScale;
            }
            int stage=R196Practice.Active?R196Practice.Stage:Mathf.Clamp(R164Course.PlayerStage,0,6);
            float start=R196Practice.Active?R196Practice.StartMetres:R164Course.Start(stage);
            float end=R196Practice.Active?R196Practice.EndMetres:Mathf.Min(R164Course.End(stage),R164Course.Finish);
            float at=R164Course.PlayerMetres;
            int chart=stage;
            Transform frame=null;
            // Zoom into the submerged split and the 23 m island lanes. Hysteresis
            // keeps the scale stable when reversing or recovering near either edge.
            if(stage==5){
                float extra=ChartId==OceanFork?30:0;
                if(at>=Fork-134-extra&&at<=Join+66+extra)chart=OceanFork;
            }else if(stage==6&&R161Flight.Current&&(frame=R161Flight.Current.Frame)){
                float z=frame.InverseTransformPoint(car.position).z;
                float extra=ChartId==IslandFork?15:0;
                if(z>=R161Isles.StartZ-55-extra&&z<=R161Isles.EndZ+30+extra)chart=IslandFork;
            }
            if(chart!=ChartId)Bake(chart,stage,start,end,frame);
            if(!Showing||Time.unscaledTime>=nextPin||R164Course.Relocated){
                nextPin=Time.unscaledTime+1f/24f;
                MarkCars(stage,car);
                int value=Mathf.RoundToInt(100*Mathf.Clamp01((at-start)/Mathf.Max(1,end-start)));
                if(value!=percent){percent=value;progress.text=value+"%";}
                if(R198Desert.Active&&R200Event.Circuit){
                    int lap=R200Event.LapNumber;
                    if(lapNumber!=lap){lapNumber=lap;title.text="赤湾环线  "+lap+" / "+R200Event.Laps;}
                }
            }
            if(!Showing)canvas.enabled=true;
        }
        static Vector2 Ground(Vector3 v)=>new Vector2(v.x,v.z);
        Vector2 Project(Vector3 world)=>Ground(world)*scale+offset-new Vector2(0,crop);
        void MarkCars(int stage,Transform car){
            Vector2 p=Project(car.position);
            float top=Height-2*crop;
            player.anchoredPosition=new Vector2(Mathf.Clamp(p.x,10,Width-10),Mathf.Clamp(p.y,10,top-10));
            Vector3 f=car.forward;
            player.localRotation=Quaternion.Euler(0,0,-Mathf.Atan2(f.x,f.z)*Mathf.Rad2Deg);
            if(ghost){
                bool present=R197Ghost.Enabled&&R197Ghost.HasGhost&&R197Ghost.GhostStage==stage;
                if(present){
                    var xy=Project(R197Ghost.Position);
                    present=xy.x>=5&&xy.x<=Width-5&&xy.y>=5&&xy.y<=top-5;
                    if(present)ghost.anchoredPosition=xy;
                }
                if(ghost.gameObject.activeSelf!=present)ghost.gameObject.SetActive(present);
            }
            var ai=R162Rivals.Current;
            bool sand=R199SandRace.Racing;
            int count=sand?R199SandRace.Cars-1:ai&&race.EventMode==0&&!R196Practice.Active?Mathf.Min(ai.Count,dots.Length):0;
            VisibleRivals=0;
            for(int i=0;i<dots.Length;i++){
                bool show=i<count&&(sand?!R199SandRace.Eliminated(i)&&R199SandRace.FinishTime(i)<0:ai.Stage(i)==stage&&ai.FinishTime(i)<0);
                if(show){
                    var world=sand?R199SandRace.WorldPosition(i):ai.WorldPosition(i);
                    var xy=Project(world);
                    show=world.sqrMagnitude>.01f&&xy.x>=5&&xy.x<=Width-5&&xy.y>=5&&xy.y<=top-5;
                    if(show){dots[i].anchoredPosition=xy;VisibleRivals++;}
                }
                if(dots[i].gameObject.activeSelf!=show)dots[i].gameObject.SetActive(show);
            }
        }

        // Reuse one texture and staging buffers. No frame-time route searches,
        // per-marker scene lookups, RenderTextures or retained maps after exit.
        void Bake(int chart,int stage,float start,float end,Transform frame){
            ChartId=chart;
            nextPin=0;percent=-1;
            string name=chart==OceanFork?"海底分流":chart==IslandFork?"浮岛岔路":R164Race.StageName(stage);
            lapNumber=-1;
            if(R198Desert.Active&&R200Event.Circuit)end=start+R200Circuit.Lap;
            title.text=R198Desert.Active?"绯红沙海":"0"+(stage+1)+"  /  "+name;
            if(chart==OceanFork){start=Fork-180;end=Join+120;}
            if(chart==IslandFork){start=R161Isles.StartZ-80;end=R161Isles.EndZ+60;}
            // Do not sample the first point on the far side of a portal.
            if(!R196Practice.Active&&chart==stage&&stage<6)end-=2;
            int n=Mathf.Clamp(Mathf.CeilToInt((end-start)/8),80,MaxSamples);
            int branches=stage==5?220:chart==IslandFork?120:0;
            Vector2 lo=new Vector2(float.MaxValue,float.MaxValue),hi=-lo;
            for(int i=0;i<=n;i++){
                float s=Mathf.Lerp(start,end,i/(float)n);
                Vector3 world=chart==IslandFork?frame.TransformPoint(R161Isles.Path(0,s)):R164Course.Point(s);
                line[i]=Ground(world);
                lo=Vector2.Min(lo,line[i]);hi=Vector2.Max(hi,line[i]);
            }
            if(branches>0)for(int i=0;i<=branches;i++){
                float t=i/(float)branches;
                if(chart==IslandFork){
                    float z=Mathf.Lerp(start,end,t);
                    right[i]=Ground(frame.TransformPoint(R161Isles.Path(1,z)));
                    left[i]=Ground(frame.TransformPoint(R161Isles.Path(-1,z)));
                    lo=Vector2.Min(lo,left[i]);hi=Vector2.Max(hi,left[i]);
                }else right[i]=Ground(R164Course.AltPoint(Mathf.Lerp(Fork,Join,t)));
                lo=Vector2.Min(lo,right[i]);hi=Vector2.Max(hi,right[i]);
            }
            Vector2 span=hi-lo;
            scale=Mathf.Min((Width-2*Pad)/Mathf.Max(1,span.x),(Height-2*Pad)/Mathf.Max(1,span.y));
            offset=(new Vector2(Width,Height)-(hi+lo)*scale)*.5f;
            // Remove empty rows on the long, nearly horizontal bridge and ocean.
            crop=Mathf.Floor(Mathf.Clamp((Height-span.y*scale-2*Pad)*.5f,0,(Height-84)*.5f));
            float h=Height-2*crop;
            card.sizeDelta=new Vector2(Width,h+Header);
            road.rectTransform.sizeDelta=new Vector2(Width,h);
            road.uvRect=new Rect(0,crop/Height,1,h/Height);
            for(int i=0;i<pixels.Length;i++)pixels[i]=Card;
            for(int pass=0;pass<2;pass++){
                bool outer=pass==0;
                float radius=outer?3.5f:1.85f;
                DrawPolyline(line,n,radius,outer?Rim:Road);
                if(branches>0){
                    DrawPolyline(right,branches,radius-.2f,outer?Rim:Spur);
                    if(chart==IslandFork)DrawPolyline(left,branches,radius-.2f,outer?Rim:Spur);
                }
            }
            StampDisc(line[0]*scale+offset,4,StartDot);
            StampDisc(line[n]*scale+offset,4,White);
            surface.SetPixels32(pixels);
            surface.Apply(false,false);
        }
        void DrawPolyline(Vector2[] points,int count,float radius,Color32 color){
            Vector2 a=points[0]*scale+offset;
            StampDisc(a,radius,color);
            for(int i=1;i<=count;i++){
                Vector2 b=points[i]*scale+offset;
                float d=Vector2.Distance(a,b);
                if(d<.55f&&i!=count)continue;
                int steps=Mathf.Max(1,Mathf.CeilToInt(d*1.35f));
                for(int j=1;j<=steps;j++)StampDisc(Vector2.Lerp(a,b,j/(float)steps),radius,color);
                a=b;
            }
        }
        void StampDisc(Vector2 c,float radius,Color32 color){
            int x0=Mathf.Max(0,Mathf.FloorToInt(c.x-radius));
            int x1=Mathf.Min(Width-1,Mathf.CeilToInt(c.x+radius));
            int y0=Mathf.Max(0,Mathf.FloorToInt(c.y-radius));
            int y1=Mathf.Min(Height-1,Mathf.CeilToInt(c.y+radius));
            for(int y=y0;y<=y1;y++){
                float dy=y+.5f-c.y;
                float rr=radius*radius-dy*dy;
                for(int x=x0;x<=x1;x++){
                    float dx=x+.5f-c.x;
                    if(dx*dx<=rr)pixels[y*Width+x]=color;
                }
            }
        }
        void OnDisable(){Hide();}
        void OnDestroy(){
            if(root)Destroy(root.gameObject);
            if(surface)Destroy(surface);
            if(pins)Destroy(pins);
            if(ink)Destroy(ink);
            if(font)Destroy(font);
        }
    }
}
