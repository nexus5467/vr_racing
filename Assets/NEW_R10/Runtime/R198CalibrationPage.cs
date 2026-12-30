// NEW R14.58. Keep the existing menu's single canvas, input focus and XR mounting.
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using D=VRRacing.Desktop.R198Devices;
using W=VRRacing.Desktop.R197Wheel;

namespace VRRacing.Desktop
{
    public sealed partial class R195Menu
    {
        bool first198,wasWheel198,wasKeys198,ready198;
        int returnFocus198;
        readonly Graphic[] bars198=new Graphic[4],tiles198=new Graphic[24];
        readonly Text[] values198=new Text[4],keys198=new Text[24],progress198=new Text[4];
        readonly int[] last198=new int[4];
        Text hat198;
        int lastHat198;
        ulong lit198;
        static readonly string[] channels198={"方向盘","油门","刹车","离合"};
        static readonly string[] steps198={"左转","右转","油门","刹车"};

        void OpenSetup198(bool initial){
            first198=initial;returnFocus198=focus;
            D.Begin();
            Switch(Page.Setup);
        }
        bool DeviceBack198(){
            if(page==Page.Calibration){
                D.Undo();notice=null;Switch(Page.Setup,2);return true;
            }
            if(page!=Page.Setup)return false;
            notice=null;
            if(first198)D.Later();
            Switch(first198?Page.Home:Page.Options,first198?0:returnFocus198);
            return true;
        }
        bool DeviceAction198(ActionId what,int delta){
            switch(what){
                case ActionId.Devices:OpenSetup198(false);return true;
                case ActionId.Device:
                    D.Edit.source=(D.Edit.source+delta+D.Sources.Length)%D.Sources.Length;
                    break;
                case ActionId.Assist:
                    D.Assist=(D.Assist+delta+D.Presets.Length)%D.Presets.Length;
                    break;
                case ActionId.Calibrate:
                    D.OpenCalibration();notice=null;Switch(Page.Calibration);return true;
                case ActionId.Angle:D.Angle(delta);break;
                case ActionId.Centre:Message(D.Centre());return true;
                case ActionId.Pedals:Message(D.Travel());return true;
                case ActionId.AutoRange:D.Defaults();Message("恢复默认校准，返回后保存生效");return true;
                case ActionId.DoneCal:
                    if(D.Capturing||D.Neutral){Message("请完成行程采集，或返回取消本次校准");return true;}
                    notice=null;Switch(Page.Setup,3);return true;
                case ActionId.SaveSetup:
                    if(!D.Commit()){Message("设备设置未能保存，请重试或返回");return true;}
                    Switch(first198?Page.Home:Page.Options,first198?0:returnFocus198);
                    Message("设备与驾驶辅助已保存");return true;
                default:return false;
            }
            notice=null;Paint();return true;
        }
        void DevicePage198(){
            D.Sample();
            bool cal=page==Page.Calibration;
            Head(cal?"CONTROLS    /    G923":"DRIVER    /    INPUT",cal?"方向盘校准":first198?"选择驾驶设备":"设备与驾驶辅助");
            wasKeys198=Keyboard.current!=null&&Keyboard.current.enabled;
            wasWheel198=W.Connected;ready198=D.Activated;
            string input=wasKeys198?"键盘已连接":"未检测到键盘";
            string wheel=!wasWheel198?"未连接":!D.Available?"轴信号不完整":ready198?"已连接":"请轻踩两只踏板";
            T(input+"      /      G923   "+wheel,764,148,760,60,25,ready198?Mint:Pale,true,R);
            if(cal){
                ButtonAt("转向总角度",ActionId.Angle,70,265,558,65,D.Edit.angle+"°",true);
                ButtonAt("记录中位与松踏板",ActionId.Centre,70,340,558,65);
                ButtonAt(D.Capturing?"结束采集":"采集方向与踏板行程",ActionId.Pedals,70,415,558,65);
                ButtonAt("恢复默认校准",ActionId.AutoRange,70,490,558,65);
                ButtonAt("确认并返回",ActionId.DoneCal,70,565,558,65);
                ButtonAt("放弃本次校准",ActionId.Back,70,640,558,65);
                string tip=D.Capturing?"方向左右打满，油门与刹车分别踩到底。":
                    D.Neutral?"已记中位。选择采集行程，左右打满并逐一踩到底。":
                    "方向回正，松开踏板记录中位。转角在驾驶时请求驱动应用。";
                T(tip,76,712,558,D.Capturing?45:82,21,Pale);
                if(D.Capturing)
                    for(int i=0;i<4;i++)progress198[i]=T(steps198[i],72+138*i,757,128,45,22,Steel,true,C);
            }else{
                ButtonAt("驾驶输入",ActionId.Device,70,265,558,70,D.Sources[D.Edit.source],true);
                ButtonAt("辅助预设",ActionId.Assist,70,347,558,70,D.Presets[D.Assist],true);
                ButtonAt("校准 G923",ActionId.Calibrate,70,429,558,70,D.Edit.angle+"°  /  "+(D.Edit.calibrated?"已校准":"默认"));
                ButtonAt(first198?"保存并进入主菜单":"保存设备设置",ActionId.SaveSetup,70,511,558,70);
                ButtonAt(first198?"稍后设置":"取消并返回",ActionId.Back,70,593,558,70);
                T(D.Edit.source==0?"自动识别可混用键盘与方向盘。":D.Edit.source==1?
                    "方向盘未激活或断开时自动切回键盘。":"方向盘可操作菜单，驾驶仅使用键盘。",
                    74,674,552,48,22,Mint,true);
                string hint=D.Assist==0?"当前为"+(R196Settings.Preset198==0?"自定义":D.Presets[R196Settings.Preset198])+"，保留现有转向、飞跃与视野设置。":D.Details[D.Assist];
                T(hint,74,722,552,72,21,Pale);
            }
            Q(666,265,864,531,Plate);
            T("实时输入",696,281,232,50,27,Chalk,true);
            T(!wasWheel198?"接入 G923 后自动检测":!ready198?"等待有效的踏板信号":"转角按所选范围预览",
              963,284,530,44,21,Pale,false,R);
            for(int i=0;i<4;i++){
                int y=344+i*51;
                T(channels198[i],698,y,105,44,22,Pale,true);
                Q(810,y+16,526,12,Line);
                if(i==0)Q(1072,y+4,2,36,Pale);
                bars198[i]=Q(810,y+16,1,12,i==2?Sand:Mint);
                values198[i]=T("",1353,y,138,44,24,Chalk,true,R);
                last198[i]=int.MinValue;
            }
            Q(698,561,795,1,Line);
            T("盘面按键",698,573,251,49,24,Chalk,true);
            hat198=T("",966,573,525,49,21,Pale,true,R);
            for(int i=0;i<keys198.Length;i++){
                int x=698+i%8*100,y=630+i/8*50;
                tiles198[i]=Q(x,y,92,42,Sub);
                keys198[i]=T("B"+i.ToString("00"),x,y,92,42,22,Steel,true,C,true);
            }
            lastHat198=-1;lit198=ulong.MaxValue;
            RefreshDevices198();
        }
        void TickDevices198(){
            if(page!=Page.Setup&&page!=Page.Calibration)return;
            bool running=D.Capturing||D.Neutral;
            D.Sample();
            if(running&&!D.Capturing&&!D.Neutral){Message("设备已断开，请重新记录中位");return;}
            if(wasWheel198!=W.Connected||ready198!=D.Activated||wasKeys198!=(Keyboard.current!=null&&Keyboard.current.enabled)){
                Paint();return;
            }
            RefreshDevices198();
        }
        // Only update changed values. No per-frame layout pass or string creation at rest.
        void RefreshDevices198(){
            var a=D.Edit;
            for(int i=0;i<4;i++){
                bool valid=i==0?D.Available:D.Activated&&(i!=3||D.HasClutch);
                float amount=i==0?a.Steer(D.SteerRaw):i==1?a.Gas(D.GasRaw):i==2?a.Brake(D.BrakeRaw):
                    Mathf.InverseLerp(1,-1,D.ClutchRaw);
                int value=valid?Mathf.RoundToInt(amount*(i==0?a.angle*.5f:100f)):int.MaxValue;
                if(last198[i]!=value){
                    last198[i]=value;
                    values198[i].text=!valid?"—":i==0?(value>0?"+":"")+value+"°":value+"%";
                    float extent=valid?amount*(i==0?263f:526f):0;
                    var bar=bars198[i].rectTransform;
                    bar.sizeDelta=new Vector2(Mathf.Abs(extent),12);
                    if(i==0)bar.anchoredPosition=new Vector2(1073+Mathf.Min(0,extent),-360);
                }
                if(D.Capturing&&progress198[i]){
                    bool reached=i==0?D.LeftReady:i==1?D.RightReady:i==2?D.GasReady:D.BrakeReady;
                    progress198[i].color=reached?Mint:Steel;
                }
            }
            ulong down=W.Held198;
            if(lit198!=down){
                for(int i=0;i<keys198.Length;i++){
                    bool active=(down&(1UL<<i))!=0;
                    Color fill=active?Mint:Sub;
                    if(tiles198[i] is R195Ink tile)tile.Shade(fill,fill);
                    else tiles198[i].color=fill;
                    keys198[i].color=active?Dark:wasWheel198?Pale:Steel;
                }
                lit198=down;
            }
            int dx=W.Horizontal,dy=W.Vertical,id=(dy+1)*3+dx+1;
            if(id!=lastHat198){
                lastHat198=id;
                hat198.text="十字键    "+(!W.Connected?"—":id==4?"中立":
                    (dy<0?"上":dy>0?"下":"")+(dx<0?"左":dx>0?"右":""));
            }
        }
    }
}
