# New R14.54. Run in a fresh PowerShell 7 process on Windows x64.
# Reads the exact pacing class from the asset source. Does not launch a player.
param(
    [string] $Source = "$PSScriptRoot/../Stage/Assets/NEW_R10/Runtime/R160Quality.cs",
    [string] $Managed = "$PSScriptRoot/../../R14_53/Windows/VRRacing_Data/Managed",
    [ValidateRange(20, 1200)][int] $Samples = 120
)
$ErrorActionPreference = 'Stop'
$path = (Get-Item -LiteralPath $Source).FullName
$module = (Get-Item -LiteralPath "$Managed/UnityEngine.CoreModule.dll").FullName
$full = [IO.File]::ReadAllText($path)
$begin = $full.IndexOf('internal static class DesktopPace194', [StringComparison]::Ordinal)
if ($begin -lt 0) { throw 'DesktopPace194 was not found' }
$exact = $full.Substring($begin, $full.LastIndexOf('}') - $begin)
$prefix = @'
#define UNITY_STANDALONE_WIN
#pragma warning disable 0436
using System;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Globalization;
using UnityEngine.LowLevel;
using UnityEngine.PlayerLoop;

// Use the real PlayerLoopSystem and group types. Stub only the two engine calls.
namespace UnityEngine.LowLevel {
    public static class PlayerLoop {
        public static PlayerLoopSystem root;
        public static int installed;
        public static PlayerLoopSystem GetCurrentPlayerLoop() => root;
        public static void SetPlayerLoop(PlayerLoopSystem value) { root=value; installed++; }
    }
}
namespace VRRacing.Desktop {
    static class QualitySettings { internal static int vSyncCount=2; }
    static class Application { internal static int targetFrameRate=73; }
    static class XRSettings { internal static bool isDeviceActive; }
'@
$suffix = @'
    public static class TestPace194 {
        [DllImport("kernel32.dll", ExactSpelling=true)]
        static extern IntPtr CreateEventW(IntPtr attributes, bool manual, bool initial, IntPtr name);
        [DllImport("kernel32.dll")]
        static extern bool CloseHandle(IntPtr handle);
        [DllImport("kernel32.dll")]
        static extern bool GetHandleInformation(IntPtr handle, out uint flags);

        const BindingFlags Private=BindingFlags.Static | BindingFlags.NonPublic;
        static FieldInfo deadline=typeof(DesktopPace194).GetField("deadline", Private);
        static FieldInfo timer=typeof(DesktopPace194).GetField("timer", Private);
        static long Due => (long)deadline.GetValue(null);
        static IntPtr Handle => (IntPtr)timer.GetValue(null);
        static long T => Stopwatch.GetTimestamp();
        static long F => Stopwatch.Frequency;
        static int checks;
        static void Check(bool valid,string message) {
            if(!valid)throw new Exception("FAIL "+message);
            checks++;
        }
        static void Original(string label) {
            Check(!DesktopPace194.Precise && DesktopPace194.Hz==0 &&
                Application.targetFrameRate==73 && QualitySettings.vSyncCount==2 &&
                DesktopPace194.LastMs==0 && Due==0, label);
        }
        static void Armed(int rate) {
            Check(DesktopPace194.Precise && DesktopPace194.Hz==rate &&
                Application.targetFrameRate==-1 && QualitySettings.vSyncCount==0,
                "native high resolution timer "+rate);
        }
        static void Engine(int rate) {
            Check(!DesktopPace194.Precise && DesktopPace194.Hz==rate &&
                Application.targetFrameRate==rate && QualitySettings.vSyncCount==0 &&
                DesktopPace194.LastMs==0 && Due==0,"engine fallback "+rate);
        }
        public static string Verify(int count) {
            var output=new StringBuilder();
            var original=new PlayerLoopSystem {subSystemList=new [] {
                new PlayerLoopSystem {type=typeof(Initialization)},
                new PlayerLoopSystem {type=typeof(TimeUpdate),subSystemList=new [] {
                    new PlayerLoopSystem {type=typeof(TimeUpdate.WaitForLastPresentationAndUpdateTime)}
                }},
                new PlayerLoopSystem {type=typeof(Update)}
            }};
            PlayerLoop.root=original;
            try {
                DesktopPace194.Set(60);
                Original("invalid rate");
                XRSettings.isDeviceActive=true;
                DesktopPace194.Set(90);
                Original("XR suppresses enable");
                XRSettings.isDeviceActive=false;
                DesktopPace194.Set(90);
                Armed(90);
                var nodes=PlayerLoop.root.subSystemList;
                Check(nodes.Length==4 && nodes[0].type==typeof(Initialization) &&
                    nodes[1].type==typeof(DesktopPace194) && nodes[2].type==typeof(TimeUpdate) &&
                    nodes[2].subSystemList[0].type==typeof(TimeUpdate.WaitForLastPresentationAndUpdateTime) &&
                    nodes[3].type==typeof(Update),"insertion and preservation");
                var wait=nodes[1].updateDelegate;
                wait();wait();
                output.AppendLine("PASS invalid rate, XR suppresses enable, hook before intact TimeUpdate");
                output.AppendLine("Hz,intervals,mean_ms,median_ms,p95_ms,max_ms,observed_hz,overruns_gt_33.33_ms");
                foreach(int hz in new []{90,120,144}) {
                    DesktopPace194.Set(hz);
                    Armed(hz);
                    var handle=Handle;
                    for(int i=0;i<8;++i) DesktopPace194.Set(hz);
                    Check(Handle==handle && PlayerLoop.installed==1,"repeated Set");
                    for(int i=0;i<6;i++)wait();
                    var spans=new double[count];
                    long start=T,prev=start;
                    int longCount=0;
                    for(int n=0;n<count;n++) {
                        wait();
                        long end=T;
                        spans[n]=(end-prev)*1000.0/F;
                        if(spans[n]>33.33)longCount++;
                        prev=end;
                    }
                    Armed(hz);
                    Array.Sort(spans);
                    var mean=(prev-start)*1000.0/(F*count);
                    output.AppendFormat(CultureInfo.InvariantCulture,
                        "{0},{1},{2:F4},{3:F4},{4:F4},{5:F4},{6:F3},{7}\n",
                        hz,count,mean,spans[count/2],spans[(int)Math.Ceiling(.95*count)-1],
                        spans[count-1],1000/mean,longCount);
                    Check(Math.Abs(spans[count/2]-1000.0/hz)<0.65,"median period");
                    // Stall for more than three periods and inspect the next deadline.
                    System.Threading.Thread.Sleep(45);
                    long early=T;
                    wait();
                    long late=T,period=(F+hz/2)/hz;
                    Check(Due>=early+period && Due<=late+period,"overrun reset "+hz);
                    long next=Due;wait();
                    Check(T>=next,"no immediate catch-up "+hz);
                }
                output.AppendLine("PASS repeated Set and 45 ms stall at each rate, next deadline one full period ahead");
                IntPtr before=Handle;
                DesktopPace194.Set(0);
                Original("exit restores original pair");
                Check(!GetHandleInformation(before, out _),"timer closed on exit");
                wait();
                Original("inactive hook");
                DesktopPace194.Set(120);wait();
                XRSettings.isDeviceActive=true;
                wait();
                Original("XR entry during pacing");
                XRSettings.isDeviceActive=false;
                DesktopPace194.Set(120);wait();
                Armed(120);
                Check(PlayerLoop.installed==1 && PlayerLoop.root.subSystemList.Length==4,"no duplicate hook");
                output.AppendLine("PASS restore target 73 and vSync 2, handle closed, idle hook, XR enter and resume with one hook");
                // Use a real event handle, which is valid but not a waitable timer.
                // Transfer its ownership to the tested Release, closing the previous timer.
                IntPtr wrong=CreateEventW(IntPtr.Zero,true,false,IntPtr.Zero);
                Check(wrong!=IntPtr.Zero,"create non-timer event");
                before=Handle;
                timer.SetValue(null,wrong);
                Check(CloseHandle(before),"close displaced timer");
                deadline.SetValue(null,T+F/10);
                wait();
                Engine(120);
                Check(!GetHandleInformation(wrong,out _),"event released on error");
                DesktopPace194.Set(0);
                Original("restore after SetWaitableTimer failure");
                output.AppendLine("PASS SetWaitableTimer wrong object type, engine cap 120, handle closed and original restored");
                DesktopPace194.Set(144);
                Armed(144);
                deadline.SetValue(null,T+F/2);
                long t=T;
                wait();
                double elapsed=(T-t)*1000.0/F;
                Engine(144);
                DesktopPace194.Set(0);
                Original("restore after timeout");
                output.AppendFormat(CultureInfo.InvariantCulture,"PASS 500 ms deadline triggers 20 ms wait timeout in {0:F3} ms, engine cap 144 then restored\n",elapsed);
                PlayerLoop.root=new PlayerLoopSystem { subSystemList=new []{new PlayerLoopSystem {type=typeof(Update)}} };
                DesktopPace194.Set(90);
                Engine(90);
                DesktopPace194.Set(0);
                Original("restore after missing TimeUpdate");
                Check(PlayerLoop.installed==1,"hook failure leaves loop intact");
                output.AppendLine("PASS missing TimeUpdate, engine cap 90 then restored");
                output.AppendLine("PASS checks="+checks);
                return output.ToString();
            } finally {
                DesktopPace194.Set(0);
            }
        }
    }
}
'@
Add-Type -Path $module
$refs = @($module)
foreach ($asm in @('netstandard','System.Runtime','System.Reflection','System.Runtime.InteropServices','System.Threading.Thread','System.Diagnostics.Debug','System.Diagnostics.TraceSource')) {
    $refs += "$PSHOME/ref/$asm.dll"
}
$code = $prefix+[Environment]::NewLine+$exact+[Environment]::NewLine+$suffix
Add-Type -TypeDefinition $code -CompilerOptions '/optimize' -ReferencedAssemblies $refs
"Standalone native pacing test, stub Unity state, no engine or headset"
"R160Quality.cs SHA256 "+(Get-FileHash -LiteralPath $path).Hash
"DesktopPace194 SHA256 "+[Convert]::ToHexString([Security.Cryptography.SHA256]::HashData([Text.Encoding]::UTF8.GetBytes($exact)))
"UnityEngine.CoreModule.dll SHA256 "+(Get-FileHash -LiteralPath $module).Hash
[VRRacing.Desktop.TestPace194]::Verify($Samples)
