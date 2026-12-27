using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

namespace VRRacing.Desktop
{
    // NEW R14.33. Device work, geometry preparation and readback are all off the main thread.
    // One local 812 exhibit, no swap chain. The race camera, other exhibits and XR keep the analytic path.
    [DefaultExecutionOrder(2010)]
    public sealed class R173Gallery : MonoBehaviour
    {
        public const int W=320,H=256;
        static readonly int Field=Shader.PropertyToID("_R173Stone");
        static readonly int Area=Shader.PropertyToID("_R173Area");
        public int Frames{get;private set;}
        public string Status=>failed?"展台反射   /   兼容模式":!Enabled?"展台光追   /   关闭      R   开启":
            applied==0?"展台光追   /   准备中":"展台光追   /   开启      R   关闭";
        public double TraceMs{get;private set;}
        public bool Enabled{get;private set;}=true;
        public Texture2D Mask{get;private set;}
        public int Accumulated{get;private set;}
        R147Showroom hall;Transform anchor;
        Worker work;Vector3 centre,lastEye;
        float next,ready,fade,stamp,lastClose;int seed,applied;
        bool failed;
        public void Bind(R147Showroom room){
            hall=room;anchor=hall.Book.cars[0].root;
            centre=transform.InverseTransformPoint(anchor.position);
            Shader.SetGlobalVector(Area,Vector4.zero);
        }
        static bool VR(R147Showroom h)=>XRSettings.isDeviceActive||h.Eye.stereoEnabled;
        void LateUpdate(){
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            if(!hall||!hall.Eye||failed)return;
            if(hall.Loading||VR(hall)){if(work!=null)Stop();return;}
            var k=Keyboard.current;
            if(k!=null&&k.rKey.wasPressedThisFrame&&(!hall.Garage||hall.Garage.Active<0)){
                Enabled=!Enabled;Debug.Log("R173 Gallery "+(Enabled?"Auto":"Off"));
                if(!Enabled){Stop();return;}
            }
            if(!Enabled)return;
            Vector3 p=transform.InverseTransformPoint(hall.Eye.transform.position);
            float dist=(p-centre).sqrMagnitude;
            if(work!=null&&work.error!=null){
                Debug.LogWarning("R173 Gallery analytic fallback "+work.error);failed=true;Stop();return;
            }
            // Don't rebuild the acceleration structure each time the visitor crosses a bay.
            if(dist>96f){
                if(work!=null){
                    fade=0;Shader.SetGlobalVector(Area,Vector4.zero);
                    if(Time.unscaledTime-lastClose>15f)Stop();
                }
                return;
            }
            lastClose=Time.unscaledTime;
            if(work==null){
                if(dist>64f||Time.unscaledTime<ready)return;
                if(SystemInfo.graphicsMemorySize<4096||!SystemInfo.supportsComputeShaders){failed=true;return;}
                var kit=Resources.Load<TextAsset>("R10Kit");
                if(!kit){failed=true;return;}
                var chassis=anchor.GetChild(0);
                var w=hall.Book.cars[0].wheels;
                work=new Worker(kit.bytes,transform.worldToLocalMatrix*chassis.localToWorldMatrix,(Vector3[])w.Clone());
                Resources.UnloadAsset(kit);
                Mask=new Texture2D(W,H,TextureFormat.RGBA32,false,true){name="812 stone visibility",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
                Shader.SetGlobalTexture(Field,Mask);
                Debug.Log("R173 RT preparing hardware query");
            }
            if(work.done){
                Mask.LoadRawTextureData(work.image);Mask.Apply(false,false);
                TraceMs=work.elapsed;Accumulated=work.history;
                lastEye=work.eye;stamp=Time.unscaledTime;
                if(applied++==0)Debug.Log($"R173 RT ready Vulkan KHR_ray_query faces={work.faces} resolution={W}x{H} centre={centre} traceMs={TraceMs:F3}");
                Frames++;work.done=false;
            }
            float error=(p-lastEye).magnitude;
            float target=applied>0&&Time.unscaledTime-stamp<.66f?Mathf.Clamp01((.55f-error)*2.5f)*Mathf.Clamp01((90f-dist)*.05f):0;
            fade=Mathf.MoveTowards(fade,target,Time.unscaledDeltaTime*7);
            var coat=hall.Garage?hall.Garage.Coats[0]:null;
            float factory=coat&&coat.Index!=0?0:1;
            Shader.SetGlobalVector(Area,new Vector4(centre.x,centre.z,fade,factory));
            if(!work.busy&&!work.done&&Time.unscaledTime>=next){
                bool still=applied>0&&error<.009f;
                work.Push(p,centre,++seed,still?Math.Min(Accumulated+1,6):1);
                next=Time.unscaledTime+(still&&Accumulated>=5?.16f:dist>50?.10f:.058f);
            }
#endif
        }
        void Stop(){
            Shader.SetGlobalVector(Area,Vector4.zero);Shader.SetGlobalTexture(Field,null);
            if(work!=null){work.Cancel();work=null;}
            if(Mask)Destroy(Mask);
            Mask=null;applied=0;fade=0;Accumulated=0;ready=Time.unscaledTime+.5f;
        }
        void OnDisable(){Stop();}
        sealed class Worker {
            [DllImport("GalleryRT173",CallingConvention=CallingConvention.Cdecl)]
            static extern int GalleryOpen(out IntPtr context,float[] v,int nv,int[] index,int count);
            [DllImport("GalleryRT173",CallingConvention=CallingConvention.Cdecl)]
            static extern int GalleryTrace(IntPtr context,float[] args,[Out] byte[] dst,IntPtr raw);
            [DllImport("GalleryRT173",CallingConvention=CallingConvention.Cdecl)]
            static extern void GalleryClose(IntPtr context);
            public volatile bool busy,done;
            public volatile string error;
            public byte[] image=new byte[W*H*4];
            public double elapsed;public int faces,history;public Vector3 eye;
            readonly AutoResetEvent request=new AutoResetEvent(false);
            readonly object sync=new object();
            readonly float[] args=new float[8];
            byte[] kit;Matrix4x4 basis;Vector3[] wheels;
            volatile bool stop;
            public Worker(byte[] data,Matrix4x4 m,Vector3[] hubs){
                kit=data;basis=m;wheels=hubs;
                new Thread(Run){Name="812 stone query",IsBackground=true,Priority=System.Threading.ThreadPriority.BelowNormal}.Start();
            }
            public void Push(Vector3 p,Vector3 c,int sequence,int count){
                lock(sync){
                    if(stop)return;
                    busy=true;eye=p;history=count;
                    args[0]=p.x;args[1]=p.y;args[2]=p.z;args[3]=sequence;
                    args[4]=c.x;args[5]=c.z;args[6]=.006f;args[7]=count;
                    request.Set();
                }
            }
            public void Cancel(){lock(sync){if(!stop){stop=true;request.Set();}}}
            IntPtr context;
            void Build(){
                var positions=new List<float>(8*260000);var indices=new List<int>(860000);
                using(var stream=new BinaryReader(new MemoryStream(kit,false))){
                    for(int k=0;k<10;k++){
                        if(stop)return;
                        int n=stream.ReadInt32(),m=stream.ReadInt32();
                        if(n<3||n>65535||m<3||m>400000||m%3!=0)throw new InvalidDataException();
                        float[] data=new float[n*7];int[] ids=new int[m];
                        Buffer.BlockCopy(stream.ReadBytes(28*n),0,data,0,28*n);
                        Buffer.BlockCopy(stream.ReadBytes(4*m),0,ids,0,4*m);
                        bool wheel=k==2||k==3||k==5;
                        int mat=k==0?0:k==5?3:wheel?2:1;
                        for(int j=0;j<(wheel?wheels.Length:1);j++){
                            Vector3 hub=wheel?wheels[j]:Vector3.zero;
                            float sx=wheel?(hub.x<0?-1:1)*(k==5&&hub.z<0?1.03f:1):1;
                            float sz=k==3&&hub.z>0?-1:1;
                            int offset=positions.Count/8;
                            for(int i=0;i<n*7;i+=7){
                                var p=basis.MultiplyPoint3x4(new Vector3(data[i]*sx,data[i+1],data[i+2]*sz)+hub);
                                var v=basis.MultiplyVector(new Vector3(data[i+3]/sx,data[i+4],data[i+5]*sz));
                                positions.Add(p.x);positions.Add(p.y);positions.Add(p.z);positions.Add(mat);
                                positions.Add(v.x);positions.Add(v.y);positions.Add(v.z);positions.Add(0);
                            }
                            foreach(int i in ids)indices.Add(i+offset);
                        }
                    }
                }
                if(stop)return;
                faces=indices.Count/3;
                int result=GalleryOpen(out context,positions.ToArray(),positions.Count/8,indices.ToArray(),indices.Count);
                if(result!=1)throw new InvalidOperationException("init "+result);
            }
            void Run(){
                try{
                    Build();kit=null;
                    var watch=new System.Diagnostics.Stopwatch();
                    while(!stop){
                        request.WaitOne();if(stop)break;
                        watch.Restart();
                        int result=GalleryTrace(context,args,image,IntPtr.Zero);
                        watch.Stop();
                        if(result!=1)throw new InvalidOperationException("trace "+result);
                        elapsed=watch.Elapsed.TotalMilliseconds;
                        done=true;busy=false;
                    }
                }catch(Exception e){error=e.GetType().Name+" "+e.Message;}
                finally{
                    lock(sync){stop=true;request.Dispose();}
                    if(context!=IntPtr.Zero)GalleryClose(context);
                }
            }
        }

    }
}
