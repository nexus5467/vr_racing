using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace VRRacing
{
    /// <summary>
    /// Planar rear-view mirror rendered from the driver's eye position.
    /// Off/Mono/Stereo modes, clarity tiers and gaze-dependent update rate come from RacingSettings.
    /// </summary>
    public class RearViewMirror : MonoBehaviour
    {
        static readonly Vector2Int[] ClaritySizes =
        {
            new Vector2Int(384, 128),
            new Vector2Int(640, 214),
            new Vector2Int(960, 320)
        };

        [SerializeField] RacingSettings settings;
        [SerializeField] XrViewDirector viewDirector;
        [SerializeField] Camera eyeCamera;
        [SerializeField] Renderer mirrorRenderer;
        [Tooltip("Renderers hidden while the mirror renders; usually the player vehicle.")]
        [SerializeField] Transform hideRenderersRoot;
        [Tooltip("Layer excluded from the reflection camera. The mirror quad and the world HUD canvas live here.")]
        [SerializeField] int mirrorLayer = 5;
        [SerializeField] float fieldOfView = 70f;
        [SerializeField] float nearClip = 0.05f;
        [SerializeField] float farClip = 350f;
        [Tooltip("PCVR 性能上限：即使场景序列化保留旧值 3000m，后视镜最远渲染距离也会被限制在此值内。")]
        [SerializeField] float maxMirrorFarClip = 400f;
        [Tooltip("注视后视镜时的最小刷新间隔（秒，默认 ~45Hz，0 表示每帧刷新）。")]
        [SerializeField] float centerUpdateInterval = 0.022f;

        static readonly int LeftTexId = Shader.PropertyToID("_LeftTex");
        static readonly int RightTexId = Shader.PropertyToID("_RightTex");

        readonly List<Renderer> hiddenRenderers = new List<Renderer>();
        readonly Plane[] frustumPlanes = new Plane[6];

        Camera leftCamera;
        Camera rightCamera;
        readonly RenderTexture[] leftTextures = new RenderTexture[3];
        readonly RenderTexture[] rightTextures = new RenderTexture[3];
        Material material;
        float nextPeripheralUpdate;
        float nextCenterUpdate;
        bool isRenderingMirror;

        public RacingSettings Settings
        {
            get => settings;
            set => settings = value;
        }

        public void SetHiddenRoot(Transform root)
        {
            hideRenderersRoot = root;
            CacheHiddenRenderers();
        }

        void Awake()
        {
            if (mirrorRenderer == null)
                mirrorRenderer = GetComponent<Renderer>();
            if (mirrorRenderer != null)
            {
                mirrorRenderer.enabled = true;
                material = mirrorRenderer.material;
            }

            CacheHiddenRenderers();
        }

        void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
        }

        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
        }

        void OnBeginCameraRendering(ScriptableRenderContext context, Camera renderingCamera)
        {
            if (isRenderingMirror)
                return;

            MirrorMode mode = settings != null ? settings.MirrorMode : MirrorMode.Off;
            bool visibleMode = mode != MirrorMode.Off;

            if (mirrorRenderer != null && mirrorRenderer.enabled != visibleMode)
                mirrorRenderer.enabled = visibleMode;
            if (!visibleMode)
                return;

            // 桌面追尾视角看不到座舱内后视镜，直接跳过渲染省出 2 次额外相机提交
            if (viewDirector != null && !viewDirector.XrActive && !viewDirector.DesktopCockpit)
                return;

            Camera source = ResolveCamera();
            if (source == null || renderingCamera != source || material == null)
                return;

            if (!IsVisible(source))
                return;

            bool mono = mode == MirrorMode.Mono;
            int clarity = settings != null ? (int)settings.MirrorClarity : (int)MirrorClarity.Medium;
            bool peripheral = !mono && IsPeripheral(source);
            int tier = peripheral ? Mathf.Max(0, clarity - 1) : clarity;

            if (peripheral)
            {
                float interval = settings != null ? settings.MirrorPeripheralInterval : 0.05f;
                if (Time.unscaledTime < nextPeripheralUpdate)
                    return;
                nextPeripheralUpdate = Time.unscaledTime + Mathf.Max(0f, interval);
            }
            else if (centerUpdateInterval > 0f)
            {
                if (Time.unscaledTime < nextCenterUpdate)
                    return;
                nextCenterUpdate = Time.unscaledTime + centerUpdateInterval;
            }

            EnsureCameras();
            EnsureTextures(tier, mono);

            RenderTexture left = leftTextures[tier];
            RenderTexture right = mono ? leftTextures[tier] : rightTextures[tier];
            if (left == null || right == null)
                return;

            float ipd = settings != null ? settings.MirrorIpd : 0.064f;

            isRenderingMirror = true;
            HideVehicle(true);
            try
            {
                RenderEye(context, leftCamera, source, -ipd * 0.5f, left);
                if (!mono)
                    RenderEye(context, rightCamera, source, ipd * 0.5f, right);
            }
            finally
            {
                HideVehicle(false);
                isRenderingMirror = false;
            }

            material.SetTexture(LeftTexId, left);
            material.SetTexture(RightTexId, right);
        }

        Camera ResolveCamera()
        {
            if (viewDirector != null)
            {
                Camera active = viewDirector.ActiveCamera;
                if (active != null)
                    return active;
            }

            if (eyeCamera != null)
                return eyeCamera;

            return Camera.main;
        }

        bool IsVisible(Camera source)
        {
            if (mirrorRenderer == null)
                return true;

            GeometryUtility.CalculateFrustumPlanes(source, frustumPlanes);
            return GeometryUtility.TestPlanesAABB(frustumPlanes, mirrorRenderer.bounds);
        }

        bool IsPeripheral(Camera source)
        {
            if (mirrorRenderer == null)
                return false;

            float centerAngle = settings != null ? settings.MirrorCenterAngle : 20f;
            Vector3 toMirror = mirrorRenderer.bounds.center - source.transform.position;
            return Vector3.Angle(source.transform.forward, toMirror) > centerAngle;
        }

        void EnsureCameras()
        {
            if (leftCamera == null)
                leftCamera = CreateCamera("Mirror Camera Left");
            if (rightCamera == null)
                rightCamera = CreateCamera("Mirror Camera Right");
        }

        Camera CreateCamera(string cameraName)
        {
            var cameraObject = new GameObject(cameraName);
            cameraObject.transform.SetParent(transform, false);
            cameraObject.layer = gameObject.layer;

            var cameraComponent = cameraObject.AddComponent<Camera>();
            cameraComponent.enabled = false;
            cameraComponent.stereoTargetEye = StereoTargetEyeMask.None;
            cameraComponent.allowHDR = false;
            cameraComponent.allowMSAA = false;
            cameraComponent.nearClipPlane = nearClip;
            cameraComponent.farClipPlane = Mathf.Min(farClip, Mathf.Max(50f, maxMirrorFarClip));
            cameraComponent.fieldOfView = fieldOfView;
            cameraComponent.cullingMask = ~(1 << mirrorLayer);

            var data = cameraComponent.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = false;
            data.renderShadows = false;
            data.antialiasing = AntialiasingMode.None;
            data.requiresDepthTexture = false;
            data.requiresColorTexture = false;

            return cameraComponent;
        }

        void EnsureTextures(int tier, bool mono)
        {
            if (leftTextures[tier] == null)
                leftTextures[tier] = CreateTexture($"MirrorRT_L_{tier}", ClaritySizes[tier]);

            if (!mono && rightTextures[tier] == null)
                rightTextures[tier] = CreateTexture($"MirrorRT_R_{tier}", ClaritySizes[tier]);
        }

        RenderTexture CreateTexture(string textureName, Vector2Int textureSize)
        {
            var texture = new RenderTexture(textureSize.x, textureSize.y, 24, RenderTextureFormat.Default)
            {
                name = textureName,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                antiAliasing = 1
            };
            texture.Create();
            return texture;
        }

        void RenderEye(ScriptableRenderContext context, Camera mirrorCamera, Camera source, float eyeOffset, RenderTexture target)
        {
            if (mirrorCamera == null)
                return;

            Transform sourceTransform = source.transform;
            Vector3 eyePosition = sourceTransform.position + sourceTransform.right * eyeOffset;
            Quaternion eyeRotation = sourceTransform.rotation;

            Vector3 mirrorPosition = transform.position;
            Vector3 mirrorNormal = -transform.forward;

            float distance = Vector3.Dot(eyePosition - mirrorPosition, mirrorNormal);
            Vector3 reflectedPosition = eyePosition - 2f * distance * mirrorNormal;
            Vector3 reflectedForward = Vector3.Reflect(eyeRotation * Vector3.forward, mirrorNormal);
            Vector3 reflectedUp = Vector3.Reflect(eyeRotation * Vector3.up, mirrorNormal);
            Quaternion reflectedRotation = Quaternion.LookRotation(reflectedForward, reflectedUp);

            mirrorCamera.targetTexture = target;
            mirrorCamera.transform.SetPositionAndRotation(reflectedPosition, reflectedRotation);
            mirrorCamera.fieldOfView = fieldOfView;
            mirrorCamera.farClipPlane = Mathf.Min(farClip, Mathf.Max(50f, maxMirrorFarClip));
            mirrorCamera.aspect = target.width / (float)target.height;
            mirrorCamera.ResetProjectionMatrix();

            Vector4 clipPlane = CameraSpacePlane(mirrorCamera, mirrorPosition, mirrorNormal);
            mirrorCamera.projectionMatrix = mirrorCamera.CalculateObliqueMatrix(clipPlane);
            UniversalRenderPipeline.RenderSingleCamera(context, mirrorCamera);
        }

        static Vector4 CameraSpacePlane(Camera cameraComponent, Vector3 position, Vector3 normal)
        {
            const float offset = 0.01f;
            Matrix4x4 worldToCamera = cameraComponent.worldToCameraMatrix;
            Vector3 offsetPosition = position + normal * offset;
            Vector3 cameraPosition = worldToCamera.MultiplyPoint(offsetPosition);
            Vector3 cameraNormal = worldToCamera.MultiplyVector(normal).normalized;
            return new Vector4(
                cameraNormal.x, cameraNormal.y, cameraNormal.z,
                -Vector3.Dot(cameraPosition, cameraNormal));
        }

        void CacheHiddenRenderers()
        {
            hiddenRenderers.Clear();
            if (hideRenderersRoot == null)
                return;

            foreach (Renderer childRenderer in hideRenderersRoot.GetComponentsInChildren<Renderer>(true))
            {
                if (childRenderer != null && childRenderer.enabled)
                    hiddenRenderers.Add(childRenderer);
            }
        }

        void HideVehicle(bool hidden)
        {
            for (int i = 0; i < hiddenRenderers.Count; i++)
            {
                Renderer childRenderer = hiddenRenderers[i];
                if (childRenderer != null)
                    childRenderer.enabled = !hidden;
            }
        }

        void OnDestroy()
        {
            for (int i = 0; i < leftTextures.Length; i++)
            {
                ReleaseTexture(leftTextures[i]);
                ReleaseTexture(rightTextures[i]);
                leftTextures[i] = null;
                rightTextures[i] = null;
            }

            if (material != null)
                Destroy(material);
        }

        static void ReleaseTexture(RenderTexture texture)
        {
            if (texture == null)
                return;

            texture.Release();
            Destroy(texture);
        }
    }
}
