using System;
using System.IO;
using System.Globalization;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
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
        static readonly string[] VrNames = {"ECO   0.90x", "BALANCED   1.00x", "HIGH   1.15x"};
        XrViewDirector view;
        bool headset, held, started, changedScale, savedVrPipe, savedHdr;
        float baseBias, baseScale, pressed, until, savedShadowDist;
        int savedMsaa, savedCascades;
        UniversalRenderPipelineAsset vrPipe;
        TextMesh label;
        string feedback;
        public void Bind(XrViewDirector cameraRig)
        {
            view=cameraRig;
            baseBias=QualitySettings.lodBias;
            started=true;
            ChangeDevice(view && view.XrActive);
            gameObject.AddComponent<R172Quality>().Bind(view,this);
            gameObject.AddComponent<VrTurnComfort>().Bind(view,this);
            gameObject.AddComponent<RaceGhostController>().Bind();
            gameObject.AddComponent<RaceModeManager>().Bind(view,this);
            gameObject.AddComponent<RaceMinimapHud>().Bind(view,this);
            gameObject.AddComponent<VrGameMainMenu>().BindTrack(view,this);
        }
        void ChangeDevice(bool xr)
        {
            RestoreScale();
            headset=xr;
            pressed=0; held=false;
            if(headset && XRSettings.enabled) baseScale=XRSettings.eyeTextureResolutionScale;
            // PCVR uses lightweight URP settings (LDR + 2x MSAA + 2-cascade shadows) so native 1.00x holds smoothly.
            Set(PlayerPrefs.GetInt(Key(headset),1),false);
        }
        void ApplyVrPipeline()
        {
            if(!headset)return;
            var pipe=GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if(!pipe)return;
            if(!savedVrPipe || vrPipe!=pipe)
            {
                RestoreVrPipeline();
                vrPipe=pipe;
                savedHdr=pipe.supportsHDR;
                savedMsaa=pipe.msaaSampleCount;
                savedShadowDist=pipe.shadowDistance;
                savedCascades=pipe.shadowCascadeCount;
                savedVrPipe=true;
            }
            if(vrPipe.supportsHDR) vrPipe.supportsHDR=false;
            if(vrPipe.msaaSampleCount>2) vrPipe.msaaSampleCount=2;
            if(vrPipe.shadowCascadeCount>2) vrPipe.shadowCascadeCount=2;
            float targetShadow=Tier==0?70f:Tier==1?95f:120f;
            if(Mathf.Abs(vrPipe.shadowDistance-targetShadow)>.5f) vrPipe.shadowDistance=targetShadow;
        }
        void RestoreVrPipeline()
        {
            if(!savedVrPipe || !vrPipe) { savedVrPipe=false; vrPipe=null; return; }
            vrPipe.supportsHDR=savedHdr;
            vrPipe.msaaSampleCount=savedMsaa;
            vrPipe.shadowDistance=savedShadowDist;
            vrPipe.shadowCascadeCount=savedCascades;
            savedVrPipe=false;
            vrPipe=null;
        }
        void RestoreScale()
        {
            RestoreVrPipeline();
            if(changedScale && XRSettings.enabled) XRSettings.eyeTextureResolutionScale=baseScale;
            changedScale=false;
        }
        public void Set(int tier,bool remember)
        {
            if(counting) EndCapture();
            Tier=Mathf.Clamp(tier,0,headset?2:3);
            Shader.SetGlobalFloat(Level,Tier);
            QualitySettings.lodBias=baseBias*(headset
                ?(Tier==0?.85f:Tier==1?1f:1.15f)
                :(Tier==0?.75f:Tier==1?1f:Tier==2?1.15f:1.38f));
            if(headset) ApplyVrPipeline();
            if(headset && XRSettings.enabled && baseScale>0)
            {
                float target=baseScale*(Tier==0?.90f:Tier==1?1.00f:1.15f);
                if(Mathf.Abs(XRSettings.eyeTextureResolutionScale-target)>.001f)
                {
                    XRSettings.eyeTextureResolutionScale=target;
                    changedScale=true;
                }
            }
            if(!remember)return;
            PlayerPrefs.SetInt(Key(headset),Tier);
            Notify(headset?("VR   /   "+VrNames[Tier]):("F7   /   "+Names[Tier]));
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
            else if(headset && (!savedVrPipe || !vrPipe || vrPipe.supportsHDR || vrPipe.msaaSampleCount>2))ApplyVrPipeline();
            if(label && label.gameObject.activeSelf && (!headset || Time.unscaledTime>=until))label.gameObject.SetActive(false);
            var k=Keyboard.current;
            bool cycle=k!=null && k.f7Key.wasPressedThisFrame;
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
            if(label)Destroy(label.gameObject);
            RestoreScale();
            QualitySettings.lodBias=baseBias;
            Tier=1;Shader.SetGlobalFloat(Level,1);
        }
    }
}
