// NEW R14.58. Controller calibration belongs to the existing settings profile.
// Only this menu samples HID controls for preview. Driving reads committed values.
using System;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using S=VRRacing.Desktop.R195Session;
using K=VRRacing.Desktop.R196Settings;
using W=VRRacing.Desktop.R197Wheel;

namespace VRRacing.Desktop
{
    internal static class R198Devices
    {
        // Struct so the settings draft, the calibration subpage, and the active
        // race cannot share mutable calibration state.
        [Serializable] internal struct Profile
        {
            public int version,source,angle;
            public bool calibrated;
            public float centre,left,right,gasRest,gasEnd,brakeRest,brakeEnd;

            internal bool Valid=>version==1&&(uint)source<3&&Array.IndexOf(Angles,angle)>=0&&
                Mathf.Abs(centre)<=.20f&&left>=-1f&&left<=-.65f&&right>=.65f&&right<=1f&&
                GoodPedal(gasRest,gasEnd)&&GoodPedal(brakeRest,brakeEnd);
            static bool GoodPedal(float rest,float end)=>Mathf.Abs(rest)>=.5f&&
                Mathf.Abs(rest)<=1f&&Mathf.Abs(end)<=1f&&Mathf.Abs(end-rest)>=.35f;
            internal float Steer(float raw)=>raw<centre?-Mathf.InverseLerp(centre,left,raw):Mathf.InverseLerp(centre,right,raw);
            internal float Gas(float raw)=>Mathf.InverseLerp(gasRest,gasEnd,raw);
            internal float Brake(float raw)=>Mathf.InverseLerp(brakeRest,brakeEnd,raw);
        }

        static readonly int[] Angles={360,540,720,900};
        internal static readonly string[] Sources={"自动识别","G923 优先","只用键盘"};
        internal static readonly string[] Presets={"保留当前","新手","标准","VR 舒适","运动"};
        internal static readonly string[] Details={
            "沿用设置中心的转向、回正、飞跃与视野参数。",
            "转向放缓，松键快速回正。浮岛使用连续桥面。",
            "转向与回正均为 100%，飞跃时减弱倾斜。",
            "减缓转向，加强弯道暗角，浮岛使用连续桥面。",
            "转向更直接，飞跃时减弱倾斜，弯道暗角轻柔。"
        };
        internal static Profile Factory=>new Profile{version=1,angle=360,left=-1,right=1,
            gasRest=1,gasEnd=-1,brakeRest=1,brakeEnd=-1};
        static bool postponed;
        static Profile before,scan;
        static Joystick bound;
        static AxisControl steering,gas,brake,clutch;
        internal static Profile Edit;
        internal static int Assist;
        internal static bool Capturing,Neutral;
        internal static bool Complete=>K.Active&&K.Controller198.version==1;
        internal static bool First=>!postponed&&!Complete&&(!S.Testing||
            (!string.IsNullOrEmpty(S.TestDirectory)&&Path.GetFileName(S.TestDirectory).StartsWith("Profile_Setup",StringComparison.Ordinal)));
        internal static bool KeysOnly=>Complete&&K.Controller198.source==2;
        internal static bool Calibrated=>Complete&&K.Controller198.calibrated;
        internal static Profile Saved=>K.Controller198;
        internal static int RangeOr(int fallback)=>Complete&&!KeysOnly&&W.Connected?Saved.angle:fallback;
        internal static DriverInputRouter.SourceMode Source(DriverInputRouter.SourceMode fallback)=>
            Complete?(DriverInputRouter.SourceMode)Saved.source:fallback;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset(){
            postponed=Capturing=Neutral=Activated=false;bound=null;steering=gas=brake=clutch=null;
        }
        internal static void Load(){K.Load();Sample();}
        internal static void Begin(){
            Edit=Complete?Saved:Factory;
            Assist=0;Capturing=Neutral=false;Sample();
        }
        internal static void Later(){postponed=true;Capturing=Neutral=false;}
        internal static bool Commit(){
            if(Capturing||!Edit.Valid)return false;
            return K.CommitController198(Edit,Assist);
        }
        internal static void OpenCalibration(){before=Edit;Capturing=Neutral=false;}
        internal static void Undo(){Edit=before;Capturing=Neutral=false;}
        internal static void Defaults(){
            int source=Edit.source;Edit=Factory;Edit.source=source;Capturing=Neutral=false;
        }
        internal static void Angle(int step){
            Edit.angle=Angles[(Array.IndexOf(Angles,Edit.angle)+step+Angles.Length)%Angles.Length];
        }

        internal static float SteerRaw,GasRaw,BrakeRaw,ClutchRaw;
        internal static bool Available=>bound!=null&&steering!=null&&gas!=null&&brake!=null;
        internal static bool HasClutch=>clutch!=null;
        internal static bool Activated{get;private set;}
        internal static bool HasCentre=>Neutral;
        internal static bool LeftReady=>scan.left<=-.65f;
        internal static bool RightReady=>scan.right>=.65f;
        internal static bool GasReady=>Mathf.Abs(scan.gasRest-scan.gasEnd)>=.35f;
        internal static bool BrakeReady=>Mathf.Abs(scan.brakeRest-scan.brakeEnd)>=.35f;
        static float Axis(AxisControl a){
            float raw=a!=null?a.ReadValue():0;
            return float.IsNaN(raw)||float.IsInfinity(raw)?0:Mathf.Clamp(raw,-1,1);
        }
        internal static void Lost203(){
            bound=null;Activated=Capturing=Neutral=false;
            steering=gas=brake=clutch=null;
            SteerRaw=GasRaw=BrakeRaw=ClutchRaw=0;
        }
        internal static void Sample(){
            Joystick current=W.Device198;
            if(current!=bound){
                bound=current;Activated=Capturing=Neutral=false;
                steering=gas=brake=clutch=null;
                if(bound!=null){
                    steering=bound.TryGetChildControl<AxisControl>("stick/x")??bound.TryGetChildControl<AxisControl>("x");
                    gas=bound.TryGetChildControl<AxisControl>("z");
                    brake=bound.TryGetChildControl<AxisControl>("rz");
                    clutch=bound.TryGetChildControl<AxisControl>("slider")??bound.TryGetChildControl<AxisControl>("ry");
                }
            }
            SteerRaw=Axis(steering);GasRaw=Axis(gas);BrakeRaw=Axis(brake);ClutchRaw=Axis(clutch);
            if(Available&&Mathf.Abs(GasRaw)>.001f&&Mathf.Abs(BrakeRaw)>.001f)Activated=true;
            if(!Capturing)return;
            scan.left=Mathf.Min(scan.left,SteerRaw);scan.right=Mathf.Max(scan.right,SteerRaw);
            if(Mathf.Abs(GasRaw-scan.gasRest)>Mathf.Abs(scan.gasEnd-scan.gasRest))scan.gasEnd=GasRaw;
            if(Mathf.Abs(BrakeRaw-scan.brakeRest)>Mathf.Abs(scan.brakeEnd-scan.brakeRest))scan.brakeEnd=BrakeRaw;
        }
        internal static string Centre(){
            Sample();
            if(!Available||!Activated)return "请接入 G923，轻踩两只踏板后完全松开";
            // Reject stale all-zero reports and accidental full depression.
            if(Mathf.Abs(SteerRaw)>.2f||GasRaw<.5f||BrakeRaw<.5f)
                return "请将方向盘回正并完全松开油门和刹车";
            scan=Edit;scan.centre=SteerRaw;scan.left=scan.right=SteerRaw;
            scan.gasRest=scan.gasEnd=GasRaw;scan.brakeRest=scan.brakeEnd=BrakeRaw;
            Capturing=false;Neutral=true;
            return "已记录中位，下一步采集左右转向和踏板行程";
        }
        internal static string Travel(){
            Sample();
            if(!Available||!Neutral)return "请先记录方向盘中位和踏板静止位置";
            if(!Capturing){Capturing=true;return "请左右打满方向，分别踩到底，再次确认";}
            if(!scan.Valid)return "行程不完整，请补齐下方未亮的项目";
            scan.angle=Edit.angle;scan.calibrated=true;
            Edit=scan;Capturing=Neutral=false;
            return "行程已记录，确认返回后保存设置";
        }
    }
}
