// NEW R14.7. Desktop in-car stereo. The music transport lives in R09Soundscape.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace VRRacing.Desktop
{
    [DefaultExecutionOrder(2080), DisallowMultipleComponent]
    public sealed class R147Panel : MonoBehaviour
    {
        public Canvas Display { get; private set; }
        public bool Visible => Display && Display.gameObject.activeInHierarchy;
        public Vector2 ControlCenter(int index)
        {
            if (!Visible || !expanded || index < 0 || index >= buttons.Length) return new Vector2(-1,-1);
            var t=buttons[index].rectTransform;
            return RectTransformUtility.WorldToScreenPoint(UICamera,t.TransformPoint(t.rect.center));
        }
        Camera UICamera => Display.renderMode == RenderMode.ScreenSpaceOverlay ? null : Display.worldCamera;

        R09Soundscape radio;
        XrViewDirector view;
        PlayerVehicleSwitcher driver;
        readonly List<Object> transient=new List<Object>();
        readonly Image[] buttons=new Image[5], glyphs=new Image[4], bars=new Image[5];
        readonly Text[] captions=new Text[4];
        readonly Sprite[] sleeves=new Sprite[4];
        readonly Color32[] accents={new Color32(99,229,203,255),new Color32(255,161,115,255),
                                    new Color32(247,209,94,255),new Color32(116,194,255,255)};
        static readonly Color Ink=new Color32(9,19,28,255), White=new Color32(244,249,251,255),
            Muted=new Color32(167,187,202,255), Line=new Color32(60,77,93,255);
        Font font;
        Sprite radius;
        RectTransform frame,full,info;
        CanvasGroup fade;
        Image cover,fill,edge,marker,lamp;
        Text heading,genre,times,counter,brand,help;
        int revision, down=-1, hover=-1, track=-1, prevSec=-2, prevDuration=-2;
        float until,openedAt,lookup;
        bool expanded,wasOn,wasAuto,ownsCursor,hadCursor,zh,ready;
        bool bootPending;
        CursorLockMode oldLock;
        Vector2 pressedAt;
        Rect oldArea;

        void Start()=>FindRadio();
        void FindRadio()
        {
            view=FindObjectOfType<XrViewDirector>();
            driver=FindObjectOfType<PlayerVehicleSwitcher>();
            radio=FindObjectOfType<R09Soundscape>();
            if(radio){revision=radio.Revision;ready=true;}
        }
        static bool Editing()
        {
            var selected=EventSystem.current ? EventSystem.current.currentSelectedGameObject : null;
            return selected && (selected.GetComponent<InputField>() || selected.GetComponent("TMP_InputField"));
        }
        void TakeCursor()
        {
            if(ownsCursor)return;
            oldLock=Cursor.lockState;
            hadCursor=Cursor.visible;
            ownsCursor=true;
            Cursor.lockState=CursorLockMode.None;
            Cursor.visible=true;
        }
        void ReleaseCursor()
        {
            down=hover=-1;
            if(!ownsCursor)return;
            ownsCursor=false;
            Cursor.visible=hadCursor;
            Cursor.lockState=oldLock;
        }
        void Dismiss()
        {
            if(radio && radio.PanelOpen){radio.TogglePanel();revision=radio.Revision;}
            until=0;
            if(Visible)Display.gameObject.SetActive(false);
            ReleaseCursor();
        }
        void OnDisable()=>Dismiss();
        void OnApplicationFocus(bool focused){if(!focused&&!Application.isBatchMode)Dismiss();}
        void OnDestroy()
        {
            if(Display)Destroy(Display.gameObject);
            for(int j=transient.Count-1;j>=0;--j)if(transient[j])Destroy(transient[j]);
            transient.Clear();
        }
        void LateUpdate()
        {
            if(R195Session.Consumes)return;
            float now=Time.unscaledTime;
            if(!radio||!view||!driver)
            {
                if(Visible||ownsCursor)Dismiss();
                if(now>=lookup){lookup=now+1;FindRadio();}
                return;
            }
            if(!ready){revision=radio.Revision;ready=true;}
            // A rising supply announces the selected track once. The compact
            // display never takes the pointer or opens the full control panel.
            if(R148Drive.RadioLevel<.85f)
            {
                bootPending=true;
                if(Visible||radio.PanelOpen||ownsCursor)Dismiss();
                expanded=false;
                revision=radio.Revision;
                return;
            }
            if(!radio.isActiveAndEnabled || !driver.CurrentCar || view.XrActive || !view.DesktopCockpit
                || (!Application.isBatchMode&&!Application.isFocused))
            {
                if(Visible||radio.PanelOpen||ownsCursor)Dismiss();
                revision=radio.Revision;
                return;
            }
            if(bootPending)
            {
                bootPending=false;
                if(!radio.PanelOpen){openedAt=now;until=now+3.45f;}
            }
            var key=Keyboard.current;
            if(key!=null && (key.f5Key.wasPressedThisFrame || (radio.PanelOpen && key.escapeKey.wasPressedThisFrame))
                && !key.altKey.isPressed && !key.ctrlKey.isPressed && !Editing())
                radio.TogglePanel();
            bool open=radio.PanelOpen;
            if(revision!=radio.Revision)
            {
                revision=radio.Revision;
                if(!open&&!expanded){openedAt=now;until=now+3.45f;}
            }
            if(!open && (expanded||now>=until))
            {
                if(Visible)Display.gameObject.SetActive(false);
                if(ownsCursor)ReleaseCursor();
                expanded=false;until=0;
                return;
            }
            if(!Display)Create();
            bool reset=!Visible||expanded!=open;
            if(reset)
            {
                down=hover=-1;
                expanded=open;openedAt=now;
                if(open){TakeCursor();until=0;}
                Display.gameObject.SetActive(true);
            }
            Rect safe=Screen.safeArea;
            if(safe.width<=0||safe.height<=0)safe=new Rect(0,0,Screen.width,Screen.height);
            if(reset||safe!=oldArea){Layout(safe);oldArea=safe;}
            fade.alpha=open?1:Mathf.SmoothStep(0,1,Mathf.Min((now-openedAt+.035f)*8,(until-now)*3));
            if(open && Mouse.current!=null)
            {
                var mouse=Mouse.current;
                var point=mouse.position.ReadValue();
                hover=-1;
                for(int j=0;j<buttons.Length;j++)
                    if(RectTransformUtility.RectangleContainsScreenPoint(buttons[j].rectTransform,point,UICamera))
                    {hover=j;break;}
                if(mouse.leftButton.wasPressedThisFrame){pressedAt=point;down=Editing()?-1:hover;}
                if(down>=0&&(point-pressedAt).sqrMagnitude>900*frame.localScale.x*frame.localScale.x)down=-1;
                if(mouse.leftButton.wasReleasedThisFrame)
                {
                    if(down>=0&&hover==down&&!Editing())
                    {
                        switch(down)
                        {
                            case 0:radio.PreviousTrack();break;
                            case 1:radio.TogglePower();break;
                            case 2:radio.NextTrack();break;
                            case 3:radio.ToggleAuto();break;
                            case 4:Dismiss();expanded=false;return;
                        }
                        revision=radio.Revision;
                    }
                    down=-1;
                }
            }
            Paint(now,reset);
        }

        void Paint(float now,bool force)
        {
            int song=Mathf.Clamp(radio.DisplayTrack,0,3);
            bool on=radio.MusicOn,automatic=radio.Auto;
            Color tint=on?accents[song]:Muted;
            if(force||heading.text!=radio.TrackTitle||song!=track||on!=wasOn||automatic!=wasAuto)
            {
                track=song;wasOn=on;wasAuto=automatic;
                prevSec=-2;
                if(!sleeves[song])sleeves[song]=Artwork(song);
                cover.sprite=sleeves[song];
                cover.color=on?Color.white:new Color(.53f,.53f,.53f);
                heading.text=radio.TrackTitle;
                heading.color=on?White:Muted;
                genre.text=on?radio.TrackStyle:(zh?"音响已关闭":"POWER OFF");
                genre.color=tint;
                fill.color=marker.color=tint;
                lamp.color=automatic?tint:Line;
                counter.text=(radio.DisplayTrack+1).ToString("00")+"  /  "+radio.TrackCount.ToString("00");
                captions[1].text=zh?(on?"已开启":"已关闭"):(on?"ON":"OFF");
                for(int i=0;i<bars.Length;i++)bars[i].color=tint;
            }
            int sec=Mathf.Max(0,Mathf.FloorToInt(radio.TrackSeconds));
            int total=Mathf.Max(0,Mathf.FloorToInt(radio.TrackDuration));
            if(prevSec!=sec||prevDuration!=total)
            {
                prevSec=sec;prevDuration=total;
                times.text=total>0?Clock(sec)+"  /  "+Clock(total):(zh?"随赛道变化":"ADAPTIVE");
            }
            float length=270*Mathf.Clamp01(radio.Progress);
            fill.rectTransform.sizeDelta=new Vector2(length,3);
            marker.rectTransform.anchoredPosition=new Vector2(length,-1.5f);
            if(!expanded)return;
            for(int j=0;j<bars.Length;j++)
                bars[j].rectTransform.sizeDelta=new Vector2(2.5f,on?5+10*(.5f+.5f*Mathf.Sin(now*7.7f+j*1.79f)):3);
            for(int i=0;i<buttons.Length;i++)
            {
                bool strong=i==1&&on;
                bool active=i==3&&automatic;
                Color bg=strong?tint:active?Color.Lerp(Ink,tint,.18f):
                    i==4?new Color(.13f,.17f,.22f):new Color(.14f,.185f,.23f);
                if(hover==i)bg=Color.Lerp(bg,down==i?Color.black:Color.white,.19f);
                buttons[i].color=bg;
                if(i<4)glyphs[i].color=captions[i].color=strong?Ink:active?tint:White;
            }
        }
        static string Clock(int s)=>(s/60).ToString("0")+":"+(s%60).ToString("00");

        static RectTransform Node(Transform parent,string name,float x,float y,float w,float h)
        {
            var r=(RectTransform)new GameObject(name,typeof(RectTransform)).transform;
            r.SetParent(parent,false);
            r.anchorMin=r.anchorMax=r.pivot=Vector2.up;
            r.anchoredPosition=new Vector2(x,-y);
            r.sizeDelta=new Vector2(w,h);
            return r;
        }
        Image Tile(Transform parent,string name,float x,float y,float w,float h,Color color,Sprite sprite=null)
        {
            var t=Node(parent,name,x,y,w,h);
            var img=t.gameObject.AddComponent<Image>();
            img.raycastTarget=false;
            img.sprite=sprite;
            img.color=color;
            if(sprite==radius&&radius)img.type=Image.Type.Sliced;
            return img;
        }
        Text Label(Transform parent,string name,string text,int size,float x,float y,float w,float h,Color col,
                   bool bold=false,TextAnchor align=TextAnchor.MiddleLeft)
        {
            var t=Node(parent,name,x,y,w*2,h*2);
            t.localScale=Vector3.one*.5f;
            var label=t.gameObject.AddComponent<Text>();
            label.raycastTarget=false;
            label.font=font;
            label.fontSize=size*2;
            label.text=text;
            label.color=col;
            label.fontStyle=bold?FontStyle.Bold:FontStyle.Normal;
            label.alignment=align;
            label.horizontalOverflow=HorizontalWrapMode.Overflow;
            label.verticalOverflow=VerticalWrapMode.Overflow;
            return label;
        }

        RectTransform shadow,face,rail;
        void Create()
        {
            var canvas=new GameObject("NEW R14.7 / In-car audio",typeof(RectTransform),typeof(Canvas));
            canvas.transform.SetParent(transform,false);
            Display=canvas.GetComponent<Canvas>();
            Display.renderMode=RenderMode.ScreenSpaceOverlay;
            Display.sortingOrder=310;
            fade=canvas.AddComponent<CanvasGroup>();
            canvas.AddComponent<GraphicRaycaster>();
            font=Font.CreateDynamicFontFromOSFont(new[]{"Microsoft YaHei UI","Microsoft YaHei","Noto Sans CJK SC","Arial"},24);
            if(font)transient.Add(font);else font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            zh=font&&font.HasCharacter('音');
            radius=Icon(-1);
            frame=Node(canvas.transform,"Receiver",0,0,420,222);
            frame.anchorMin=frame.anchorMax=frame.pivot=Vector2.right;
            shadow=Tile(frame,"Shadow",-3,4,426,226,new Color(0,0,0,.32f),radius).rectTransform;
            edge=Tile(frame,"Bezel",0,0,420,222,new Color(.28f,.35f,.41f,.95f),radius);
            face=Tile(frame,"Graphite",1,1,418,220,new Color(.049f,.078f,.108f,.98f),radius).rectTransform;
            full=Node(frame,"Transport",0,0,420,222);
            for(int j=0;j<5;j++)
            {
                bars[j]=Tile(full,"Level",19+j*4.4f,24,2.5f,6,White);
                bars[j].rectTransform.pivot=new Vector2(0,.5f);
            }
            brand=Label(full,"Radio",zh?"车载音响":"DRIVE AUDIO",16,49,10,142,27,White,true);
            counter=Label(full,"Channel","",13,203,11,119,26,Muted,false,TextAnchor.MiddleRight);
            help=Label(full,"Shortcut","F5",13,326,11,36,26,Muted,true,TextAnchor.MiddleCenter);
            buttons[4]=Tile(full,"Close",370,9,32,30,Line,radius);
            Tile(buttons[4].transform,"Cross",7,6,18,18,White,Icon(4));
            info=Node(frame,"Track",18,47,385,96);
            cover=Tile(frame,"Artwork",18,47,96,96,White);
            heading=Label(info,"Title","",25,0,0,270,36,White,true);
            genre=Label(info,"Genre","",14,0,40,119,24,Muted,true);
            times=Label(info,"Position","",14,0,40,270,24,Muted,false,TextAnchor.MiddleRight);
            rail=Tile(info,"Progress",0,77,270,3,Line).rectTransform;
            fill=Tile(rail,"Elapsed",0,0,0,3,White);
            marker=Tile(rail,"Playhead",0,0,7,7,White,radius);
            marker.rectTransform.pivot=new Vector2(.5f,.5f);
            string[] labels=zh?new[]{"上一首","","下一首","自动"}:new[]{"PREV","","NEXT","AUTO"};
            for(int i=0;i<4;i++)
            {
                var b=buttons[i]=Tile(full,"Key "+i,18+i*98.5f,158,90.5f,46,Line,radius);
                glyphs[i]=Tile(b.transform,"Symbol",12,13,20,20,White,Icon(i));
                captions[i]=Label(b.transform,"Caption",labels[i],14,36,9,50,28,White,true,TextAnchor.MiddleCenter);
            }
            lamp=Tile(buttons[3].transform,"Mode",74,6,6,6,Line,radius);
        }
        void Layout(Rect safe)
        {
            float w=expanded?420:336,h=expanded?222:104;
            float scale=Mathf.Clamp(Mathf.Min(safe.height/800,safe.width/1280),.88f,2.25f);
            scale=Mathf.Min(scale,Mathf.Min((safe.width-16)/w,(safe.height-16)/h));
            scale=Mathf.Max(.05f,scale);
            float margin=Mathf.Min(20*scale,(safe.width-w*scale)*.45f);
            frame.anchoredPosition=new Vector2(safe.xMax-Screen.width-margin,safe.yMin+margin);
            frame.sizeDelta=edge.rectTransform.sizeDelta=new Vector2(w,h);
            frame.localScale=Vector3.one*scale;
            face.sizeDelta=new Vector2(w-2,h-2);
            shadow.sizeDelta=new Vector2(w+6,h+4);
            full.gameObject.SetActive(expanded);
            edge.raycastTarget=expanded;
            fade.blocksRaycasts=expanded;
            cover.rectTransform.anchoredPosition=expanded?new Vector2(18,-47):new Vector2(12,-12);
            cover.rectTransform.sizeDelta=Vector2.one*(expanded?96:80);
            info.anchoredPosition=expanded?new Vector2(132,-50):new Vector2(102,-10);
            info.localScale=Vector3.one*(expanded?1:.82f);
            rail.sizeDelta=new Vector2(270,3);
        }
        Sprite Picture(int n,Color32[] pixels,float border)
        {
            var tex=new Texture2D(n,n,TextureFormat.RGBA32,false){filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
            tex.SetPixels32(pixels);
            tex.Apply(false,true);
            var icon=Sprite.Create(tex,new Rect(0,0,n,n),new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect,Vector4.one*border);
            transient.Add(tex); transient.Add(icon);
            return icon;
        }
        static float Rounded(float x,float y,float half,float radius)
        {
            float a=Mathf.Max(Mathf.Abs(x)-half+radius,0),b=Mathf.Max(Mathf.Abs(y)-half+radius,0);
            return Mathf.Clamp01(.5f+radius-Mathf.Sqrt(a*a+b*b));
        }
        Sprite Icon(int id)
        {
            const int n=48;
            var pixels=new Color32[n*n];
            for(int p=0;p<pixels.Length;p++)
            {
                float x=p%n-23.5f,y=p/n-23.5f,a=Mathf.Abs(x),b=Mathf.Abs(y),r=Mathf.Sqrt(x*x+y*y);
                bool active=false;
                if(id==0||id==2)
                {
                    if(id==0)x=-x;
                    active=(x>=-16&&x<11&&b<(11-x)*.62f)||(x>12&&x<17&&b<16);
                }
                else if(id==1)active=(r>=14&&r<=19&&(y<8||a>7))||(a<2.6f&&y>1&&y<22);
                else if(id==3)active=(r>13&&r<17&&(a>6||x*y<0))||(b>8&&b<22&&a<9&&x*y>0&&a<9-Mathf.Abs(b-15)*1.15f);
                else if(id==4)active=Mathf.Abs(a-b)<3.2f&&a+b<32;
                float alpha=id<0?Rounded(x,y,24,12):active?1:0;
                pixels[p]=new Color(1,1,1,alpha);
            }
            return Picture(n,pixels,id<0?12:0);
        }
        Sprite Artwork(int id)
        {
            // Four small record sleeves drawn locally, with their own skyline,
            // sun, atmospheric layers and winding road. Cached as each track plays.
            const int n=176;
            Color tint=accents[id];
            Color top=id==1?new Color(.23f,.08f,.34f):id==2?new Color(.07f,.18f,.18f):new Color(.042f,.143f,.285f);
            var pixels=new Color32[n*n];
            float sx=id%2==0?.70f:.33f;
            for(int j=0;j<n;j++)
            {
                float x=(j+.5f)/n,dx=x-sx;
                float far=.50f+.086f*Mathf.Sin(x*8+id*3)+.029f*Mathf.Sin(x*24+id)+.012f*Mathf.Cos(x*57);
                float near=.37f+.052f*Mathf.Sin(x*12+1+id)+.025f*Mathf.Cos(x*31+2);
                for(int k=0;k<n;k++)
                {
                    float y=(k+.5f)/n;
                    float r=dx*dx+(y-.675f)*(y-.675f);
                    Color col=Color.Lerp(tint,top,Mathf.SmoothStep(0,1,(y-.39f)*1.73f));
                    if(r<.023f)col=Color.Lerp(new Color(1,.91f,.70f),Color.white,y);
                    if(y<far)col=Color.Lerp(top,tint,.47f);
                    if(y<near)col=Color.Lerp(top,tint,.21f);
                    float t=Mathf.Clamp01(1-y/.405f);
                    if(y<.405f)
                    {
                        float mid=.54f+.085f*Mathf.Sin(t*6+id)*(.46f+t);
                        float width=.01f+.29f*t*t;
                        float road=Mathf.Abs(x-mid);
                        if(road<width)col=Ink;
                        if(Mathf.Abs(road-width)<.005f+.01f*t)col=tint;
                        if(road<.004f+.006f*t&&Mathf.Repeat(Mathf.Sqrt(t)*7,1)<.46f)col=White;
                    }
                    col.a=Rounded(j-87.5f,k-87.5f,88,16);
                    pixels[k*n+j]=col;
                }
            }
            return Picture(n,pixels,0);
        }
    }
}
