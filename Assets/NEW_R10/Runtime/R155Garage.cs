using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;

namespace VRRacing.Desktop
{
    // Preview is deliberately separate from the per-car choices consumed at the grid.
    public sealed class R155Garage : MonoBehaviour
    {
        [System.Serializable] public struct Spec {
            public int paint,rim,finish,brake;
            public static Spec Factory(int i)=>new Spec{rim=i,brake=i==0||i==4?1:i==2||i==10?2:i==5?3:0};
            public override string ToString()=>$"{paint}/{rim}/{finish}/{brake}";
        }
        static readonly Spec[] saved=new Spec[12];
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetSession(){
            for(int i=0;i<saved.Length;i++)saved[i]=Spec.Factory(i);
            R154Rally.Restore(R156Profiles.Restore(saved));
        }
        internal static void SaveChoices()=>R156Profiles.Write(saved,R154Rally.Mode);
        public static Spec Get(int slot)=>saved[slot];
        public static bool Install(Transform car,int slot,System.Collections.Generic.List<Renderer> exterior){
            if(slot<0||slot>=12)return false;
            var paint=R155Paint.Fit(car,slot,false);
            if(paint)paint.Apply(saved[slot].paint);
            return R155Wheels.Fit(car,slot,exterior);
        }

        public readonly R155Wheels[] Axles=new R155Wheels[12];
        public readonly R155Paint[] Coats=new R155Paint[12];
        public int Active {get;private set;}=-1;
        public int Row {get;private set;}
        public Spec Preview {get;private set;}
        public bool InVR {get;private set;}
        R147Showroom hall;
        R147Signs signs;
        Transform eye;
        float next;
        bool stickReady;
        int angle;
        Vector3 from;
        Quaternion heading;
        float lens;
        static readonly string[][] options={R155Paint.Names,R155Wheels.Names,R155Wheels.Finishes,R155Wheels.Brakes};
        public void Setup(R147Showroom room,R147Signs labels){
            hall=room;eye=hall.Eye.transform;signs=labels;
            for(int i=0;i<12;i++){
                var t=room.Book.cars[i].root;
                Coats[i]=R155Paint.Fit(t,i,true);Axles[i]=R155Wheels.Fit(t,i,null);
                Apply(i,saved[i]);
                Debug.Log($"R155 stand {i} paint={Coats[i].Count} wheels={Axles[i]!=null} spec={saved[i]}");
            }
            R174Seam.Attach(room.Book.cars[0].root.GetChild(0).Find("Exhibit 0"));
            R174Detail.Display();
        }
        void Apply(int id,Spec s){
            if(Coats[id])Coats[id].Apply(s.paint);
            if(Axles[id])Axles[id].Apply(s.rim,s.finish,s.brake);
        }
        void LateUpdate(){
            if(Active>=0&&InVR&&panel){
                float d=(panel.position-eye.position).sqrMagnitude;
                if(d<1.15f*1.15f||d>2.8f*2.8f)PlaceInRoom();
            }
            if(!eye||Time.unscaledTime<next)return;
            next=Time.unscaledTime+.1f;
            R174Detail.Display();
        }
        public bool Begin(int id,bool xr){
            if(Active>=0||id<0||id>=12||!Axles[id]||!Coats[id]||hall.Loading)return false;
            InVR=xr;Active=id;Row=0;angle=0;Preview=saved[id];
            R174Detail.Pin(id);stickReady=false;
            from=eye.position;heading=eye.rotation;lens=hall.Eye.fieldOfView;
            signs.DesktopVisible(false);
            if(!panel||spatial!=xr)Build(xr);
            panel.gameObject.SetActive(true);
            if(xr)PlaceInRoom();else Inspect();
            PaintPanel();
            return true;
        }
        public void End(bool confirm){
            if(Active<0)return;
            if(confirm){
                var current=saved[Active];
                saved[Active]=Preview;
                if(current.paint!=Preview.paint||current.rim!=Preview.rim||
                   current.finish!=Preview.finish||current.brake!=Preview.brake||R156Profiles.WriteError)
                    SaveChoices();
            }
            else Apply(Active,saved[Active]);
            Debug.Log($"R155 {(confirm?"commit":"cancel")} {Active} {saved[Active]}");
            if(!InVR){
                eye.SetPositionAndRotation(from,heading);hall.Eye.fieldOfView=lens;
                signs.DesktopVisible(true);
            }
            if(panel)panel.gameObject.SetActive(false);
            Active=-1;InVR=false;
        }
        public void Step(int row,int amount,bool factory=false){
            if(Active<0)return;
            Row=(Row+row+4)%4;
            var s=Preview;
            int Wrap(int value,int n)=>(value+amount+n)%n;
            if(factory)s=Spec.Factory(Active);
            else if(amount!=0)switch(Row){
                case 0:s.paint=Wrap(s.paint,options[0].Length);break;
                case 1:s.rim=Wrap(s.rim,12);break;
                case 2:s.finish=Wrap(s.finish,4);break;
                case 3:s.brake=Wrap(s.brake,4);break;
            }
            Preview=s;Apply(Active,s);PaintPanel();
        }
        public void ChangeView(){
            if(InVR||Active<0)return;
            angle=(angle+1)%3;Inspect();
        }
        void Inspect(){
            var root=hall.Book.cars[Active].root;
            var hub=Axles[Active].Rim(0).transform.position;
            Vector3 pos,target;
            if(angle==1){
                pos=hub+root.TransformDirection(new Vector3(-1.44f,.21f,.36f));target=hub;
            }else{
                float s=angle==0?1:-1;
                pos=root.TransformPoint(-3.27f,1.16f,3.69f*s);
                target=root.TransformPoint(0,Active==11?.91f:.735f,.28f*s);
            }
            var view=Quaternion.LookRotation(target-pos,Vector3.up);
            float aspect=hall.Eye.aspect;
            float fov=(angle==1?43:49)*Mathf.Clamp(1.64f/aspect,1,1.34f);
            hall.Eye.fieldOfView=fov;
            float offset=Mathf.Atan(.29f*aspect*Mathf.Tan(fov*.5f*Mathf.Deg2Rad))*Mathf.Rad2Deg;
            eye.SetPositionAndRotation(pos,view*Quaternion.Euler(0,offset,0));
        }
        internal void PlaceInRoom(){
            // An offset, room-fixed board. Never move the tracked head to inspect a part.
            var yaw=Quaternion.Euler(0,eye.eulerAngles.y,0);
            var p=eye.position+yaw*new Vector3(.79f,-.108f,1.57f);
            panel.SetPositionAndRotation(p,Quaternion.LookRotation(p-eye.position,Vector3.up));
        }
        public static bool Shortcut(){
            var k=Keyboard.current;var p=Gamepad.current;
            return R197Wheel.Workshop||(k!=null&&k.fKey.wasPressedThisFrame)||(p!=null&&p.buttonWest.wasPressedThisFrame);
        }
        public void Control(Vector2 axis,bool accept,bool back,bool restore){
            if(Active<0)return;
            var k=Keyboard.current;var pad=Gamepad.current;
            if(!R195Session.Consumes){
                back|=R197Wheel.Back||R197Wheel.Menu;
                accept|=R197Wheel.Confirm;
                restore|=R197Wheel.Shift;
                if(R197Wheel.Next&&!InVR)ChangeView();
                if(R197Wheel.Map&&Active==R154Rally.Slot&&R154Rally.Current)R154Rally.Current.Cycle();
            }
            if(back||(k!=null&&k.escapeKey.wasPressedThisFrame)||(pad!=null&&pad.buttonEast.wasPressedThisFrame)){End(false);return;}
            if(accept||(k!=null&&(k.eKey.wasPressedThisFrame||k.enterKey.wasPressedThisFrame||k.numpadEnterKey.wasPressedThisFrame))||
               (pad!=null&&pad.buttonSouth.wasPressedThisFrame)){End(true);return;}
            if(restore||(k!=null&&k.rKey.wasPressedThisFrame)||(pad!=null&&pad.buttonNorth.wasPressedThisFrame)){Step(0,0,true);return;}
            if(!InVR&&((k!=null&&k.tabKey.wasPressedThisFrame)||(pad!=null&&pad.rightShoulder.wasPressedThisFrame)))ChangeView();
            int a=R195Session.Consumes?0:R197Wheel.Y,b=R195Session.Consumes?0:R197Wheel.X;
            if(k!=null){
                if(k.wKey.wasPressedThisFrame||k.upArrowKey.wasPressedThisFrame)a=-1;
                if(k.sKey.wasPressedThisFrame||k.downArrowKey.wasPressedThisFrame)a=1;
                if(k.aKey.wasPressedThisFrame||k.leftArrowKey.wasPressedThisFrame)b=-1;
                if(k.dKey.wasPressedThisFrame||k.rightArrowKey.wasPressedThisFrame)b=1;
            }
            if(pad!=null){
                if(pad.dpad.up.wasPressedThisFrame)a=-1;
                if(pad.dpad.down.wasPressedThisFrame)a=1;
                if(pad.dpad.left.wasPressedThisFrame)b=-1;
                if(pad.dpad.right.wasPressedThisFrame)b=1;
            }
            if(axis.sqrMagnitude<.09f)stickReady=true;
            if(stickReady&&axis.sqrMagnitude>.42f){
                stickReady=false;
                if(Mathf.Abs(axis.y)>Mathf.Abs(axis.x))a=axis.y>0?-1:1;
                else b=axis.x>0?1:-1;
            }
            if(a!=0||b!=0)Step(a,b);
        }

        // A single retained panel. Only changed options rebuild text or geometry.
        RectTransform panel;
        GameObject canvasRoot;
        Font font;
        Material letters;
        bool spatial;
        Text nameplate,code,hint,command,position;
        readonly Text[] captions=new Text[4],values=new Text[4];
        readonly Image[] cells=new Image[4],bars=new Image[4],chips=new Image[12];
        static readonly Color Mint=new Color32(122,240,204,255),Fog=new Color32(199,213,222,255);
        static readonly Color32[] PaintColors={new Color32(197,202,203,255),new Color32(43,108,242,255),new Color32(212,41,50,255),
            new Color32(10,126,85,255),new Color32(179,190,200,255),new Color32(249,135,29,255),new Color32(39,46,53,255),new Color32(149,69,205,255)};
        static readonly Color32[] BrakeColors={new Color32(233,57,43,255),new Color32(255,210,48,255),new Color32(42,113,234,255),new Color32(234,109,39,255)};
        static readonly Color32[] RimColors={new Color32(164,166,168,255),new Color32(225,230,236,255),new Color32(64,68,75,255),new Color32(191,124,74,255)};
        RectTransform Box(string n,float x,float y,float w,float h){
            var r=new GameObject(n,typeof(RectTransform)).GetComponent<RectTransform>();
            r.SetParent(panel,false);r.anchorMin=r.anchorMax=r.pivot=new Vector2(0,1);
            r.sizeDelta=new Vector2(w,h);r.anchoredPosition=new Vector2(x,-y);return r;
        }
        Image Fill(float x,float y,float w,float h,Color color){
            var g=Box("Surface",x,y,w,h).gameObject.AddComponent<Image>();g.raycastTarget=false;
            if(spatial)g.material=letters;
            g.color=color;return g;
        }
        Text Label(float x,float y,float w,float h,int pt,Color color,bool right=false){
            var g=Box("Label",x,y,w,h).gameObject.AddComponent<Text>();
            if(spatial)g.material=letters;g.font=font;g.fontSize=pt;g.color=color;g.raycastTarget=false;
            g.alignment=right?TextAnchor.MiddleRight:TextAnchor.MiddleLeft;
            g.horizontalOverflow=HorizontalWrapMode.Overflow;return g;
        }
        void Build(bool xr){
            if(canvasRoot)Destroy(canvasRoot);
            spatial=xr;
            if(!font)font=Font.CreateDynamicFontFromOSFont(new[]{"Microsoft YaHei UI","Microsoft YaHei","SimHei","Arial"},44);
            if(xr&&!letters)letters=new Material(Resources.Load<Shader>("R149Text"));
            var go=new GameObject("R155 workshop",typeof(RectTransform),typeof(Canvas));
            canvasRoot=go;panel=go.GetComponent<RectTransform>();panel.SetParent(transform,false);
            var c=go.GetComponent<Canvas>();c.worldCamera=hall.Eye;c.sortingOrder=28900;
            if(xr){
                c.renderMode=RenderMode.WorldSpace;
                panel.sizeDelta=new Vector2(460,548);panel.localScale=Vector3.one*.00176f;
            }else{
                c.renderMode=RenderMode.ScreenSpaceCamera;c.planeDistance=.51f;
                var scale=go.AddComponent<CanvasScaler>();scale.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scale.referenceResolution=new Vector2(1600,900);scale.matchWidthOrHeight=.36f;
                panel=Box("Workshop card",0,0,460,548);
                panel.anchorMin=panel.anchorMax=panel.pivot=new Vector2(1,.5f);panel.anchoredPosition=new Vector2(-42,0);
            }
            Fill(0,0,460,548,new Color32(8,18,27,242));Fill(0,0,460,4,Mint);
            code=Label(26,18,390,32,18,Mint);
            nameplate=Label(24,48,408,50,32,Color.white);nameplate.fontStyle=FontStyle.Bold;
            string[] terms={"车身漆色","轮毂造型","轮毂表面","刹车卡钳"};
            for(int i=0;i<4;i++){
                float y=116+i*64;
                cells[i]=Fill(20,y,420,58,Color.clear);
                bars[i]=Fill(20,y,4,58,Mint);
                var text=captions[i]=Label(38,y,136,58,22,Fog);text.text=terms[i];
                values[i]=Label(162,y,257,58,24,Color.white,true);
            }
            for(int i=0;i<12;i++)chips[i]=Fill(26+24*i,390,19,14,Fog);
            position=Label(326,374,105,42,20,Mint,true);
            Fill(24,426,412,1,new Color32(58,78,88,255));
            hint=Label(26,439,416,39,20,Fog);
            command=Label(26,482,420,46,21,Mint);
        }
        void PaintPanel(){
            nameplate.text=R147Showroom.Names[Active];
            code.text="外观改装     /     "+(Active+1).ToString("00")+"    "+R147Showroom.Types[Active];
            int pick=0;
            for(int i=0;i<4;i++){
                bool on=i==Row;
                int n=i==0?Preview.paint:i==1?Preview.rim:i==2?Preview.finish:Preview.brake;
                string v=options[i][n];
                values[i].text=on?"‹   "+v+"   ›":v;values[i].color=on?Mint:Color.white;
                captions[i].color=on?Mint:Fog;
                cells[i].color=on?new Color32(24,62,63,255):new Color32(22,34,45,255);
                bars[i].enabled=on;
                if(on)pick=n;
            }
            var count=options[Row].Length;
            for(int i=0;i<12;i++){
                var chip=chips[i];chip.enabled=i<count;
                if(i>=count)continue;
                chip.color=Row==0?PaintColors[i]:Row==3?BrakeColors[i]:Row==2?RimColors[i]:i==pick?Mint:new Color32(76,95,105,255);
                chip.rectTransform.sizeDelta=new Vector2(19,i==pick?22:10);
            }
            position.text=(pick+1).ToString("00")+"  /  "+count.ToString("00");
            hint.text=R197Wheel.Connected?"十字键上下选择，左右调整":InVR?"左摇杆 上下选项   左右切换":Gamepad.current!=null?"方向键选择     RB 看细节":"↑ ↓ 选项目    ← → 切换    Tab 看细节";
            command.text=R197Wheel.Connected?"盘面确认保存　返回撤销　加速键原厂":InVR?"A 确认    B 撤销    左 Y 原厂":Gamepad.current!=null?"A 确认     B 撤销     Y 原厂":"E 确认     Esc 撤销     R 原厂";
        }
        void OnDestroy(){
            if(letters)Destroy(letters);if(font)Destroy(font);
        }
    }
}
