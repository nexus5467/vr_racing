using UnityEngine;
using UnityEngine.UI;

namespace VRRacing.Desktop
{
    public sealed class R147Signs : MonoBehaviour
    {
        Canvas canvas;
        Font type;
        Material overGlass;
        Text heading,title,help,number,loadLabel,route,tip,phase;
        Image bar,curtain;
        GameObject hud;
        int last=-2;
        R173Gallery reflections;
        string lastStatus;
        bool vr,welcomed;
        R154Rally.Choice shownPod;
        static readonly Color Mint=new Color32(128,242,214,255);
        static readonly Color Slate=new Color32(8,18,27,225);
        static readonly Color Milk=new Color32(240,245,242,255);
        RectTransform Box(Transform p,string name,float x,float y,float w,float h,Vector2 anchor){
            var t=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
            t.SetParent(p,false);t.anchorMin=t.anchorMax=anchor;t.pivot=anchor;
            t.sizeDelta=new Vector2(w,h);t.anchoredPosition=new Vector2(x,y);return t;
        }
        Image Fill(RectTransform box,Color c){
            var v=box.gameObject.AddComponent<Image>();v.color=c;v.raycastTarget=false;return v;
        }
        Text Label(Transform p,string text,float x,float y,int w,int h,int size,Color color){
            var v=Box(p,"Label",x,y,w,h,Vector2.zero).gameObject.AddComponent<Text>();
            v.font=type;v.text=text;v.fontSize=size;v.color=color;v.raycastTarget=false;
            v.alignment=TextAnchor.MiddleLeft;v.horizontalOverflow=HorizontalWrapMode.Overflow;
            return v;
        }
        public void Setup(Camera camera){
            type=Font.CreateDynamicFontFromOSFont(new[]{"Microsoft YaHei UI","Microsoft YaHei","SimHei","Arial"},28);
            var root=new GameObject("Dock signage",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler));
            root.transform.SetParent(transform,false);
            canvas=root.GetComponent<Canvas>();
            canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=.56f;
            var scaler=canvas.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution=new Vector2(1600,900);scaler.matchWidthOrHeight=0;
            var group=Box(root.transform,"Walk",0,0,1600,900,Vector2.zero);hud=group.gameObject;
            var card=Box(group,"Current",45,48,498,118,Vector2.zero);
            Fill(card,Slate);Fill(Box(card,"Rule",0,0,4,118,Vector2.zero),Mint);
            heading=Label(card,"",25,70,435,32,18,Mint);
            title=Label(card,"",23,14,450,55,35,Milk);title.fontStyle=FontStyle.Bold;
            var guide=Box(group,"Commands",558,48,997,69,Vector2.zero);
            Fill(guide,Slate);help=Label(guide,"",24,10,952,49,22,Milk);
            number=Label(group,"",580,119,530,38,19,Mint);
            var mask=Box(root.transform,"Board",0,0,0,0,Vector2.zero);
            mask.anchorMax=Vector2.one;mask.offsetMin=mask.offsetMax=Vector2.zero;
            curtain=Fill(mask,Color.black);
            var prompt=Box(mask,"Loading",0,0,960,338,Vector2.one*.5f);
            Fill(prompt,Slate);
            Fill(Box(prompt,"Rule",0,0,5,338,Vector2.zero),Mint);
            route=Label(prompt,"",55,244,854,54,24,Mint);
            loadLabel=Label(prompt,"",53,155,847,86,48,Milk);
            loadLabel.fontStyle=FontStyle.Bold;
            phase=Label(prompt,"",515,169,386,65,24,Mint);phase.alignment=TextAnchor.MiddleRight;
            tip=Label(prompt,"",55,30,850,66,23,Milk);
            Fill(Box(prompt,"Track",55,123,846,4,Vector2.zero),new Color32(65,101,116,160));
            bar=Fill(Box(prompt,"Time",55,123,1,4,Vector2.zero),Mint);
            // Cockpit pillars sit in front of this screen-space camera plane.
            var shader=Resources.Load<Shader>("R149Text");
            if(shader){
                overGlass=new Material(shader);
                foreach(var label in mask.GetComponentsInChildren<Graphic>(true))label.material=overGlass;
            }
            mask.gameObject.SetActive(false);
        }
        public void DesktopVisible(bool visible){
            canvas.gameObject.SetActive(visible);
            if(visible){last=-2;hud.SetActive(true);curtain.gameObject.SetActive(false);}
        }
        public void Look(int id,bool xr,bool unlocked){
            string status=null;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            if(id==0&&!xr){
                if(!reflections)reflections=GetComponent<R173Gallery>();
                if(reflections)status=reflections.Status;
            }
#endif
            if(id==last&&vr==xr&&unlocked==welcomed&&shownPod==R154Rally.Mode&&status==lastStatus)return;
            lastStatus=status;
            shownPod=R154Rally.Mode;
            welcomed=unlocked;
            last=id;vr=xr;
            bool near=id>=0;
            title.text=near?R147Showroom.Names[id]:"港湾车展";
            heading.text=near?((id+1).ToString("D2")+"  /  12     "+R147Showroom.Types[id]+(unlocked?"    ·    已解锁":"")):"VR RACING    /    12 辆展车";
            number.text=near?(xr?"按 A 进入驾驶位":"车载音响   /   上车后按 F5 打开"):"";
            if(status!=null)number.text=status;
            if(id==R154Rally.Slot&&R154Rally.Current)number.text="辅助灯架   "+R154Rally.Label+"      K / 手柄 Y  切换";
            if(R156Profiles.WriteError)number.text="存档写入失败，当前选择仅本次有效";
            help.text=xr?"左摇杆  行走       A  上车":near?
                "F / 手柄 X 改装    E / A 上车    WASD 行走    鼠标环顾    Tab 菜单    Esc 释放鼠标":
                "WASD 行走    鼠标环顾    靠近按 E 上车    Enter 直达 812    Tab 菜单    Esc 释放鼠标";
            var t=hud.GetComponent<RectTransform>();
            t.localScale=Vector3.one*(xr?.58f:1);
            t.anchoredPosition=xr?new Vector2(335,220):Vector2.zero;
        }
        int shownLoad192=-1;
        float shownProgress192;
        public void Board(int id,float time,float progress){
            hud.SetActive(false);curtain.gameObject.SetActive(time>0);
            if(time<=0){
                if(shownLoad192!=id)loadLabel.text="正在上车   /   "+R147Showroom.Names[id];
                shownLoad192=id;shownProgress192=0;return;
            }
            float fade=Mathf.SmoothStep(0,1,time/.46f);
            curtain.color=new Color(.008f,.019f,.032f,fade);
            loadLabel.transform.parent.gameObject.SetActive(time>.4f);
            float target=Mathf.Clamp01(progress/.9f);
            shownProgress192=target>=.998f?1f:Mathf.MoveTowards(shownProgress192,target,2.8f*Mathf.Min(Time.unscaledDeltaTime,.05f));
            int state=target>=.998f?2:target>.46f?1:0;
            int key=100+id*3+state;
            if(shownLoad192!=key){
                shownLoad192=key;
                route.text="VR RACING     /     "+R195Menu.RouteTitle;
                loadLabel.text=R147Showroom.Names[id];
                tip.text=R195Menu.Tip;
                phase.text=state==2?"进入赛道":state==1?"载入场景":"准备车辆";
            }
            var rt=bar.rectTransform;
            float length=Mathf.Round(846*shownProgress192);
            if(Mathf.Abs(rt.sizeDelta.x-length)>.5f)rt.sizeDelta=new Vector2(length,4);
        }
        void OnDestroy(){if(type)Destroy(type);if(overGlass)Destroy(overGlass);}
    }
}
