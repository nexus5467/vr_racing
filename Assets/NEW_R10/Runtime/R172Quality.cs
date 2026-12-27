using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.InputSystem;
#if UNITY_STANDALONE_WIN && ENABLE_NVIDIA
using NV=UnityEngine.NVIDIA;
#endif

namespace VRRacing.Desktop
{
    // NEW R14.32. Only the desktop driver camera may opt into DLSS.
    // Native is the default. Never rescale mirrors, the gallery or an XR eye.
    [DefaultExecutionOrder(1730)]
    public sealed class R172Quality : MonoBehaviour
    {
        public static bool Ultra=>R160Quality.Tier==3;
        public static R172Quality Current {get;private set;}
        public int Selection {get;private set;}
        public bool Confirmed {get;private set;}
        public int SourceW {get;private set;}
        public int SourceH {get;private set;}
        public int OutputW {get;private set;}
        public int OutputH {get;private set;}
        public int Samples {get;private set;}
        public string State {get;private set;}="Native";
        const string Key="VRRacing.R172.Upscale";
        static readonly string[] Modes={"Native","DLSS Quality","DLSS Balanced","DLSS Performance"};
        static readonly AdvancedUpscalingFilterOption[] NvOnly={AdvancedUpscalingFilterOption.DLSS};
        R160Quality detail;
        XrViewDirector view;
        UniversalRenderPipelineAsset pipe;
        UniversalAdditionalCameraData extra;
        Camera eye;
        AdvancedUpscalingFilterOption[] saved;
        bool captured,xr,first=true,post,originalDlss,custom,attributes,automatic,ms,scale,optimal;
        int originalSamples,frames,want;
        uint quality;
        LayerMask originalVolume;
        float originalScale;
        AnisotropicFiltering aniso;
        int prior=-1;
        bool isolated;
#if UNITY_STANDALONE_WIN && ENABLE_NVIDIA
        NV.GraphicsDevice device;
        NV.GraphicsDeviceDebugView debug;
#endif
        public void Bind(XrViewDirector director,R160Quality owner){
            view=director;detail=owner;Current=this;
            isolated=R164Race.Isolated;
            want=isolated?0:Mathf.Clamp(PlayerPrefs.GetInt(Key,0),0,3);
            aniso=QualitySettings.anisotropicFiltering;
            RenderPipelineManager.endCameraRendering+=Rendered;
        }
        void Update(){
            if(!view)return;
            if(prior!=R160Quality.Tier){
                prior=R160Quality.Tier;
                QualitySettings.anisotropicFiltering=Ultra&&!view.XrActive?AnisotropicFiltering.ForceEnable:aniso;
            }
            if(first||eye!=view.ActiveCamera||xr!=view.XrActive||pipe!=GraphicsSettings.currentRenderPipeline){
                first=false;
                Restore();
                xr=view.XrActive;eye=view.ActiveCamera;pipe=GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
                Configure(xr?0:want,false);
            }
            var k=Keyboard.current;
            if(k!=null&&k.uKey.wasPressedThisFrame&&Time.timeScale>0){
                if(xr){detail.Notify("VR   /   Native");return;}
                Configure((Selection+1)%Modes.Length,true);
            }
        }
        public void Configure(int mode,bool remember){
            Restore();
            mode=Mathf.Clamp(mode,0,3);
            if(!eye||!pipe||!view||view.XrActive||eye.stereoEnabled){Native("Native");return;}
            want=mode;
            if(mode==0)Native("Native");
            else{
#if UNITY_STANDALONE_WIN && ENABLE_NVIDIA
                try{
                    device=NV.GraphicsDevice.device;
                    if(!NV.NVUnityPlugin.IsLoaded()||device==null||!device.IsFeatureAvailable(NV.GraphicsDeviceFeature.DLSS)){
                        Fail("unavailable");return;
                    }
                    extra=eye.GetUniversalAdditionalCameraData();
                    if(extra.renderType!=CameraRenderType.Base||(extra.cameraStack!=null&&extra.cameraStack.Count>0)){Fail("camera stack");return;}
                    NV.DLSSQuality q=mode==1?NV.DLSSQuality.MaximumQuality:mode==2?NV.DLSSQuality.Balanced:NV.DLSSQuality.MaximumPerformance;
                    if(!device.GetOptimalSettings((uint)eye.pixelWidth,(uint)eye.pixelHeight,q,out var size)||size.outRenderWidth==0||size.outRenderWidth>=eye.pixelWidth){
                        Fail("unsupported resolution");return;
                    }
                    originalSamples=pipe.msaaSampleCount;originalScale=pipe.renderScale;
                    saved=pipe.advancedUpscalingFilterList;optimal=pipe.DLSSUseOptimalSettings;
                    originalVolume=extra.volumeLayerMask;
                    post=extra.renderPostProcessing;originalDlss=extra.allowDeepLearningSuperSampling;
                    custom=extra.deepLearningSuperSamplingUseCustomQualitySettings;
                    quality=extra.deepLearningSuperSamplingQuality;
                    attributes=extra.deepLearningSuperSamplingUseCustomAttributes;
                    automatic=extra.deepLearningSuperSamplingUseOptimalSettings;
                    ms=eye.allowMSAA;scale=eye.allowDynamicResolution;
                    captured=true;pipe.msaaSampleCount=1;pipe.renderScale=1;
                    eye.allowMSAA=false;eye.allowDynamicResolution=false;
                    // Keep the same look as the no-post native camera. URP needs
                    // the post chain for temporal upscaling, not the disabled
                    // track's blue grading volume.
                    if(!post)extra.volumeLayerMask=0;
                    extra.renderPostProcessing=true;
                    extra.allowDeepLearningSuperSampling=true;
                    extra.deepLearningSuperSamplingUseCustomQualitySettings=true;
                    extra.deepLearningSuperSamplingQuality=(uint)q;
                    extra.deepLearningSuperSamplingUseCustomAttributes=true;
                    extra.deepLearningSuperSamplingUseOptimalSettings=true;
                    pipe.advancedUpscalingFilterList=NvOnly;pipe.DLSSUseOptimalSettings=true;
                    debug=device.CreateDebugView();
                    if(!pipe.DLSSEnabled||debug==null){Fail("pass unavailable");return;}
                    Selection=mode;State=Modes[mode]+" / checking";
                    frames=0;
                    Debug.Log($"R172 DLSS requested={mode} recommended={size.outRenderWidth}x{size.outRenderHeight} screen={eye.pixelWidth}x{eye.pixelHeight}");
                }catch(System.Exception ex){Fail(ex.GetType().Name);return;}
#else
                Fail("module unavailable");return;
#endif
            }
            if(remember){
                Save();
                detail.Notify("U   /   "+State);
            }
        }
        void Native(string state){
            Selection=0;Confirmed=false;State=state;
            SourceW=OutputW=eye?eye.pixelWidth:0;SourceH=OutputH=eye?eye.pixelHeight:0;
        }
        void Save(){
            if(!isolated){PlayerPrefs.SetInt(Key,Selection);PlayerPrefs.Save();}
        }
        void Fail(string reason){
            Restore();want=0;
            Native("Native / "+reason);
            if(detail)detail.Notify(State);
            Debug.LogWarning("R172 DLSS fallback "+reason);
        }
        void Rendered(ScriptableRenderContext ctx,Camera cam){
            if(cam!=eye||!cam||!view||view.XrActive)return;
            // Windows can change the swap-chain size after the camera is initialised.
            if(!captured){
                if(Selection==0){SourceW=OutputW=cam.pixelWidth;SourceH=OutputH=cam.pixelHeight;}
                return;
            }
#if UNITY_STANDALONE_WIN && ENABLE_NVIDIA
            if(++frames%8!=0||Confirmed&&frames%120!=0)return;
            try{
                device.UpdateDebugView(debug);
                var infos=debug.dlssFeatureInfos;
                if(infos!=null)foreach(var info in infos){
                    var n=info.initData;
                    if(!info.validFeature||n.quality!=(NV.DLSSQuality)extra.deepLearningSuperSamplingQuality||
                       n.outputRTWidth!=cam.pixelWidth||n.outputRTHeight!=cam.pixelHeight)continue;
                    int w=(int)info.execData.subrectWidth,h=(int)info.execData.subrectHeight;
                    if(w<=0||h<=0){w=(int)n.inputRTWidth;h=(int)n.inputRTHeight;}
                    if(w<=0||w>=n.outputRTWidth||h<=0||h>=n.outputRTHeight)continue;
                    bool resized=SourceW!=w||SourceH!=h||OutputW!=(int)n.outputRTWidth||OutputH!=(int)n.outputRTHeight;
                    SourceW=w;SourceH=h;OutputW=(int)n.outputRTWidth;OutputH=(int)n.outputRTHeight;
                    Samples++;
                    if(!Confirmed||resized){
                        State=Modes[Selection]+"  "+w+"x"+h+" > "+OutputW+"x"+OutputH;
                        Confirmed=true;detail.Notify(State);
                        Debug.Log($"R172 NGX valid=True mode={Selection} input={SourceW}x{SourceH} output={OutputW}x{OutputH} frame={frames}");
                    }
                    return;
                }
                if(frames>=72)Fail("unconfirmed");
            }catch(System.Exception ex){Fail(ex.GetType().Name);}
#endif
        }
        void Restore(){
#if UNITY_STANDALONE_WIN && ENABLE_NVIDIA
            if(debug!=null&&device!=null)device.DeleteDebugView(debug);
            debug=null;device=null;
#endif
            if(!captured)return;
            if(pipe){
                pipe.advancedUpscalingFilterList=saved;pipe.DLSSUseOptimalSettings=optimal;
                pipe.msaaSampleCount=originalSamples;pipe.renderScale=originalScale;
            }
            if(eye){eye.allowMSAA=ms;eye.allowDynamicResolution=scale;}
            if(extra){
                extra.volumeLayerMask=originalVolume;
                extra.renderPostProcessing=post;extra.allowDeepLearningSuperSampling=originalDlss;
                extra.deepLearningSuperSamplingUseCustomQualitySettings=custom;
                extra.deepLearningSuperSamplingQuality=quality;
                extra.deepLearningSuperSamplingUseCustomAttributes=attributes;
                extra.deepLearningSuperSamplingUseOptimalSettings=automatic;
            }
            captured=false;Confirmed=false;Selection=0;
        }
        void OnDisable(){
            RenderPipelineManager.endCameraRendering-=Rendered;
            Restore();QualitySettings.anisotropicFiltering=aniso;
            if(Current==this)Current=null;
        }
    }
}
