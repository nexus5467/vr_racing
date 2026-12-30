using System;
using System.IO;
using System.Globalization;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

namespace VRRacing.Desktop
{
    // NEW R14.20. One budget for both eyes. Never resize buffers from a frame-time spike.
    [DefaultExecutionOrder(1710)]
    public sealed class R160Quality : MonoBehaviour
    {
        public static int Tier {get; private set;} = 1;
        public static string Key(bool xr) => xr ? "VRRacing.R160.VR" : "VRRacing.R10.Quality";
        static readonly int Level = Shader.PropertyToID("_R160Quality");
        static readonly string[] Names = {"ECO   12 Hz", "BALANCED   24 Hz", "HIGH   36 Hz", "ULTRA   /   PC"};
        XrViewDirector view;
        int desktopHz;
        bool headset, held, started, changedScale;
        float baseBias, baseScale, pressed, until;
        TextMesh label;
        string feedback;
        // NEW R14.54. Bound native job fan-out only for the tested desktop CPU.
        // Respect launch overrides and leave the XR scheduler alone.
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        int savedWorkers194;
#endif
        void RestoreWorkers194()
        {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            if(savedWorkers194==0)return;
            if(Unity.Jobs.LowLevel.Unsafe.JobsUtility.JobWorkerCount==0)
                Unity.Jobs.LowLevel.Unsafe.JobsUtility.JobWorkerCount=savedWorkers194;
            savedWorkers194=0;
#endif
        }
        void SelectWorkers194(bool xr)
        {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            if(xr || desktopHz!=90 || XRSettings.isDeviceActive){RestoreWorkers194();return;}
            if(savedWorkers194!=0 || SystemInfo.processorCount!=16 ||
               SystemInfo.processorType.IndexOf("i7-12650H",StringComparison.OrdinalIgnoreCase)<0)return;
            var args=Environment.GetCommandLineArgs();
            if(Array.IndexOf(args,"-job-worker-count")>=0 || Array.IndexOf(args,"-raceDefaultJobs")>=0)return;
            int current=Unity.Jobs.LowLevel.Unsafe.JobsUtility.JobWorkerCount;
            if(current!=15)return;
            savedWorkers194=current;
            Unity.Jobs.LowLevel.Unsafe.JobsUtility.JobWorkerCount=0;
#endif
        }
        public void Bind(XrViewDirector cameraRig)
        {
            view=cameraRig;
            baseBias=QualitySettings.lodBias;
            started=true;
            string[] args=Environment.GetCommandLineArgs();
            int i=Array.IndexOf(args,"-raceFps");
            if(i>=0 && i+1<args.Length && int.TryParse(args[i+1],out int cap) && (cap==90||cap==120||cap==144))desktopHz=cap;
            if(R196Settings.Active)desktopHz=R196Settings.Cap;
            ChangeDevice(view && view.XrActive);
            gameObject.AddComponent<R172Quality>().Bind(view,this);
        }
        void ChangeDevice(bool xr)
        {
            RestoreScale();
            headset=xr;
            SelectWorkers194(xr);
            DesktopPace194.Set(xr?0:desktopHz);
            pressed=0; held=false;
            if(headset && XRSettings.enabled) baseScale=XRSettings.eyeTextureResolutionScale;
            Set(R196Settings.Active?R196Settings.Quality(headset):PlayerPrefs.GetInt(Key(headset),1),false);
        }
        // NEW R14.56. Showroom has no race camera budget controller.
        internal static void Preview196(int tier)
        {
            Tier=tier;
            Shader.SetGlobalFloat(Level,Tier);
        }
        internal void Apply196(int cap)
        {
            if(!started)return;
            if(desktopHz!=cap){
                desktopHz=cap;
                SelectWorkers194(headset);
                DesktopPace194.Set(headset?0:desktopHz);
            }
            int detail=R196Settings.Quality(headset);
            if(Tier!=detail)Set(detail,false);
        }
        void RestoreScale()
        {
            if(changedScale && XRSettings.enabled) XRSettings.eyeTextureResolutionScale=baseScale;
            changedScale=false;
        }
        public void Set(int tier,bool remember)
        {
            if(counting) EndCapture();
            Tier=Mathf.Clamp(tier,0,headset?2:3);
            Shader.SetGlobalFloat(Level,Tier);
            QualitySettings.lodBias=baseBias*(Tier==0?.75f:Tier==1?1:Tier==2?1.15f:1.38f);
            if(headset && XRSettings.enabled && baseScale>0)
            {
                float target=baseScale*(Tier==0?.82f:Tier==1?.92f:1);
                if(Mathf.Abs(XRSettings.eyeTextureResolutionScale-target)>.001f)
                {
                    XRSettings.eyeTextureResolutionScale=target;
                    changedScale=true;
                }
            }
            if(!remember)return;
            if(R196Settings.Active)R196Settings.Shortcut(headset,Tier,-1,-1);
            else if(!R195Session.Testing)PlayerPrefs.SetInt(Key(headset),Tier);
            Notify((headset?"VR   /   ":"F7   /   ")+Names[Tier]);
        }
        internal void Notify(string message)
        {
            until=Time.unscaledTime+2.6f;feedback=message;
            if(!headset || !view || !view.ActiveCamera)return;
            if(!label)
            {
                var go=new GameObject("R160 detail feedback",typeof(TextMesh));
                label=go.GetComponent<TextMesh>();
                label.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                go.GetComponent<MeshRenderer>().sharedMaterial=label.font.material;
                label.anchor=TextAnchor.MiddleCenter;label.alignment=TextAlignment.Center;
                label.fontSize=60;label.characterSize=.009f;
                label.color=new Color(.88f,.95f,1);
                var renderer=go.GetComponent<MeshRenderer>();
                renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows=false;
            }
            label.transform.SetParent(view.ActiveCamera.transform,false);
            label.transform.localPosition=new Vector3(0,-.275f,1.65f);
            label.text=message; label.gameObject.SetActive(true);
        }
        internal bool StepStick(bool down,float dt)
        {
            if(!down){pressed=0;held=false;return false;}
            if(held)return false;
            pressed+=Mathf.Min(.1f,dt);
            if(pressed<1.25f)return false;
            held=true;return true;
        }
        void Update()
        {
            if(!started || !view)return;
            if(headset!=view.XrActive)ChangeDevice(view.XrActive);
            if(label && label.gameObject.activeSelf && (!headset || Time.unscaledTime>=until))label.gameObject.SetActive(false);
            if(R195Session.Consumes){StepStick(false,0);return;}
            var k=Keyboard.current;
            bool cycle=k!=null && k.f7Key.wasPressedThisFrame;
            if(cycle && !headset && k.ctrlKey.isPressed)
            {
                cycle=false;
                desktopHz=desktopHz==0?90:desktopHz==90?120:desktopHz==120?144:0;
                SelectWorkers194(false);
                DesktopPace194.Set(desktopHz);
                R196Settings.Shortcut(false,-1,desktopHz,-1);
                Notify(desktopHz==0?"FRAME LIMIT   /   SYSTEM":"FRAME LIMIT   /   "+desktopHz+(DesktopPace194.Precise?" FPS":" FPS   (ENGINE)"));
            }
            if(headset)
            {
                // The right stick already recentres the cockpit.
                var left=InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
                bool down=left.TryGetFeatureValue(UnityEngine.XR.CommonUsages.primary2DAxisClick,out var click) && click;
                cycle|=StepStick(down,Time.unscaledDeltaTime);
            }
            if(cycle)Set((Tier+1)%(headset?3:4),true);
            if(k!=null && k.f9Key.wasPressedThisFrame)
            {
                if(counting)EndCapture();
                else BeginCapture();
            }
            if(counting)Sample();
        }
        void OnGUI()
        {
            if(!headset && until>Time.unscaledTime) GUI.Box(new Rect(Mathf.Max(0,(Screen.width-364)*.5f),16,364,35), feedback);
        }

        // Only allocate a recording buffer on demand. Engine timestamps can lag by several
        // frames. Preserve the stamp, never substitute elapsed time for missing GPU time.
        struct Point {public double wall,cpu,gpu; public ulong stamp; public int mirrors; public Vector3 xyz;}
        Point[] data;
        readonly FrameTiming[] frame=new FrameTiming[1];
        double first,last;
        bool counting;
        int count;
        void BeginCapture()
        {
            if(data==null)data=new Point[8192];
            Notify("F9   /   20 s frame capture");
            first=last=Time.realtimeSinceStartupAsDouble;count=0;counting=true;
        }
        void Sample()
        {
            double now=Time.realtimeSinceStartupAsDouble;
            FrameTimingManager.CaptureFrameTimings();
            if(now-first<.2){last=now;return;}
            var t=FrameTimingManager.GetLatestTimings(1,frame)>0?frame[0]:default;
            data[count++]=new Point{wall=(now-last)*1000,cpu=t.cpuFrameTime,gpu=t.gpuFrameTime,stamp=t.frameStartTimestamp,
                xyz=view.ActiveCamera?view.ActiveCamera.transform.position:Vector3.zero,mirrors=R10Fleet.Instance.MirrorFrames};
            last=now;
            if(now-first>=20.2 || count==data.Length)EndCapture();
        }
        void EndCapture()
        {
            counting=false;
            if(count==0){Notify("F9   /   Capture cancelled");return;}
            var folder=Path.Combine(Application.persistentDataPath,"Performance");
            string file=DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff",CultureInfo.InvariantCulture)+(headset?"_XR_":"_PC_")+Tier+".csv";
            // Finish I/O off the rendering thread.
            var points=data;int length=count;data=null;
            System.Threading.Tasks.Task.Run(()=>{
                try{
                    Directory.CreateDirectory(folder);
                    using(var w=new StreamWriter(Path.Combine(folder,file))){
                        w.WriteLine("frame,wall_ms,cpu_ms,gpu_ms,engine_stamp,mirror_frames,x,y,z");
                        for(int i=0;i<length;i++){
                            var p=points[i];
                            w.WriteLine(FormattableString.Invariant($"{i},{p.wall:F4},{p.cpu:F4},{p.gpu:F4},{p.stamp},{p.mirrors},{p.xyz.x:F2},{p.xyz.y:F2},{p.xyz.z:F2}"));
                        }
                    }
                }catch(Exception e){Debug.LogWarning("R160 performance export "+e.Message);}
            });
            Notify("F9   /   "+count+" frames   /   Performance");
        }
        void OnDestroy()
        {
            if(!started)return;
            if(counting)EndCapture();
            DesktopPace194.Set(0);
            RestoreWorkers194();
            if(label)Destroy(label.gameObject);
            RestoreScale();
            QualitySettings.lodBias=baseBias;
            Tier=1;Shader.SetGlobalFloat(Level,1);
        }
    }

    // NEW R14.54. Opt-in desktop pacing. Wait before the engine samples delta time.
    // A late frame never creates a backlog of short frames or extra physics steps.
    internal static class DesktopPace194
    {
        internal static int Hz {get; private set;}
        internal static double LastMs {get; private set;}
        internal static bool Precise => timer!=IntPtr.Zero;
        static IntPtr timer;
        internal static void Set(int hz)
        {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            if((hz!=90&&hz!=120&&hz!=144)||XRSettings.isDeviceActive)hz=0;
            if(hz==0)
            {
                if(Hz==0)return;
                Release();
                QualitySettings.vSyncCount=originalSync;
                Application.targetFrameRate=originalCap;
                Hz=0;
                return;
            }
            if(Hz==0)
            {
                originalSync=QualitySettings.vSyncCount;
                originalCap=Application.targetFrameRate;
            }
            if(Hz!=hz)deadline=0;
            Hz=hz;
            QualitySettings.vSyncCount=0;
            if(!Precise)
            {
                try
                {
                    // Per-process high resolution timer. Never change global timer resolution.
                    timer=CreateWaitableTimerExW(IntPtr.Zero,IntPtr.Zero,2,0x100002);
                    if(Precise&&!Hook())Release();
                }
                catch(Exception){Release();}
            }
            Application.targetFrameRate=Precise?-1:hz;
#endif
        }
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("kernel32.dll",ExactSpelling=true)]
        static extern IntPtr CreateWaitableTimerExW(IntPtr attrs,IntPtr name,uint flags,uint access);
        [System.Runtime.InteropServices.DllImport("kernel32.dll")]
        static extern bool SetWaitableTimer(IntPtr h,ref long due,int period,IntPtr cb,IntPtr arg,bool resume);
        [System.Runtime.InteropServices.DllImport("kernel32.dll")]
        static extern uint WaitForSingleObject(IntPtr h,uint ms);
        [System.Runtime.InteropServices.DllImport("kernel32.dll")]
        static extern bool CloseHandle(IntPtr h);
        static int originalSync,originalCap;
        static long deadline;
        static readonly long ticks=System.Diagnostics.Stopwatch.Frequency;
        static bool Hook()
        {
            var loop=UnityEngine.LowLevel.PlayerLoop.GetCurrentPlayerLoop();
            var old=loop.subSystemList;
            if(old==null)return false;
            int at=-1;
            for(int i=0;i<old.Length;i++)
            {
                if(old[i].type==typeof(DesktopPace194))return true;
                if(old[i].type==typeof(UnityEngine.PlayerLoop.TimeUpdate))at=i;
            }
            if(at<0)return false;
            var nodes=new UnityEngine.LowLevel.PlayerLoopSystem[old.Length+1];
            Array.Copy(old,nodes,at);
            nodes[at]=new UnityEngine.LowLevel.PlayerLoopSystem{type=typeof(DesktopPace194),updateDelegate=Wait};
            Array.Copy(old,at,nodes,at+1,old.Length-at);
            loop.subSystemList=nodes;
            UnityEngine.LowLevel.PlayerLoop.SetPlayerLoop(loop);
            return true;
        }
        static void Release()
        {
            if(Precise)CloseHandle(timer);
            timer=IntPtr.Zero;
            LastMs=0;
            deadline=0;
        }
        static void Wait()
        {
            if(!Precise)return;
            if(XRSettings.isDeviceActive){Set(0);return;}
            long start=System.Diagnostics.Stopwatch.GetTimestamp(),now=start;
            long period=(ticks+Hz/2)/Hz;
            long left=deadline-now,trim=ticks/6500;
            if(left>trim)
            {
                long due=-Math.Max(1,(left-trim)*10000000/ticks);
                if(!SetWaitableTimer(timer,ref due,0,IntPtr.Zero,IntPtr.Zero,false)||WaitForSingleObject(timer,20)!=0)
                {
                    Release();
                    Application.targetFrameRate=Hz;
                    return;
                }
                now=System.Diagnostics.Stopwatch.GetTimestamp();
            }
            while(now<deadline && deadline-now<=trim)
            {
                System.Threading.Thread.SpinWait(8);
                now=System.Diagnostics.Stopwatch.GetTimestamp();
            }
            // Keep phase for ordinary timer jitter, reset on an overrun.
            deadline=(now-deadline>period/7 ? now : deadline)+period;
            LastMs=(now-start)*1000.0/ticks;
        }
#endif
    }
}
