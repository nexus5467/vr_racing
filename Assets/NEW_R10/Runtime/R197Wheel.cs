using System;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using S=VRRacing.Desktop.R195Session;

namespace VRRacing.Desktop
{
    // NEW R14.57. The PS/PC reference in main bcffc112 uses zero-based physical
    // button numbers. Tuanjie HID calls them trigger, button2, button3, ...
    // Keep a single mapping across menus, entering the cockpit and race controls.
    public static class R197Wheel
    {
        public const int Count=16;
        const int MaxButtons=64;
        static readonly int[] Factory={0,2,9,5,4,1,11,8,2,3,6,10,20,19,21,22};
        static readonly string[] Labels={
            "确认 / 入库","返回","打开菜单","上一辆 / 上一曲","下一辆 / 下一曲","改装 / 视角","视角回中","小地图",
            "手刹","加速","备用手刹","雨刮","音乐音量减","音乐音量加","电台电源","防晕暗角"
        };
        static readonly string[] Hints={
            "选择高亮选项、上车和确认入座。冲线后可辅助入库。",
            "取消或退回上一级。仅此键可与驾驶手刹共用。",
            "展厅呼出菜单，比赛中暂停或返回。",
            "选车时看上一辆，驾驶时切换到上一曲。",
            "选车时看下一辆，驾驶时切换到下一曲。",
            "靠近展车打开改装，驾驶中切换桌面视角。",
            "重新定位菜单或座舱。请先坐稳，面向正前方。",
            "驾驶时显示或收起路线地图。",
            "握住起漂，松开手刹后平稳反打。可与返回键共用。",
            "按住请求加速，受当前车辆能力限制。",
            "第二个手刹键，便于双手握住轮圈时操作。",
            "切换自动、关闭、间歇、常速和高速。",
            "车载音乐音量每次降低一档。",
            "车载音乐音量每次提高一档。",
            "打开或关闭电台，保留当前曲目。",
            "循环切换头显弯道暗角强度，十字键上下也可调整。"
        };
        [Serializable] sealed class Bindings {
            public int version;
            public int[] keys;
            public string end;
        }
        static readonly int[] live=(int[])Factory.Clone(),draft=(int[])Factory.Clone();
        static readonly ButtonControl[] buttons=new ButtonControl[MaxButtons];
        static Joystick device;
        static AxisControl steer;
        static Vector2Control hat;
        static bool loaded,dirty=true,centered,pedals,rangeWarning,driverWarning,restored;
        static int sampled=-1,dx,dy,turn,hatX,hatY,capture=-1,ignoreFrame=-1,lastRace=-1;
        static float deadline,nextScan;
        static ulong held,pressed,blockedUntilRelease;
        static string path,note="";
        // NEW R14.58. Read the existing scan and edge cache for the calibration overlay.
        internal static Joystick Device198{get{Scan();return device;}}
        internal static ulong Held198{get{Sample();return held|pressed;}}
        public static bool Connected{get{Scan();return device!=null;}}
        public static bool Capturing=>capture>=0;
        public static bool Confirm=>Down(0);
        public static bool Back=>Down(1);
        public static bool Menu=>Down(2);
        public static bool Prev=>Down(3);
        public static bool Next=>Down(4);
        public static bool Workshop=>Down(5);
        public static bool Recenter=>Down(6);
        public static bool Map=>Down(7);
        public static bool Shift=>Down(9);
        public static bool Wiper=>Down(11);
        public static bool ConfirmHeld=>Held(0);
        public static bool BackHeld=>Held(1);
        internal static int Horizontal{get{Sample();return hatX;}}
        internal static int Vertical{get{Sample();return hatY;}}
        public static int X{get{Sample();return dx;}}
        public static int Y{get{Sample();return dy;}}
        public static int Turn{get{Sample();return turn;}}
        public static int Binding(int row)=>(uint)row<Count?live[row]:-1;
        public static string Label(int row)=>(uint)row<Count?Labels[row]:"";
        public static string Hint(int row)=>(uint)row<Count?Hints[row]:"";
        public static string Value(int row)=>(uint)row>=Count?"":capture==row?"请按下新键":"B"+draft[row].ToString("00");
        public static string Status {
            get {
                if(Capturing)return "按下盘面按键，Esc 或等待 12 秒取消";
                if(note.Length>0)return note;
                if(!Connected)return "未检测到 G923，可查看默认映射";
                if(driverWarning)return "力反馈不可用，请检查 G HUB";
                if(rangeWarning)return "请检查 G HUB 转向角设置";
                return pedals?"G923 已连接，十字键导航":"G923 已连接，请回正并松开踏板";
            }
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset(){
            InputSystem.onDeviceChange-=Changed;
            device=null;hat=null;steer=null;path=null;note="";
            Array.Clear(buttons,0,buttons.Length);
            Array.Copy(Factory,live,Count);Array.Copy(Factory,draft,Count);
            dirty=true;loaded=centered=pedals=rangeWarning=driverWarning=restored=false;
            deadline=nextScan=hintTime=0;sampled=lastRace=capture=ignoreFrame=-1;
            dx=dy=turn=hatX=hatY=0;held=pressed=blockedUntilRelease=0;
        }
        static string FilePath(){
            string dir=S.Testing?S.TestDirectory:Path.Combine(Application.persistentDataPath,"Career");
            return string.IsNullOrWhiteSpace(dir)?null:Path.Combine(dir,"g923-v1.json");
        }
        static bool Valid(int[] keys){
            if(keys==null||keys.Length!=Count)return false;
            for(int i=0;i<Count;i++){
                if((uint)keys[i]>=MaxButtons)return false;
                for(int j=0;j<i;j++)if(keys[j]==keys[i]&&!(j==1&&i==8))return false;
            }
            return true;
        }
        static int[] Read(string file){
            try{
                if(!File.Exists(file)||new FileInfo(file).Length>4096)return null;
                var data=JsonUtility.FromJson<Bindings>(File.ReadAllText(file,Encoding.UTF8));
                return data!=null&&data.version==1&&data.end=="g923"&&Valid(data.keys)?data.keys:null;
            }catch(Exception){return null;}
        }
        public static void Load(){
            if(!S.Enabled)return;
            string file=FilePath();
            if(loaded&&path==file)return;
            path=file;note="";capture=-1;
            int[] keys=path==null?null:Read(path);
            restored=keys==null&&path!=null&&File.Exists(path+".bak");
            if(restored){
                keys=Read(path+".bak");
                note=keys!=null?"已从备份恢复按键":"按键存档无效，使用默认值";
            }
            Array.Copy(keys??Factory,live,Count);Array.Copy(live,draft,Count);
            if(!loaded)InputSystem.onDeviceChange+=Changed;
            loaded=dirty=true;
            Scan();
        }
        public static void Reload(){loaded=false;InputSystem.onDeviceChange-=Changed;Load();}
        public static void Begin(){Load();capture=-1;note="";Array.Copy(live,draft,Count);}
        public static void Cancel(){capture=-1;note="";Array.Copy(live,draft,Count);}
        public static void Defaults(){capture=-1;Array.Copy(Factory,draft,Count);note="已重置盘面，应用后生效";}
        public static bool Apply(){
            if(Capturing||!Valid(draft)||!S.Enabled)return false;
            try{
                if(path==null||path!=FilePath())throw new InvalidOperationException("Wheel profile unavailable");
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                string tmp=path+".tmp";
                var data=new Bindings{version=1,keys=draft,end="g923"};
                File.WriteAllText(tmp,JsonUtility.ToJson(data,true),new UTF8Encoding(false));
                if(File.Exists(path))File.Replace(tmp,path,restored||Read(path)==null?null:path+".bak");
                else File.Move(tmp,path);
                Array.Copy(draft,live,Count);
                restored=false;note="盘面按键已保存";
                if(!File.Exists(path+".bak"))File.Copy(path,path+".bak");
                return true;
            }catch(Exception e){
                note="方向盘按键保存失败";
                Debug.LogWarning("R197 wheel save "+e.GetType().Name);
                return false;
            }
        }
        static void Changed(InputDevice item,InputDeviceChange change){
            if(!(item is Joystick))return;
            dirty=true;sampled=-1;
            if(item!=device||change==InputDeviceChange.UsageChanged||change==InputDeviceChange.ConfigurationChanged)return;
            capture=-1;centered=pedals=false;held=pressed=blockedUntilRelease=0;
            dx=dy=turn=hatX=hatY=0;
            device=null;R198Devices.Lost203();
        }
        internal static bool IsG923(Joystick candidate){
            if(candidate==null||!candidate.added||!candidate.enabled)return false;
            var product=candidate.description.product;
            if(!string.IsNullOrEmpty(product))return product.IndexOf("G923",StringComparison.OrdinalIgnoreCase)>=0;
            var label=candidate.displayName;
            return !string.IsNullOrEmpty(label)&&label.IndexOf("G923",StringComparison.OrdinalIgnoreCase)>=0;
        }
        static void Scan(){
            if(!loaded||!S.Enabled)return;
            if(!dirty&&device!=null&&device.added&&device.enabled)return;
            if(!dirty&&device==null&&Time.unscaledTime<nextScan)return;
            Joystick found=null;
            foreach(var item in InputSystem.devices)if(item is Joystick j&&IsG923(j)){found=j;break;}
            dirty=false;nextScan=Time.unscaledTime+1;
            if(found==device)return;
            device=found;
            Array.Clear(buttons,0,buttons.Length);hat=null;steer=null;
            held=pressed=blockedUntilRelease=0;dx=dy=turn=hatX=hatY=0;centered=pedals=false;
            sampled=-1;rangeWarning=false;note="";
            if(device==null)return;
            var controls=device.allControls;
            bool hasZero=false,hasOne=false;
            for(int i=0;i<controls.Count;i++){
                var c=controls[i];
                if(c.parent!=device)continue;
                if(c is Vector2Control v&&(c.name=="hat"||c.name=="dpad"))hat=v;
                if(c is AxisControl a&&c.name=="x")steer=a;
                if(!(c is ButtonControl))continue;
                hasZero|=c.name=="button0";
                hasOne|=c.name=="button1";
            }
            if(steer==null&&device.stick!=null)steer=device.stick.x;
            if(hat==null)hat=device.hatswitch;
            for(int i=0;i<controls.Count;i++){
                if(!(controls[i] is ButtonControl b)||b.parent!=device)continue;
                int physical;
                if(b.name=="trigger")physical=0;
                else if(b.name.StartsWith("button",StringComparison.OrdinalIgnoreCase)&&
                        int.TryParse(b.name.Substring(6),out int suffix))
                    physical=suffix-(!hasZero&&!(hasOne&&device.trigger!=null&&device.trigger.name=="trigger")?1:0);
                else continue;
                if((uint)physical<MaxButtons)buttons[physical]=b;
            }
            // A held switch at plug-in must not act as a confirmation.
            for(int i=0;i<MaxButtons;i++)if(buttons[i]!=null&&buttons[i].isPressed)held|=1UL<<i;
            blockedUntilRelease=held;
            ReadHat(out hatX,out hatY);
            Debug.Log("R197 G923 attached, hat="+(hat!=null)+" steering="+(steer!=null)+" firstButton="+(buttons[0]?.name??"missing"));
        }
        static void ReadHat(out int x,out int y){
            var v=hat!=null?hat.ReadValue():Vector2.zero;
            x=v.x>.45f?1:v.x<-.45f?-1:0;
            y=v.y>.45f?-1:v.y<-.45f?1:0;
        }
        static void Sample(){
            Scan();
            if(sampled==Time.frameCount)return;
            sampled=Time.frameCount;
            dx=dy=turn=0;pressed=0;
            if(!loaded||!S.Enabled||device==null)return;
            ulong now=0;
            for(int i=0;i<MaxButtons;i++){
                ButtonControl b=buttons[i];
                if(b==null)continue;
                ulong bit=1UL<<i;
                if(b.isPressed)now|=bit;
                else if(b.wasPressedThisFrame&&(held&bit)==0)pressed|=bit;
            }
            pressed|=now&~held;held=now;
            // Back shares a physical button with the handbrake. Do not
            // convert a menu hold into a drift when the clock resumes.
            blockedUntilRelease&=now;
            if(S.Consumes||Time.timeScale<=0)blockedUntilRelease|=now;
            ReadHat(out int x,out int y);
            if(x!=hatX)dx=x;
            if(y!=hatY)dy=y;
            if(dy!=0)dx=0;
            hatX=x;hatY=y;
            // 360 degree lock. Arm near 12 o'clock and step once beyond 35 degrees.
            if(steer!=null){
                float v=steer.ReadValue();
                if(Mathf.Abs(v)<.085f)centered=true;
                if(centered&&Mathf.Abs(v)>.195f){turn=v>0?1:-1;centered=false;}
            }
        }
        static bool Down(int row){
            Sample();
            return !Capturing&&loaded&&S.Enabled&&device!=null&&(pressed&(1UL<<live[row]))!=0;
        }
        static bool Held(int row){
            Sample();
            return !Capturing&&loaded&&S.Enabled&&device!=null&&(held&(1UL<<live[row]))!=0;
        }
        internal static bool Drive(Joystick wheel,int row){
            if(!loaded||!S.Enabled||S.Consumes||Time.timeScale<=0||wheel==null)return false;
            Scan();
            // Physics may tick several times between UI updates. Read the actual
            // live control for driving, not this frame's one-shot menu cache.
            var b=buttons[live[row]];
            return device==wheel&&!Capturing&&b!=null&&b.isPressed&&
                (blockedUntilRelease&(1UL<<live[row]))==0;
        }
        internal static void Pedals(Joystick wheel,bool active){
            if(device==wheel)pedals=active;
        }
        internal static void Sdk(bool active){driverWarning=!active;}
        internal static void Range(bool active){rangeWarning=!active;}
        public static void Capture(int row){
            if((uint)row>=Count)return;
            if(!Connected){note="未检测到 G923，请连接后再试";return;}
            capture=row;note="";deadline=Time.realtimeSinceStartup+12;ignoreFrame=Time.frameCount;
        }
        public static bool Poll(){
            if(!Capturing||ignoreFrame==Time.frameCount)return false;
            var kb=Keyboard.current;
            var pad=Gamepad.current;
            if(!Connected||Time.realtimeSinceStartup>=deadline||(kb!=null&&kb.escapeKey.wasPressedThisFrame)||
                (pad!=null&&pad.buttonEast.wasPressedThisFrame)){
                capture=-1;note="已取消改键";return true;
            }
            Sample();
            if(pressed==0)return false;
            int code=0;
            while((pressed&(1UL<<code))==0)code++;
            int row=capture;capture=-1;
            int prev=draft[row];bool exchanged=false;
            for(int i=0;i<Count;i++)if(i!=row&&draft[i]==code&&!(row==1&&i==8)&&!(row==8&&i==1)){
                draft[i]=prev;exchanged=true;
            }
            draft[row]=code;
            // If the old control was shared by Back and Handbrake and a
            // third assignment is exchanged, carry both together.
            if(!Valid(draft)){
                int shared=row==1?8:1;
                if(row==1||row==8)draft[shared]=code;
            }
            if(!Valid(draft)){Array.Copy(live,draft,Count);note="按键冲突，请重试";return true;}
            note=exchanged?"已交换按键，应用后生效":"应用后生效";
            return true;
        }
        public static void TickRace(R09Soundscape radio){
            if(lastRace==Time.frameCount||R198Devices.KeysOnly||S.Consumes||Time.timeScale<=0||!Connected||R148Drive.Starting||
                AudioListener.pause||R196Practice.Completed)return;
            lastRace=Time.frameCount;
            if(Map)R196Map.Visible=!R196Map.Visible;
            if(Wiper){
                R170Glass.Mode=(R170Glass.Mode+1)%5;
                R164Race.Toast("雨刮    "+wipeModes[R170Glass.Mode]);
            }
            if(radio){
                if(Prev||X<0)radio.PreviousTrack();
                else if(Next||X>0)radio.NextTrack();
                if(Down(14))radio.TogglePower();
                if(Prev||Next||X!=0||Down(14))R164Race.Toast(radio.MusicOn?radio.TrackTitle:"音响关闭");
            }
            int volume=Down(12)?-1:Down(13)?1:0;
            int shade=Down(15)?1:-Y;
            if(volume!=0||shade!=0)R196Settings.WheelShortcut197(radio,volume,shade);
            if(!pedals&&Time.unscaledTime>=hintTime){
                hintTime=Time.unscaledTime+10;
                R164Race.Toast("G923    请回正方向盘并松开两只踏板");
            }
        }
        static readonly string[] wipeModes={"自动","关闭","间歇","常速","高速"};
        static float hintTime;
    }
}
