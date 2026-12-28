#if !UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;
using UnityEngine.LowLevel;
using Stopwatch=System.Diagnostics.Stopwatch;

namespace VRRacing.Desktop
{
    // Opt-in standalone investigation. Does not touch the normal player loop,
    // including ordinary -r160probe captures, unless -r162detail is present.
    internal static class R162Timings
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Start(){
            var args=Environment.GetCommandLineArgs();
            int i=Array.IndexOf(args,"-r160probe");
            if(i<0||args.Length<=i+3||Array.IndexOf(args,"-r162detail")<0)return;
            Capture.Install(Path.Combine(args[i+1],Path.GetFileName(args[i+2])+"_detail.csv"));
        }

        static class Capture
        {
            static readonly string[] keys={
                "UpdatePreloading","UpdateAsyncReadbackManager","ScriptRunBehaviourFixedUpdate",
                "PhysicsFixedUpdate","ScriptRunBehaviourUpdate","ScriptRunDelayedTasks",
                "ScriptRunBehaviourLateUpdate","PhysicsLateUpdate","UpdateAllRenderers",
                "UpdateAllSkinnedMeshes","FinishFrameRendering","PresentAfterDraw",
                "PlayerUpdateCanvases","UpdateAudio","UpdateVideo","UpdateAllManagers",
                "UpdatePreloadingDuringStartup","WaitForLastPresentationAndUpdateTime",
                "TimeUpdate","Initialization","EarlyUpdate","FixedUpdate","PreUpdate","Update","PreLateUpdate","PostLateUpdate",
                "ScriptRunDelayedDynamicFrameRate","UpdateAllRenderers","DirectorUpdateAnimationEnd","UpdateResolution",
                "EndGraphicsJobsAfterScriptUpdate","EndGraphicsJobsAfterScriptLateUpdate","UpdateAllSkinnedMeshes","UpdateTextureStreamingManager",
                "UpdateCanvasRectTransform","FinishFrameRendering","ScriptRunDelayedStartupFrame","UpdateRectTransform",
                "ParticleSystemBeginUpdateAll","ParticleSystemEndUpdateAll","UpdateCustomRenderTextures","PlayerSendFrameStarted",
                "PlayerSendFrameComplete","UpdateAllParticleSystems","ExecuteMainThreadJobs","GUIClearEvents","UpdateStreamingManager",
                "GraphicsWarmupPreloadedShaders","UpdateInputManager","UpdateAsyncInstantiate","EndFrameRendering","UpdateVideoTextures",
                "UpdateKinect","UpdateMainGameViewRect","UpdateAllRenderers","VFXUpdate","UpdateAllManagers","UpdateLightProbeProxyVolumes",
                "PlayerEmitCanvasGeometry","UpdateSubstance","PlayerSendFramePostPresent","TriggerEndOfFrameCallbacks"};
            const int max=18100;
            static string[] CollectNames(){
                var names=new List<string>(keys);
                foreach(var block in PlayerLoop.GetCurrentPlayerLoop().subSystemList){
                    if(block.type!=typeof(UnityEngine.PlayerLoop.PostLateUpdate)||block.subSystemList==null)continue;
                    foreach(var pass in block.subSystemList){
                        if(pass.type!=null&&!names.Contains(pass.type.Name))names.Add(pass.type.Name);
                    }
                }
                return names.ToArray();
            }
            static readonly string[] watched=CollectNames();
            static readonly int stride=watched.Length;
            static readonly long[] stamps=new long[max*stride];
            static readonly long[] starts=new long[stride];
            static readonly bool[] used=new bool[stride];
            static int last;
            static string file;

            public static void Install(string path){
                file=path;
                var loop=PlayerLoop.GetCurrentPlayerLoop();
                Inject(ref loop);
                PlayerLoop.SetPlayerLoop(loop);
                Application.quitting+=Save;
            }
            static void Inject(ref PlayerLoopSystem parent){
                if(parent.subSystemList==null)return;
                var items=new List<PlayerLoopSystem>(parent.subSystemList.Length+10);
                foreach(var entry in parent.subSystemList){
                    var current=entry;
                    Inject(ref current);
                    int id=entry.type==null?-1:Array.IndexOf(watched,entry.type.Name);
                    if(id<0){items.Add(current);continue;}
                    used[id]=true;
                    items.Add(new PlayerLoopSystem{type=typeof(Capture),updateDelegate=()=>starts[id]=Stopwatch.GetTimestamp()});
                    items.Add(current);
                    items.Add(new PlayerLoopSystem{type=typeof(Capture),updateDelegate=()=>End(id)});
                }
                parent.subSystemList=items.ToArray();
            }
            static void End(int id){
                long dt=Stopwatch.GetTimestamp()-starts[id];
                int frame=Time.frameCount;
                if((uint)frame>=max)return;
                stamps[frame*stride+id]+=dt;
                last=frame;
            }
            static void Save(){
                using(var w=new StreamWriter(file,false)){
                    w.Write("frame");
                    for(int j=0;j<stride;j++)if(used[j])w.Write(","+watched[j]);
                    w.WriteLine();
                    for(int i=0;i<=last;i++){
                        w.Write(i);
                        for(int j=0;j<stride;j++)if(used[j]){
                            w.Write(',');
                            w.Write((stamps[i*stride+j]*1000.0/Stopwatch.Frequency).ToString("F5",CultureInfo.InvariantCulture));
                        }
                        w.WriteLine();
                    }
                }
            }
        }
    }
}
#endif
