using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace VRRacing.Desktop
{
    // NEW R14.32. Local, upward-biased reflection capture for the active
    // 812 only. Lights continue to respond every frame at every tier.
    [DisallowMultipleComponent, DefaultExecutionOrder(2108)]
    public sealed class R172Optics : MonoBehaviour
    {
        public static R172Optics Current {get;private set;}
        public bool Ultra=>view&&!view.XrActive&&R172Quality.Ultra;
        public bool LocalReady=>valid&&local&&local.IsCreated()&&Ultra;
        public int Captures {get;private set;}
        internal int Staggered192 {get;private set;}
        public int Sources {get;private set;}
        static readonly int Atlas=Shader.PropertyToID("_R172LocalMap");
        static readonly int Flags=Shader.PropertyToID("_R172Optical");
        static readonly int Right=Shader.PropertyToID("_R172Right");
        static readonly int Up=Shader.PropertyToID("_R172Up");
        static readonly int Axis=Shader.PropertyToID("_R172Axis");
        static readonly int Origin=Shader.PropertyToID("_R172Origin");
        Camera survey;
        // NEW R14.39. Reproject the last complete paint survey for the first
        // few milliseconds after a refresh. Never feed a blended result back.
        static readonly int OldAtlas=Shader.PropertyToID("_R179LastMap");
        static readonly int OldR=Shader.PropertyToID("_R179LastR");
        static readonly int OldU=Shader.PropertyToID("_R179LastU");
        static readonly int OldD=Shader.PropertyToID("_R179LastD");
        static readonly int OldEye=Shader.PropertyToID("_R179LastEye");
        RenderTexture local,history;
        Vector3 basisR,basisU,historyEye;
        bool reuse;
        public int Reprojections{get;private set;}
        public int Cuts{get;private set;}
        XrViewDirector view;
        Vector3 last,axis;
        bool valid,busy,failed;
        int frame=-1000;
        internal int Spare193 {get;private set;}
        float rest193;
        float clock;
        const float Plane=2.62f;
        const int Width=256,Height=144;
        void OnEnable(){
            Current=this;
            view=FindObjectOfType<XrViewDirector>();
            RenderPipelineManager.beginCameraRendering+=Prepass;
        }
        void OnDisable(){
            RenderPipelineManager.beginCameraRendering-=Prepass;
            if(Current==this){
                Current=null;
                Shader.SetGlobalVector(Flags,Vector4.zero);
            }
            Release();
        }
        void Release(){
            valid=false;
            reuse=false;
            Shader.SetGlobalTexture(OldAtlas,null);
            Shader.SetGlobalVector(OldEye,Vector4.zero);
            if(history){history.Release();Destroy(history);history=null;}
            if(survey)survey.targetTexture=null;
            if(local){
                Shader.SetGlobalTexture(Atlas,null);
                local.Release();Destroy(local);local=null;
            }
        }
        void OnDestroy(){
            if(survey)Destroy(survey.gameObject);
        }
        void Publish(){
            var n=R171Night.Current;
            bool cheap=R160Quality.Tier==0||(view&&view.XrActive);
            int lamps=n?Mathf.Min(n.Lamps,cheap?2:Ultra?10:5):0;
            int cars=n?Mathf.Min(n.Cars,cheap?1:Ultra?7:2):0;
            Sources=lamps+cars*2;
            Shader.SetGlobalVector(Flags,new Vector4(LocalReady?1:0,lamps,cars*2,Ultra?1:0));
        }
        void LateUpdate(){
            if(Current!=this)return;
            if(!Ultra&&local)Release();
            if((transform.position-last).sqrMagnitude>196)valid=false;
            if(reuse){
                float confidence=Mathf.Clamp01(1f-(Time.unscaledTime-clock)*23f);
                if(!valid || !history || !history.IsCreated())confidence=0;
                Shader.SetGlobalVector(OldEye,new Vector4(historyEye.x,historyEye.y,historyEye.z,.58f*confidence));
                if(confidence<=0)reuse=false;
            }
            Publish();
        }
        void Prepare(Camera src){
            if(!survey){
                var go=new GameObject("R172 paint survey");
                go.transform.SetParent(transform,false);
                survey=go.AddComponent<Camera>();survey.enabled=false;
                survey.stereoTargetEye=StereoTargetEyeMask.None;
                var data=survey.GetUniversalAdditionalCameraData();
                data.allowDeepLearningSuperSampling=false;data.renderPostProcessing=false;
                data.renderShadows=false;data.requiresDepthTexture=false;
                data.requiresColorTexture=false;data.allowXRRendering=false;
                survey.allowMSAA=false;survey.allowHDR=false;
                survey.allowDynamicResolution=false;survey.useOcclusionCulling=false;
                survey.fieldOfView=95;survey.nearClipPlane=Plane;
                survey.farClipPlane=88;survey.aspect=(float)Width/Height;
            }
            if(!local){
                local=new RenderTexture(Width,Height,16,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB){
                    name="R172 local body radiance",useMipMap=true,autoGenerateMips=true,
                    filterMode=FilterMode.Trilinear,wrapMode=TextureWrapMode.Clamp
                };
                survey.targetTexture=local;
            }
            if(!local.IsCreated()&&!local.Create())throw new System.InvalidOperationException("paint target unavailable");
            survey.targetTexture=local;
            survey.clearFlags=src.clearFlags==CameraClearFlags.Skybox?CameraClearFlags.Skybox:CameraClearFlags.SolidColor;
            survey.backgroundColor=src.backgroundColor;
            survey.cullingMask=src.cullingMask&~(1<<5);
        }
        void Prepass(ScriptableRenderContext context,Camera src){
            if(Current!=this||busy||failed||!Ultra||src!=view.ActiveCamera||
               !isActiveAndEnabled||Time.frameCount==frame||R148Drive.Starting)return;
            var t=transform;
            var pos=t.position+t.up*.74f;
            Vector3 dir=Vector3.ProjectOnPlane(src.transform.forward,t.up);
            if(dir.sqrMagnitude<.04f)dir=t.forward;
            dir=(dir.normalized+t.up*.53f).normalized;
            bool jump=!LocalReady||(pos-last).sqrMagnitude>100||Vector3.Dot(dir,axis)<.92f;
            if(!jump&&(Time.frameCount-frame<3||Time.unscaledTime-clock<.047f))return;
            // NEW R14.43. In either weather leave the mirror its own
            // submission on a gentle launch. The survey never waits for
            // another camera after 96 ms or a 3 m move. Lamps are independent.
            if(!jump&&view.DesktopCockpit&&R164Course.Ready&&R164Course.PlayerStage==0&&
               R164Course.PlayerMetres<310f&&Time.unscaledTime-clock<.096f&&
               (pos-last).sqrMagnitude<9f&&Vector3.Dot(dir,axis)>.995f){
                var gridFleet=R10Fleet.Instance;
                if(gridFleet&&gridFleet.RearUpdated)return;
            }
            // In a wet city the cockpit sees only a narrow part of the hood.
            // Decouple the low-frequency environment from per-frame light
            // glints. Update immediately on a sharp turn or any teleport.
            if(!jump && view.DesktopCockpit && R171Event.City>.5f && R170Weather.Wet>.1f){
                float age=Time.unscaledTime-clock;
                float cos=Vector3.Dot(dir,axis);
                // At the start the foremost light sources move independently of the
                // scenery and still shade every frame. Keep the two auxiliary
                // cameras off the same frame during gentle steering.
                // The local sample is an environment layer at 17 m. Place
                // highlights move with the weather lights every rendered frame.
                var moved=(pos-last).sqrMagnitude;
                if(cos>.9988f && moved<.08f && age<.19f)return;
                if(cos>.995f && moved<8.41f && age<.112f)return;
                var fleet=R10Fleet.Instance;
                if(cos>.986f && fleet && fleet.RearUpdated && age<.135f && moved<15)return;
            }
            if(!jump&&view.DesktopCockpit && R171Event.City>.5f && (pos-last).sqrMagnitude<.04f&&Vector3.Dot(dir,axis)>.9998f&&Time.unscaledTime-clock<.165f)return;
            if(!jump&&(pos-last).sqrMagnitude<.0036f&&Vector3.Dot(dir,axis)>.9997f&&Time.unscaledTime-clock<.12f)return;
            // On straight sections, allow the rear view to finish first.
            // Keep a short age and motion bound, and bypass on cuts or rapid steering.
            if(!jump&&view.DesktopCockpit&&R164Course.Ready&&R164Course.PlayerStage!=0&&
               Time.unscaledTime-clock<.079f&&(pos-last).sqrMagnitude<10.24f&&
               Vector3.Dot(dir,axis)>.995f){
                var fleet=R10Fleet.Instance;
                if(fleet&&fleet.RearUpdated)return;
            }
            // NEW R14.53. Preserve the on-screen view. The 256 by 144
            // paint survey can wait for a gap between mirror submissions.
            if(!jump&&view.DesktopCockpit&&R164Course.Ready&&!R164Course.Relocated &&
               Vector3.Dot(dir,axis)>.997f){
                var fleet193=R10Fleet.Instance;
                var drift193=R168Drift.Current;
                bool loaded193=(fleet193&&fleet193.RearUpdated)||Time.unscaledDeltaTime>.014f||
                               Time.unscaledTime<rest193;
                bool ocean193=R164Course.PlayerStage==5;
                float age193=Time.unscaledTime-clock;
                float travel193=(pos-last).sqrMagnitude;
                if((!drift193||(!drift193.Active&&!drift193.Settling)) &&
                   ((ocean193&&age193<.092f&&travel193<13.69f)||
                    (loaded193&&age193<(ocean193 ? .136f : .105f)&&travel193<(ocean193?26.01f:17.64f)))){
                    Spare193++;return;
                }
            }
            // NEW R14.52. One local paint survey can last through two
            // mirror cycles in the tunnel. Keep the light uniforms live.
            if(!jump && view.DesktopCockpit && R164Course.PlayerStage==5 &&
               !R164Course.Relocated && Vector3.Dot(dir,axis)>.9975f){
                float age=Time.unscaledTime-clock;
                float travel=(pos-last).sqrMagnitude;
                var fleet=R10Fleet.Instance;
                bool loaded=OceanTunnel.OceanProximityCuller.ChangeFrame==Time.frameCount ||
                    (fleet&&fleet.RearUpdated) || Time.unscaledDeltaTime>.01667f;
                if((age<.078f&&travel<10.24f)||(loaded&&age<.11f&&travel<18.49f)){
                    Staggered192++;return;
                }
            }
            reuse=!jump&&Vector3.Dot(dir,axis)>.978f&&(pos-last).sqrMagnitude<9f&&Time.unscaledTime-clock<.18f;
            frame=Time.frameCount;clock=Time.unscaledTime;
            busy=true;
            try{
                Shader.SetGlobalTexture(OldAtlas,null);
                Shader.SetGlobalVector(OldEye,Vector4.zero);
                if(reuse){
                    historyEye=last;
                    Shader.SetGlobalVector(OldR,basisR);
                    Shader.SetGlobalVector(OldU,basisU);
                    Shader.SetGlobalVector(OldD,axis);
                    var previous=local;local=history;history=previous;
                }else Cuts++;
                Prepare(src);
                var tr=survey.transform;
                tr.SetPositionAndRotation(pos,Quaternion.LookRotation(dir,t.up));
                // Never sample the texture while it is bound for writing.
                Shader.SetGlobalTexture(Atlas,null);valid=false;Publish();
                double start193=Time.realtimeSinceStartupAsDouble;
                UniversalRenderPipeline.RenderSingleCamera(context,survey);
                if(Time.realtimeSinceStartupAsDouble-start193>.002)
                    rest193=Time.unscaledTime+.24f;
                float span=.5f/Mathf.Tan(survey.fieldOfView*Mathf.Deg2Rad*.5f);
                basisR=tr.right*(span/survey.aspect);basisU=tr.up*span;
                Shader.SetGlobalVector(Right,basisR);
                Shader.SetGlobalVector(Up,basisU);
                Shader.SetGlobalVector(Axis,dir);
                Shader.SetGlobalVector(Origin,pos);
                Shader.SetGlobalTexture(Atlas,local);
                if(reuse){
                    Shader.SetGlobalTexture(OldAtlas,history);
                    Shader.SetGlobalVector(OldEye,new Vector4(historyEye.x,historyEye.y,historyEye.z,.58f));
                    Reprojections++;
                }
                last=pos;axis=dir;Captures++;valid=true;
            }catch(System.Exception ex){
                failed=true;Release();
                Debug.LogWarning("R172 local reflection unavailable: "+ex.Message);
            }finally{busy=false;Publish();}
        }
    }
}
