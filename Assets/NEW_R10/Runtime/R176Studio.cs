using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR;
using UnityEngine.Rendering.Universal;

namespace VRRacing.Desktop
{
    // NEW R14.36. One small, shared environment for the nearest display.
    // The seven room batches and other exhibits share the same depth buffer.
    // The host car, UI, mirrors, player depth and per-eye history stay excluded.
    [DefaultExecutionOrder(2075)]
    public sealed class R176Studio : MonoBehaviour
    {
        const int Size=192;
        static readonly int Atlas=Shader.PropertyToID("_R176Atlas");
        static readonly int Anchor=Shader.PropertyToID("_R176Anchor");
        static readonly int Capture=Shader.PropertyToID("_R176Observer");
        static readonly int Face=Shader.PropertyToID("_R176Face");
        static readonly int LightPower=Shader.PropertyToID("_R176LightPower");
        R147Showroom hall;
        UniversalAdditionalCameraData cameraData;
        CameraOverrideOption original;
        bool glass;
        static readonly int GlassId=Shader.PropertyToID("_R176GlassCopy");
        public bool Refracting=>glass;
        void ShowGlass(bool open){
            if(open==glass)return;
            if(open){
                cameraData=hall.Eye.GetUniversalAdditionalCameraData();
                if(!cameraData)return;
                original=cameraData.requiresColorOption;
                cameraData.requiresColorOption=CameraOverrideOption.On;
            }else if(cameraData)cameraData.requiresColorOption=original;
            glass=open;Shader.SetGlobalFloat(GlassId,open?1:0);
        }
        MeshFilter[] parts;
        Material capture;
        readonly R177Parked neighbours=new R177Parked();
        public int NeighbourMask=>neighbours.LastMask;
        public int AllNeighbours=>neighbours.Seen;
        public int NeighbourDraws=>neighbours.Draws;
        int lastPaint=-1,painting;
        CommandBuffer cmd;
        RenderTexture visible,back;
        int slot=-1,published=-1,face;
        Vector3 origin;
        float next,signature=-1,staging,opacity;
        bool failed;
        public int Updates { get; private set; }
        public int Submitted { get; private set; }
        public int Station=>published;
        public RenderTexture Environment=>visible;
        public void Bind(R147Showroom room){
            hall=room;Shader.SetGlobalVector(Anchor,Vector4.zero);
        }
        RenderTexture Allocate(){
            var dst=new RenderTexture(Size,Size,16,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear){
                dimension=TextureDimension.Tex2DArray,volumeDepth=6,antiAliasing=1,
                useMipMap=true,autoGenerateMips=false,filterMode=FilterMode.Trilinear,
                wrapMode=TextureWrapMode.Clamp,hideFlags=HideFlags.DontSave,name="R176 gallery survey"
            };
            if(dst.Create())return dst;
            Destroy(dst);return null;
        }
        bool Prepare(){
            if(!SystemInfo.supports2DArrayTextures||SystemInfo.graphicsMemorySize<3072||
               SystemInfo.graphicsShaderLevel<35||!SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGB32))return false;
            var gallery=hall.GetComponentInChildren<R147Hall>();
            if(!gallery)return false;
            parts=gallery.GetComponentsInChildren<MeshFilter>();
            if(parts.Length!=7)return false;
            var source=parts[0].GetComponent<MeshRenderer>().sharedMaterial;
            if(!source||!source.shader||!source.shader.isSupported)return false;
            capture=new Material(source){name="R176 architectural pass",hideFlags=HideFlags.DontSave};
            capture.EnableKeyword("_R176_SURVEY");
            neighbours.Prepare(hall,gallery);
            cmd=new CommandBuffer{name="R176 one gallery face"};
            visible=Allocate();back=Allocate();
            return visible&&back;
        }
        void LateUpdate(){
            if(!hall||!hall.Eye||failed)return;
            // Display LOD is throttled to 10 Hz. Gate the capture on the transition
            // frame as well, including the in-editor visitor without an XR runtime.
            bool immersive=hall.Eye.stereoEnabled||XRSettings.isDeviceActive||R174Detail.GalleryXR||
                (hall.Garage&&hall.Garage.InVR);
#if UNITY_EDITOR
            immersive|=hall.Visitor&&hall.Visitor.Preview;
#endif
            if(hall.Loading||immersive){
                if(capture||glass)Release();
                return;
            }
            if(!hall.Book||!hall.Arrival)return;
            int chosen=-1;float best=44f;
            Vector3 eye=hall.Eye.transform.position;
            for(int i=0;i<12;i++){
                var root=hall.Book.cars[i].root;
                if(!root)continue;
                float d=(eye-root.position).sqrMagnitude;
                if(i==slot)d*=.82f;
                if(d<best){chosen=i;best=d;}
            }
            float glassDist=(eye-hall.Book.cars[0].root.position).sqrMagnitude;
            ShowGlass(chosen==0&&SystemInfo.graphicsMemorySize>=4096&&glassDist<(glass?20.25f:16f));
            if(chosen<0){
                if(slot>=0){Shader.SetGlobalVector(Anchor,Vector4.zero);opacity=0;slot=-1;}
                return;
            }
            if(!capture){
                if(!Prepare()){failed=true;Release();return;}
            }
            if(!visible.IsCreated()||!back.IsCreated()){Release();return;}
            if(slot!=chosen){
                slot=chosen;face=0;next=0;opacity=0;signature=-1;
                origin=hall.Book.cars[slot].root.position+Vector3.up*1.06f;
                Shader.SetGlobalVector(Anchor,Vector4.zero);
            }
            // Rebuild on a significant lamp transition or change of bay.
            // Six overlapping views, one per frame. Never show a partial set.
            float light=hall.Arrival.Brightness(slot);
            if(face!=0||(Time.unscaledTime>=next&&(Mathf.Abs(light-signature)>.085f||lastPaint!=neighbours.Revision))){
                if(face==0){staging=light;painting=neighbours.Revision;}
                capture.SetVector(Capture,new Vector4(origin.x,origin.y,origin.z,slot));
                capture.SetFloat(Face,face);capture.SetFloat(LightPower,staging);
                cmd.Clear();
                cmd.SetRenderTarget(back,0,CubemapFace.Unknown,face);
                cmd.ClearRenderTarget(true,true,new Color(.009f,.016f,.037f,1));
                for(int k=0;k<parts.Length;k++)
                    cmd.DrawMesh(parts[k].sharedMesh,parts[k].transform.localToWorldMatrix,capture,0,0);
                neighbours.Submit(cmd,slot,origin,face);
                if(face==5)cmd.GenerateMips(back);
                Graphics.ExecuteCommandBuffer(cmd);
                Submitted++;
                if(++face==6){
                    face=0;var temp=visible;visible=back;back=temp;
                    signature=staging;next=Time.unscaledTime+.24f;
                    published=slot;lastPaint=painting;Updates++;
                    Shader.SetGlobalTexture(Atlas,visible);
                    if(Updates==1)Debug.Log("R176 Studio active 192x192x6 batches="+parts.Length+" bay="+slot);
                }
            }
            if(slot!=published||signature<0)return;
            opacity=Mathf.MoveTowards(opacity,1,Time.unscaledDeltaTime*5);
            Shader.SetGlobalVector(Anchor,new Vector4(origin.x,origin.y,origin.z,opacity));
        }
        void Release(){
            ShowGlass(false);
            Shader.SetGlobalVector(Anchor,Vector4.zero);
            Shader.SetGlobalTexture(Atlas,null);
            neighbours.Release();
            if(cmd!=null){cmd.Release();cmd=null;}
            if(visible){visible.Release();Destroy(visible);}
            if(back){back.Release();Destroy(back);}
            if(capture)Destroy(capture);
            visible=null;back=null;capture=null;
            published=slot=-1;opacity=0;face=0;
        }
        void OnDisable(){Release();}
    }
}
