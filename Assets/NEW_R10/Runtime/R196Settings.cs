// NEW R14.56. One transactional draft for the hall and race pause menus.
// Keyboard, cockpit and physics sample committed primitive values only.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using S=VRRacing.Desktop.R195Session;

namespace VRRacing.Desktop
{
    public static class R196Settings
    {
        static readonly string[] Titles={"画面显示","音频","驾驶辅助","键盘绑定"};
        static readonly string[][] Labels={
            new[]{"画质","帧率上限","显示模式","分辨率"},
            new[]{"总音量","车载音乐","环境声","驾驶音效"},
            new[]{"键盘转向","键盘回正","G923 死区","飞跃辅助","VR 弯道暗角"},
            new[]{"油门","刹车 / 倒车","向左转","向右转","手刹","加速"}
        };
        static readonly string[] Tiers={"节能","均衡","高","极致"};
        static readonly string[] Rides={"原始视角","减弱倾斜","连续桥面"};
        static readonly string[] Shades={"关闭","轻柔","标准","加强"};
        static readonly int[] Rates={0,90,120,144};
        static readonly Key[] Standard={Key.W,Key.S,Key.A,Key.D,Key.Space,Key.LeftShift};
        // Avoid vehicle switching, lights, radio, menu controls and modifier chords.
        static readonly Key[] Allowed={
            Key.A,Key.D,Key.G,Key.L,Key.Q,Key.S,Key.W,Key.X,Key.Y,Key.Z,
            Key.Space,Key.LeftShift,Key.RightShift,Key.Comma,Key.Period,Key.Slash,
            Key.Numpad0,Key.Numpad1,Key.Numpad2,Key.Numpad3,Key.Numpad4,
            Key.Numpad5,Key.Numpad6,Key.Numpad7,Key.Numpad8,Key.Numpad9
        };
        const string AudioPref="VRRacing.R09.", RidePref="VRRacing.R161.Ride";
        [Serializable]
        sealed class Data
        {
            public int version=1;
            public int pc=1,vr=1,hz,mode,width,height;
            public bool custom;
            public int master=100,music=51,ambience=43,fx=53;
            public int steer=100,centre=100,dead,ride=1,shade=2;
            public Key[] keys=(Key[])Standard.Clone();
            // NEW R14.58. A missing controller value means an existing pre-58 profile.
            public R198Devices.Profile controller;
            public string end="settings";
            public Data Copy(){
                var copy=(Data)MemberwiseClone();
                copy.keys=(Key[])keys.Clone();
                return copy;
            }
            public bool Valid(){
                if(version!=1||end!="settings"||(uint)pc>3||(uint)vr>2||Array.IndexOf(Rates,hz)<0||
                   (uint)mode>1||width<1||width>32768||height<1||height>32768||
                   (uint)master>100||(uint)music>100||(uint)ambience>100||(uint)fx>100||
                   steer<50||steer>150||centre<50||centre>150||(uint)dead>10||
                   (uint)ride>2||(uint)shade>3||keys==null||keys.Length!=Standard.Length)return false;
                for(int i=0;i<keys.Length;i++)
                    if(Array.IndexOf(Allowed,keys[i])<0||Array.IndexOf(keys,keys[i])!=i)return false;
                return true;
            }
        }

        static Data live=new Data(),draft,initial,priorDisplay;
        static string path;
        static bool loaded,xr;
        static int capture=-1,ignoreFrame,launchHz,loadedScene;
        static float deadline;
        static FullScreenMode priorMode;
        static int priorWidth,priorHeight;
        static readonly List<Vector2Int> sizes=new List<Vector2Int>();
        public static bool Capturing=>capture>=0;
        public static bool Confirming {get;private set;}
        public static float PendingSeconds=>Confirming?Mathf.Max(0,deadline-Time.realtimeSinceStartup):0;
        public static string Status {get;private set;}="";
        public static bool Saved {get;private set;}
        // Both wheel backends also run on unscaled time. A paused or showroom
        // frame must release the motor even if the player was steering at full lock.
        static int forceScene=-1;
        static bool showroom;
        internal static bool ReleaseWheel {
            get{
                if(S.Consumes||Time.timeScale<=0f||R148Drive.Starting||R198Devices.KeysOnly)return true;
                var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
                if(scene.handle!=forceScene){
                    forceScene=scene.handle;
                    showroom=scene.name=="NEW_R147_Showroom";
                }
                return showroom;
            }
        }
        public static Key Binding(int row)=>live.keys[row];
        public static string KeyLabel(int row)=>KeyName(live.keys[row]);
        internal static float SteerRate(bool returning)=>(returning?live.centre:live.steer)*.01f;
        internal static float Wheel(float value){
            if(live.dead==0)return value;
            float d=live.dead*.01f;
            return Mathf.Sign(value)*Mathf.InverseLerp(d,1,Mathf.Abs(value));
        }
        internal static float Shade=>live.shade==2?1f:live.shade==3?1.18f:live.shade==1?.65f:0f;
        internal static bool Active=>S.Enabled&&loaded;
        internal static int Quality(bool headset)=>headset?live.vr:live.pc;
        internal static int Ride=>live.ride;
        internal static int Cap=>launchHz>0?launchHz:live.hz;
        internal static void Mix(out float music,out float ambient,out float effects){
            music=live.music*.01f;ambient=live.ambience*.01f;effects=live.fx*.01f;
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset(){
            live=new Data();draft=initial=priorDisplay=null;overrideCap=false;
            loaded=xr=Confirming=Saved=false;capture=-1;
            launchHz=0;forceScene=-1;showroom=false;path=null;Status="";sizes.Clear();
        }
        static string FilePath(){
            var folder=S.Testing?S.TestDirectory:Path.Combine(Application.persistentDataPath,"Career");
            return string.IsNullOrWhiteSpace(folder)?null:Path.Combine(folder,"settings196.json");
        }
        static Data Read(string file){
            try{
                if(string.IsNullOrEmpty(file)||!File.Exists(file)||new FileInfo(file).Length>16384)return null;
                var a=JsonUtility.FromJson<Data>(File.ReadAllText(file,Encoding.UTF8));
                return a!=null&&a.Valid()?a:null;
            }catch(Exception){return null;}
        }
        static int Percent(string key,float fallback){
            float n=PlayerPrefs.GetFloat(AudioPref+key,fallback);
            if(float.IsNaN(n)||float.IsInfinity(n))n=fallback;
            return Mathf.RoundToInt(100*Mathf.Clamp01(n));
        }
        static void Legacy(Data a){
            if(S.Testing)return;
            a.pc=Mathf.Clamp(PlayerPrefs.GetInt(R160Quality.Key(false),a.pc),0,3);
            a.vr=Mathf.Clamp(PlayerPrefs.GetInt(R160Quality.Key(true),a.vr),0,2);
            a.ride=Mathf.Clamp(PlayerPrefs.GetInt(RidePref,a.ride),0,2);
            a.music=Percent("music",.51f);a.ambience=Percent("ambience",.43f);
            a.fx=Percent("accents",.53f);
        }
        static void Persist(){
            Saved=false;
            try{
                if(string.IsNullOrEmpty(path)||path!=FilePath()||!live.Valid())
                    throw new InvalidOperationException("Settings profile unavailable");
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                string tmp=path+".tmp";
                File.WriteAllText(tmp,JsonUtility.ToJson(live,true),new UTF8Encoding(false));
                if(File.Exists(path))File.Replace(tmp,path,Read(path)==null?null:path+".bak");
                else File.Move(tmp,path);
                if(!S.Testing){
                    PlayerPrefs.SetInt(R160Quality.Key(false),live.pc);
                    PlayerPrefs.SetInt(R160Quality.Key(true),live.vr);
                    PlayerPrefs.SetInt(RidePref,live.ride);
                    PlayerPrefs.SetFloat(AudioPref+"music",live.music*.01f);
                    PlayerPrefs.SetFloat(AudioPref+"ambience",live.ambience*.01f);
                    PlayerPrefs.SetFloat(AudioPref+"accents",live.fx*.01f);
                    PlayerPrefs.Save();
                }
                Saved=true;
            }catch(Exception e){
                Status="本次已应用，保存失败";
                Debug.LogWarning("R196 settings write "+e.GetType().Name);
            }
        }
        internal static R198Devices.Profile Controller198=>live.controller;
        internal static int Preset198{
            get{
                // Derive the label from live values, so changing one slider through
                // the detailed settings never leaves a misleading preset badge.
                var probe=live.Copy();
                for(int i=1;i<=4;i++){
                    SetController198(probe,live.controller,i);
                    if(live.steer==probe.steer&&live.centre==probe.centre&&live.dead==probe.dead&&
                       live.ride==probe.ride&&live.shade==probe.shade)return i;
                }
                return 0;
            }
        }
        static void SetController198(Data a,R198Devices.Profile device,int assist){
            a.controller=device;
            switch(assist){
                case 1:a.steer=80;a.centre=110;a.dead=3;a.ride=2;a.shade=2;break;
                case 2:a.steer=100;a.centre=100;a.dead=0;a.ride=1;a.shade=2;break;
                case 3:a.steer=85;a.centre=105;a.dead=2;a.ride=2;a.shade=3;break;
                case 4:a.steer=110;a.centre=105;a.dead=1;a.ride=1;a.shade=1;break;
            }
        }
        // Commit only this page. Unrelated unsaved screen or key edits stay in the draft.
        internal static bool CommitController198(R198Devices.Profile device,int assist){
            if(!Active||!device.Valid||Confirming||Capturing)return false;
            var previous=live;
            live=previous.Copy();
            SetController198(live,device,assist);
            Persist();
            if(!Saved){live=previous;return false;}
            if(draft!=null)SetController198(draft,device,assist);
            if(assist!=0&&R161Flight.Current)R161Flight.Current.Choose(Ride,false);
            Status="设备与驾驶辅助已保存";
            return true;
        }
        internal static void Shortcut(bool headset,int quality,int pace,int ride){
            if(!Active)return;
            Legacy(live);
            if(quality>=0){if(headset)live.vr=quality;else live.pc=quality;}
            if(pace>=0){launchHz=0;live.hz=pace;}
            if(ride>=0)live.ride=ride;
            Persist();
        }
        // Keep quick controls in sync with the persistent menu and F6.
        internal static void WheelShortcut197(R09Soundscape radio,int musicStep,int shadeStep){
            if(!Active||S.Consumes)return;
            Legacy(live);
            if(musicStep!=0){
                live.music=Volume(live.music,musicStep);
                if(radio)radio.Apply196();
                R164Race.Toast("音乐音量    "+live.music+"%");
            }
            if(shadeStep!=0){
                live.shade=Cycle(live.shade,shadeStep,4);
                R164Race.Toast("VR 暗角    "+Shades[live.shade]);
            }
            Persist();
        }
        static void CurrentDisplay(Data a){
            a.mode=Screen.fullScreen?1:0;
            a.width=Mathf.Max(1,Screen.width);
            a.height=Mathf.Max(1,Screen.height);
        }
        static void ListSizes(){
            sizes.Clear();
            var supported=Screen.resolutions;
            for(int i=0;i<supported.Length;i++){
                var item=new Vector2Int(supported[i].width,supported[i].height);
                if(item.x>=1024&&item.y>=640&&!sizes.Contains(item))sizes.Add(item);
            }
            var current=new Vector2Int(Screen.width,Screen.height);
            if(current.x>0&&current.y>0&&!sizes.Contains(current))sizes.Add(current);
            sizes.Sort((a,b)=>a.x!=b.x?a.x.CompareTo(b.x):a.y.CompareTo(b.y));
        }
        static void SetScreen(Data a){
            if(!S.Testing&&!Application.isEditor&&!XRSettings.isDeviceActive)
                Screen.SetResolution(a.width,a.height,a.mode==1?FullScreenMode.FullScreenWindow:FullScreenMode.Windowed);
        }
        public static void Reload(){Cancel();loaded=false;Load();}
        public static void Load(){
            if(!S.Enabled)return;
            string file=FilePath();
            int scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle;
            if(loaded&&path==file){
                if(scene!=loadedScene){
                    loadedScene=scene;
                    Legacy(live);
                    ApplyRuntime();
                }
                return;
            }
            loadedScene=scene;
            path=file;Status="";Saved=false;
            if(initial==null){initial=new Data();CurrentDisplay(initial);}
            Data a=Read(path);
            if(a==null&&path!=null){
                a=Read(path+".bak");
                if(a!=null)Status="已恢复设置备份";
            }
            live=a??initial.Copy();
            if(!live.controller.Valid)live.controller=default;
            Legacy(live);
            string[] args=Environment.GetCommandLineArgs();
            int i=Array.IndexOf(args,"-raceFps");
            if(i>=0&&i+1<args.Length&&int.TryParse(args[i+1],out int cap)&&Array.IndexOf(Rates,cap)>0)
                launchHz=cap;
            if(!S.Testing&&live.custom&&!XRSettings.isDeviceActive&&
               Array.IndexOf(args,"-screen-width")<0&&Array.IndexOf(args,"-screen-height")<0&&
               Array.IndexOf(args,"-screen-fullscreen")<0){
                ListSizes();
                if(sizes.Contains(new Vector2Int(live.width,live.height)))SetScreen(live);
                else{live.custom=false;CurrentDisplay(live);Status="显示器已更换，沿用当前分辨率";}
            }
            loaded=true;draft=live.Copy();priorDisplay=live.Copy();overrideCap=false;
            ApplyRuntime();
        }
        static void ApplyRuntime(){
            AudioListener.volume=live.master*.01f;
            var sound=UnityEngine.Object.FindObjectOfType<R09Soundscape>();
            if(sound)sound.Apply196();
            var quality=UnityEngine.Object.FindObjectOfType<R160Quality>();
            if(quality)quality.Apply196(Cap);
            else R160Quality.Preview196(Quality(XRSettings.isDeviceActive));
            if(R161Flight.Current)R161Flight.Current.Choose(Ride,false);
        }

        public static void Begin(bool headset){
            Load();
            if(Confirming)ConfirmDisplay(false);
            xr=headset||XRSettings.isDeviceActive;
            capture=-1;Status="";overrideCap=false;
            Legacy(live);
            draft=live.Copy();
            if(!xr){
                ListSizes();
                if(!S.Testing)CurrentDisplay(draft);
            }
            priorDisplay=draft.Copy();
        }
        // Keep audio, steering and bindings drafted when the headset changes.
        // Never carry an unconfirmed display mode into a different device.
        public static void Device(bool headset){
            bool next=headset||XRSettings.isDeviceActive;
            if(xr==next||draft==null)return;
            xr=next;capture=-1;
            if(Confirming)ConfirmDisplay(false);
            if(xr){
                draft.mode=live.mode;draft.width=live.width;draft.height=live.height;
                draft.custom=live.custom;
            }else{
                ListSizes();
                if(!S.Testing)CurrentDisplay(draft);
            }
            priorDisplay=draft.Copy();
            Status=xr?"已切换到头显设置":"已切换到桌面设置";
        }
        static string KeyName(Key key){
            switch(key){
                case Key.Space:return "空格";
                case Key.LeftShift:return "左 Shift";
                case Key.RightShift:return "右 Shift";
                case Key.Comma:return ",";
                case Key.Period:return ".";
                case Key.Slash:return "/";
                default:return key.ToString();
            }
        }
        public static string Title(int tab)=>Titles[tab];
        public static int Count(int tab)=>Labels[tab].Length;
        public static string Label(int tab,int row)=>Labels[tab][row];
        public static bool Locked(int tab,int row){
            if(tab==3)return xr||XRSettings.isDeviceActive||Keyboard.current==null;
            if(tab!=0||row==0)return false;
            return xr||XRSettings.isDeviceActive||(row==3&&sizes.Count<2);
        }
        public static string Value(int tab,int row){
            var a=draft??live;
            switch(tab){
                case 0:
                    if(row==0)return Tiers[xr?a.vr:a.pc];
                    if(xr)return "由头显管理";
                    if(row==1){
                        int cap=launchHz>0&&!overrideCap?launchHz:a.hz;
                        return cap==0?"系统":cap+" FPS";
                    }
                    if(row==2)return a.mode==1?"无边框全屏":"窗口";
                    return a.width+" × "+a.height;
                case 1:return (row==0?a.master:row==1?a.music:row==2?a.ambience:a.fx)+"%";
                case 2:
                    if(row==3)return Rides[a.ride];
                    if(row==4)return Shades[a.shade];
                    return (row==0?a.steer:row==1?a.centre:a.dead)+"%";
                default:return capture==row?"按下新键…":KeyName(a.keys[row]);
            }
        }
        public static string Hint(int tab,int row){
            if(tab==3){
                if(Locked(tab,row))return "请在桌面连接键盘后修改驾驶按键";
                if(Capturing)return "按下新键，重复键会交换。Esc 取消";
                return "确认改键，方向键始终可用。展厅行走保留 WASD";
            }
            if(tab==0){
                if(xr)return row==0?"VR 单独保存画质，双眼同步调整":"帧率与画面尺寸跟随头显";
                if(row==0)return "F7 切换画质，极致仅限桌面";
                if(row==1)return "比赛中生效。Ctrl + F7 切换，系统档沿用引擎设置";
                if(row==3&&Locked(tab,row))return "当前显示器仅提供这一种分辨率";
                return "应用后请在 12 秒内确认，否则自动还原显示";
            }
            if(tab==1){
                if(row==0)return "调节游戏的整体响度";
                if(row==1)return "调节车载音响音量，保留电源和曲目";
                if(row==2)return "调节沿途的城市、风声与海底氛围";
                return "调节引擎、换挡与驾驶提示音";
            }
            switch(row){
                case 0:return "调整键盘打方向和连续反打时的响应速度";
                case 1:return "松开方向键后自动回正的速度";
                case 2:return "过滤实体方向盘中心抖动，保留两端满舵";
                case 3:return "F10 快速切换。已进入跳台段时下次生效";
                default:return "仅调整头显过弯时的视野边缘遮罩，保留头部跟踪";
            }
        }
        static int Cycle(int n,int step,int count)=>(n+step+count)%count;
        static int Volume(int n,int step)=>Mathf.Clamp(((n+(step>0?0:4))/5+step)*5,0,100);
        static bool overrideCap;
        public static void Change(int tab,int row,int delta){
            if(Confirming||Capturing||Locked(tab,row))return;
            int d=delta<0?-1:1;
            var a=draft;
            Status="";
            switch(tab){
                case 0:
                    if(row==0){
                        if(xr)a.vr=Cycle(a.vr,d,3);
                        else a.pc=Cycle(a.pc,d,4);
                    }else if(row==1){
                        int rate=launchHz>0&&!overrideCap?launchHz:a.hz;
                        a.hz=Rates[Cycle(Array.IndexOf(Rates,rate),d,Rates.Length)];
                        overrideCap=true;
                    }else if(row==2)a.mode=1-a.mode;
                    else{
                        int slot=Mathf.Max(0,sizes.IndexOf(new Vector2Int(a.width,a.height)));
                        var size=sizes[Cycle(slot,d,sizes.Count)];
                        a.width=size.x;a.height=size.y;
                    }
                    break;
                case 1:
                    if(row==0)a.master=Volume(a.master,d);
                    if(row==1)a.music=Volume(a.music,d);
                    if(row==2)a.ambience=Volume(a.ambience,d);
                    if(row==3)a.fx=Volume(a.fx,d);
                    break;
                case 2:
                    if(row==0)a.steer=Mathf.Clamp(a.steer+d*5,50,150);
                    if(row==1)a.centre=Mathf.Clamp(a.centre+d*5,50,150);
                    if(row==2)a.dead=Mathf.Clamp(a.dead+d,0,10);
                    if(row==3)a.ride=Cycle(a.ride,d,3);
                    if(row==4)a.shade=Cycle(a.shade,d,4);
                    break;
                case 3:
                    capture=row;ignoreFrame=Time.frameCount;
                    break;
            }
        }
        public static bool PollKey(){
            if(!Capturing||Time.frameCount==ignoreFrame)return false;
            var kb=Keyboard.current;
            var pad=Gamepad.current;
            if(R197Wheel.Back||R197Wheel.Menu||kb==null||kb.escapeKey.wasPressedThisFrame||(pad!=null&&pad.buttonEast.wasPressedThisFrame)||
                XRSettings.isDeviceActive){
                capture=-1;Status="已取消改键";return true;
            }
            foreach(var item in kb.allKeys){
                if(item==null||!item.wasPressedThisFrame)continue;
                Key next=item.keyCode;
                if(Array.IndexOf(Allowed,next)<0){
                    Status="保留键，可用 Q、G、L、X、Y、Z 或小键盘";
                    return true;
                }
                int old=Array.IndexOf(draft.keys,next);
                if(old>=0)draft.keys[old]=draft.keys[capture];
                draft.keys[capture]=next;
                Status=old>=0&&old!=capture?"已交换按键，应用后生效":"应用后生效";
                capture=-1;return true;
            }
            return false;
        }
        public static void Defaults(int tab){
            if(Confirming||Capturing||(tab==3&&Locked(tab,0)))return;
            var a=draft;
            var b=initial;
            switch(tab){
                case 0:
                    if(xr)a.vr=b.vr;
                    else{
                        a.pc=b.pc;a.hz=b.hz;overrideCap=true;a.mode=b.mode;
                        if(sizes.Contains(new Vector2Int(b.width,b.height))){a.width=b.width;a.height=b.height;}
                    }
                    break;
                case 1:
                    a.master=b.master;a.music=b.music;a.ambience=b.ambience;a.fx=b.fx;break;
                case 2:
                    a.steer=b.steer;a.centre=b.centre;a.dead=b.dead;a.ride=b.ride;a.shade=b.shade;break;
                case 3:a.keys=(Key[])Standard.Clone();break;
            }
            Status="已重置本页，应用后生效";
        }
        static void Commit(bool display=false){
            if(overrideCap)launchHz=0;
            overrideCap=false;
            // An unrelated volume edit must not persist a temporary launch size.
            var previous=live;
            live=draft.Copy();
            if(!display){
                live.mode=previous.mode;live.width=previous.width;live.height=previous.height;
                live.custom=previous.custom;
            }
            ApplyRuntime();
            Status="设置已保存";Persist();
        }
        public static void Apply(){
            if(Capturing||Confirming||draft==null)return;
            if(!xr&&!XRSettings.isDeviceActive&&
               (draft.mode!=priorDisplay.mode||draft.width!=priorDisplay.width||draft.height!=priorDisplay.height)){
                priorWidth=Screen.width;priorHeight=Screen.height;priorMode=Screen.fullScreenMode;
                Confirming=true;deadline=Time.realtimeSinceStartup+12;
                draft.custom=true;
                SetScreen(draft);Status="保留当前显示设置？";
                return;
            }
            if(XRSettings.isDeviceActive&&!xr){
                draft.mode=live.mode;draft.width=live.width;draft.height=live.height;
            }
            Commit();
        }
        public static void ConfirmDisplay(bool keep){
            if(!Confirming)return;
            Confirming=false;
            keep&=PendingValid();
            if(!keep){
                if(!S.Testing&&!Application.isEditor&&!XRSettings.isDeviceActive)
                    Screen.SetResolution(priorWidth,priorHeight,priorMode);
                draft.mode=priorDisplay.mode;draft.width=priorDisplay.width;draft.height=priorDisplay.height;
                draft.custom=live.custom;
                Status="显示已还原，其他修改等待应用";
                return;
            }
            priorDisplay=draft.Copy();
            Commit(true);
        }
        static bool PendingValid()=>Time.realtimeSinceStartup<deadline&&!XRSettings.isDeviceActive;
        public static bool Tick(){
            if(!Confirming||PendingValid())return false;
            ConfirmDisplay(false);return true;
        }
        public static void Cancel(){
            if(Confirming)ConfirmDisplay(false);
            draft=live.Copy();capture=-1;overrideCap=false;Status="";
        }
    }
}
