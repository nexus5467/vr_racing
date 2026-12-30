using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Rendering;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public class HollowRiftTeleportVR : MonoBehaviour
{
    [Header("触发设置")]
    [Tooltip("留空会自动寻找场景里的 Player Car 或主相机")]
    public Transform playerTransform;
    [Tooltip("靠近裂隙多近时触发传送（米）")]
    public float triggerDistance = 3.5f;
    [Tooltip("Play 模式下按此按键可直接原地试跑传送特效")]
    public KeyCode testHotkey = KeyCode.T;

    [Header("裂隙前摇与爆发联动")]
    [Tooltip("前摇蓄力时微微收缩的比例")]
    public float chargeShrinkScale = 0.85f;
    [Tooltip("爆发时瞬间扩张的倍数")]
    public float expandScaleMultiplier = 2.4f;
    public float expandBoilSpeed = 4.2f;

    [Header("节奏时长（秒）")]
    [Tooltip("对齐原版 5 帧节奏，推荐 0.95 ~ 1.05 秒")]
    public float transitionDuration = 1.0f;
    public float blackHoldDuration = 0.25f;
    public float fadeOutDuration = 0.45f;

    [Header("传送目的地（二选一，都留空则仅播放特效）")]
    public string targetSceneName = "";
    public Transform teleportDestination;
    [Tooltip("同场景赛车门。保留黑屏瞬间沿路面运动的速率，按出口方向驶出。原有门默认停车。")]
    public bool preserveRoadSpeed = false;
    public UnityEvent onTeleportBlackout;

    [Header("着色器引用（可选，留空自动查找并由 BuildTools 保底收录）")]
    [SerializeField] private Shader teleportOverlayShader;

    private bool _isPlaying;
    // Do not move the player between a portal's entry and release.
    static HollowRiftTeleportVR activePass;
    internal static bool InTransit => activePass && activePass._isPlaying;
    private Material _overlayMat;
    private GameObject _overlayQuad;
    private Material _riftCoreMat;
    private Vector3 _initialScale;
    private float _initialBoilSpeed = 1.85f;
    private float _initialBoilAmp = 1.25f;
    private VRRacing.XrViewDirector _viewDirector;
    private float _nextPlayerFindTime;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    private Key _mappedTestKey = Key.T;
#endif

    private static readonly int PropProgress = Shader.PropertyToID("_Progress");
    private static readonly int PropBlackout = Shader.PropertyToID("_Blackout");
    private static readonly int PropSpeed = Shader.PropertyToID("_Speed");
    private static readonly int PropBoilAmp = Shader.PropertyToID("_BoilAmplitude");

    private void OnEnable()
    {
        VRRacing.PlayerVehicleSwitcher.PlayerVehicleChanged += OnPlayerVehicleChanged;
    }

    private Rigidbody cityArrival;
    internal bool CityGate { get; private set; }
    // NEW R14.45. The short city approach ends against a safety wall.
    // Preserve only forward travel observed on entry. Brakes keep authority
    // through the cover, and the generic deep gate keeps its existing policy.
    float rollingExit;
    PG.CarController gateDriver;
    Camera coverCamera;
    bool softCover;
    static readonly int PropComfort = Shader.PropertyToID("_ComfortPass");
    bool SoftView()
    {
        var ride = VRRacing.Desktop.R161Flight.Current;
        var race = VRRacing.Desktop.R164Race.Current;
        return ((_viewDirector && _viewDirector.XrActive) || (race && race.ContactProtected)) &&
               (!ride || ride.Mode != 0);
    }

    // NEW R14.49. During the short expansion the same translucent
    // portal can cover millions of desktop pixels. Limit only its procedural
    // field and the cloud overlay. Geometry, motion and the scene stay native.
    static readonly int FieldId = Shader.PropertyToID("_R189Field");
    static readonly int WindowId = Shader.PropertyToID("_R189Window");
    Transform fieldOrigin;
    RenderTexture coreField, skyField;
    bool fieldBound;
    int fieldFrames;
    static RenderTexture MakeField(int w, int h)
    {
        var tex = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGBHalf,
                                             RenderTextureReadWrite.Linear, 1);
        if (!tex.IsCreated()) tex.Create();
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;
        return tex;
    }

    static void UnbindField(Material mat, ref RenderTexture texture)
    {
        if (texture == null) return;
        if (mat)
        {
            mat.SetVector(WindowId, Vector4.zero);
            mat.SetTexture(FieldId, null);
        }
        RenderTexture.ReleaseTemporary(texture);
        texture = null;
    }

    void EndFields()
    {
        if (fieldBound) RenderPipelineManager.beginCameraRendering -= PrepareFields;
        fieldBound = false;
        UnbindField(_riftCoreMat, ref coreField);
        UnbindField(_overlayMat, ref skyField);
        if (fieldFrames > 0)
        {
            VRRacing.Desktop.R161Trace.End("gate.fields", VRRacing.Desktop.R161Trace.Now, fieldFrames);
            fieldFrames = 0;
        }
    }

    void StartFields()
    {
        EndFields();
        if (!coverCamera || softCover || coverCamera.stereoEnabled || (_viewDirector && _viewDirector.XrActive))
            return;
        int paths = (!_riftCoreMat || !fieldOrigin ? 1 : _riftCoreMat.passCount<2 ? 2 : 0)
                    | (_overlayMat.passCount<2 ? 4 : 0)
                    | (!SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBHalf) ? 8 : 0);
        VRRacing.Desktop.R161Trace.End("gate.paths", VRRacing.Desktop.R161Trace.Now, paths);
        if (paths != 0) return;
        RenderPipelineManager.beginCameraRendering += PrepareFields;
        fieldBound = true;
    }

    static void WriteField(CommandBuffer cmd, Material mat, RenderTexture target, Vector4 state)
    {
        mat.SetVector(WindowId, state);
        cmd.SetRenderTarget(target, RenderBufferLoadAction.DontCare, RenderBufferStoreAction.Store);
        cmd.DrawProcedural(Matrix4x4.identity, mat, 1, MeshTopology.Triangles, 3);
    }

    void PrepareFields(ScriptableRenderContext context, Camera camera)
    {
        if (camera != coverCamera) return;
        if (softCover || camera.stereoEnabled || (_viewDirector && _viewDirector.XrActive) ||
            !fieldOrigin || !_riftCoreMat || !_overlayMat)
        {
            EndFields();
            return;
        }
        if (camera.pixelHeight < 1000)
        {
            if (coreField) EndFields();
            return;
        }
        float aspect = (float)camera.pixelWidth / Mathf.Max(1,camera.pixelHeight);
        if (!coreField) coreField = MakeField(896,896);
        if (!skyField) skyField = MakeField(Mathf.Clamp(Mathf.RoundToInt(aspect*720),640,1920),720);
        if (!coreField || !skyField || !coreField.IsCreated() || !skyField.IsCreated())
        {
            EndFields();
            return;
        }
        var dir = (fieldOrigin.position - camera.transform.position).normalized;
        var state = new Vector4(Mathf.Atan2(dir.x,dir.z)*.25f, dir.y*.35f, aspect, 1f);
        var cmd = CommandBufferPool.Get("R189 Portal fields");
        var previous = RenderTexture.active;
        try
        {
            WriteField(cmd, _riftCoreMat, coreField, state);
            WriteField(cmd, _overlayMat, skyField, state);
            Graphics.ExecuteCommandBuffer(cmd);
            _riftCoreMat.SetTexture(FieldId, coreField);
            _overlayMat.SetTexture(FieldId, skyField);
            fieldFrames++;
        }
        finally
        {
            RenderTexture.active = previous;
            CommandBufferPool.Release(cmd);
        }
    }

    static float EntryCarry(float roadForward, float carForward, bool soft)
    {
        float travel = Mathf.Max(0f, Mathf.Min(roadForward, carForward));
        return Mathf.Min(soft ? 9f : 12f, .65f * travel);
    }

    void RestoreGate()
    {
        if (_initialScale != Vector3.zero) transform.localScale = _initialScale;
        if (!_riftCoreMat) return;
        if (_riftCoreMat.HasProperty(PropSpeed)) _riftCoreMat.SetFloat(PropSpeed, _initialBoilSpeed);
        if (_riftCoreMat.HasProperty(PropBoilAmp)) _riftCoreMat.SetFloat(PropBoilAmp, _initialBoilAmp);
    }

    void LateUpdate()
    {
        if (!_isPlaying || !_overlayQuad || !_overlayQuad.activeSelf) return;
        // A desktop/XR switch during the fade can disable the old camera.
        var cam = ResolveActiveCamera();
        if (cam && (cam != coverCamera || softCover != SoftView()))
        {
            EndFields();
            EnsureVROverlay();
            if (_overlayMat && _overlayMat.GetFloat(PropProgress)>0f && _overlayMat.GetFloat(PropBlackout)<=0f)
                StartFields();
        }
    }
    // Limit forward and lateral drift only inside this already committed gate.
    // The wall beyond the deck would otherwise dent the car before blackout.
    private void FixedUpdate()
    {
        if (!cityArrival) return;
        if (playerTransform != cityArrival.transform)
        {
            cityArrival = null;
            return;
        }
        var input = gateDriver ? gateDriver.CarControl : null;
        if (input != null)
        {
            float braking = input.HandBrake ? 1f : Mathf.Clamp01(input.BrakeReverse);
            rollingExit = Mathf.MoveTowards(rollingExit, 0f, braking * 14f * Time.fixedDeltaTime);
        }
        Vector3 axis = transform.forward;
        float left = 5f - Vector3.Dot(cityArrival.position - transform.position, axis);
        float limit = Mathf.Max(0f, left) / Mathf.Max(.18f, 2f * Time.fixedDeltaTime);
        Vector3 velocity = cityArrival.velocity;
        float closing = Vector3.Dot(velocity, axis);
        if (closing > limit) velocity -= axis * (closing - limit);
        Vector3 right=transform.right;
        float side=Vector3.Dot(cityArrival.position-transform.position,right);
        float slide=Vector3.Dot(velocity,right);
        // Reserve the outside of the deck for the swept corners of a yawed car.
        float desired=Mathf.Clamp(-side*.65f,-4f,4f);
        float bounded=Mathf.Lerp(slide,desired,1f-Mathf.Exp(-10f*Time.fixedDeltaTime));
        float scale=Mathf.Max(.17f,2f*Time.fixedDeltaTime);
        float width=Mathf.Max(7.1f,Mathf.Abs(side));
        bounded=Mathf.Clamp(bounded,(-width-side)/scale,(width-side)/scale);
        cityArrival.velocity=velocity+right*(bounded-slide);
        cityArrival.angularVelocity*=Mathf.Exp(-6f*Time.fixedDeltaTime);
    }

    private void OnDisable()
    {
        EndFields();
        if (_isPlaying)
        {
            StopAllCoroutines();
            if (_overlayQuad) _overlayQuad.SetActive(false);
            RestoreGate();
            _isPlaying = false;
        }
        cityArrival = null;
        gateDriver = null;
        rollingExit = 0f;
        if (activePass == this) activePass = null;
        VRRacing.PlayerVehicleSwitcher.PlayerVehicleChanged -= OnPlayerVehicleChanged;
    }

    private void OnPlayerVehicleChanged(PG.CarController car)
    {
        if (car != null) playerTransform = car.transform;
    }

    private void Start()
    {
        _initialScale = transform.localScale;
        CityGate = !preserveRoadSpeed && teleportDestination &&
            teleportDestination.name == "Portal_Destination_SpiralStart" && string.IsNullOrEmpty(targetSceneName);
        _viewDirector = FindObjectOfType<VRRacing.XrViewDirector>();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (!Enum.TryParse(testHotkey.ToString(), true, out _mappedTestKey))
            _mappedTestKey = Key.T;
#endif

        Transform core = transform.Find("RiftCore_Billboard");
        if (core != null)
        {
            var r = core.GetComponent<Renderer>();
            if (r != null)
            {
                fieldOrigin = core;
                _riftCoreMat = r.material;
                if (_riftCoreMat.HasProperty(PropSpeed)) _initialBoilSpeed = _riftCoreMat.GetFloat(PropSpeed);
                if (_riftCoreMat.HasProperty(PropBoilAmp)) _initialBoilAmp = _riftCoreMat.GetFloat(PropBoilAmp);
            }
        }

        if (playerTransform == null)
        {
            GameObject car = GameObject.Find("Player Car");
            if (car != null) playerTransform = car.transform;
        }
    }

    private void Update()
    {
        if (_isPlaying) return;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (testHotkey != KeyCode.None && Keyboard.current != null &&
            Keyboard.current[_mappedTestKey].wasPressedThisFrame)
        {
            TriggerTeleport();
            return;
        }
#endif

        if (playerTransform == null && Time.unscaledTime >= _nextPlayerFindTime)
        {
            _nextPlayerFindTime = Time.unscaledTime + 0.5f;
            GameObject car = GameObject.Find("Player Car");
            if (car != null) playerTransform = car.transform;
        }

        Transform target = playerTransform != null ? playerTransform : (Camera.main != null ? Camera.main.transform : null);
        if (target != null && Vector3.Distance(transform.position, target.position) <= triggerDistance)
        {
            TriggerTeleport();
        }
    }

    [ContextMenu("Test Trigger Teleport")]
    public void TriggerTeleport()
    {
        if (!_isPlaying)
            StartCoroutine(TeleportSequence());
    }

    private Camera ResolveActiveCamera()
    {
        if (_viewDirector == null)
            _viewDirector = FindObjectOfType<VRRacing.XrViewDirector>();
        if (_viewDirector != null && _viewDirector.ActiveCamera != null)
            return _viewDirector.ActiveCamera;
        if (Camera.main != null)
            return Camera.main;
        return FindObjectOfType<Camera>();
    }

    private void EnsureVROverlay()
    {
        Camera cam = ResolveActiveCamera();
        if (cam == null) return;

        if (_overlayMat == null)
        {
            Shader shader = teleportOverlayShader != null
                ? teleportOverlayShader
                : Shader.Find("Custom/URP/HollowTeleportVR");
            if (shader == null)
            {
                Debug.LogError("未找到 Shader: Custom/URP/HollowTeleportVR");
                return;
            }
            _overlayMat = new Material(shader);
        }

        if (_overlayQuad == null)
        {
            _overlayQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            _overlayQuad.name = "VR_HollowTeleportOverlay";
            Destroy(_overlayQuad.GetComponent<Collider>());

            var renderer = _overlayQuad.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = _overlayMat;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.allowOcclusionWhenDynamic = false;
        }

        coverCamera = cam;
        softCover = SoftView();
        _overlayMat.SetFloat(PropComfort, softCover ? 1f : 0f);
        // Cover the world-space timing board during the cut as well.
        _overlayMat.renderQueue = softCover ? 4999 : -1;
        _overlayQuad.GetComponent<MeshRenderer>().sortingOrder = softCover ? 32760 : 0;
        _overlayQuad.layer = (cam.cullingMask & (1 << 5)) != 0 ? 5 : 0;
        _overlayQuad.transform.SetParent(cam.transform, false);
        _overlayQuad.transform.localPosition = new Vector3(0f, 0f, Mathf.Max(cam.nearClipPlane + 0.25f, 0.35f));
        _overlayQuad.transform.localRotation = Quaternion.identity;
        _overlayQuad.transform.localScale = new Vector3(2.8f, 2.8f, 1f);
        _overlayQuad.SetActive(true);

    }

    private IEnumerator TeleportSequence()
    {
        _isPlaying = true;
        activePass = this;
        Transform enteringPlayer = playerTransform;
        EnsureVROverlay();
        if (!_overlayQuad || !_overlayQuad.activeInHierarchy || !_overlayMat)
        {
            if (_overlayQuad) _overlayQuad.SetActive(false);
            _isPlaying = false;
            yield break;
        }

        if (CityGate && enteringPlayer)
        {
            cityArrival = enteringPlayer.GetComponent<Rigidbody>();
            gateDriver = enteringPlayer.GetComponent<PG.CarController>();
            rollingExit = 0f;
            if (cityArrival && !cityArrival.isKinematic)
            {
                Vector3 v = cityArrival.velocity;
                rollingExit = EntryCarry(Vector3.Dot(v,transform.forward),
                    Vector3.Dot(v,enteringPlayer.forward),softCover);
            }
            if (teleportDestination)
                VRRacing.Desktop.R09Detail.PrepareArrival(teleportDestination.position,transitionDuration);
            VRRacing.Desktop.R161Trace.End("city.enter",VRRacing.Desktop.R161Trace.Now);
        }
        _overlayMat.SetFloat(PropProgress, 0f);
        _overlayMat.SetFloat(PropBlackout, 0f);

        StartFields();
        float elapsed = 0f;
        while (elapsed < transitionDuration)
        {
            elapsed += Time.deltaTime;
            float p = Mathf.Clamp01(elapsed / transitionDuration);
            _overlayMat.SetFloat(PropProgress, p);

            // 阶段 1 (0 ~ 0.24)：先微微收紧蓄力，同时狂拉沸腾速度
            if (p < 0.24f)
            {
                float t1 = p / 0.24f;
                float s = Mathf.Lerp(1f, chargeShrinkScale, t1 * t1);
                transform.localScale = _initialScale * s;
            }
            // 阶段 2 (0.24 ~ 0.58)：猛然向外炸开
            else if (p < 0.58f)
            {
                float t2 = (p - 0.24f) / 0.34f;
                float easeOut = 1f - Mathf.Pow(1f - t2, 3f);
                float s = Mathf.Lerp(chargeShrinkScale, expandScaleMultiplier, easeOut);
                transform.localScale = _initialScale * s;
            }

            if (_riftCoreMat != null)
            {
                if (_riftCoreMat.HasProperty(PropSpeed))
                    _riftCoreMat.SetFloat(PropSpeed, Mathf.Lerp(_initialBoilSpeed, expandBoilSpeed, Mathf.Clamp01(p * 1.8f)));
                if (_riftCoreMat.HasProperty(PropBoilAmp))
                    _riftCoreMat.SetFloat(PropBoilAmp, Mathf.Lerp(_initialBoilAmp, 1.9f, Mathf.Clamp01(p * 1.8f)));
            }

            yield return null;
        }

        // 硬切纯黑并执行传送
        EndFields();
        _overlayMat.SetFloat(PropProgress, 1f);
        _overlayMat.SetFloat(PropBlackout, 1f);
        if (cityArrival)
        {
            VRRacing.Desktop.R161Trace.End("city.stop",VRRacing.Desktop.R161Trace.Now,
                Mathf.RoundToInt(1000 * Vector3.Dot(cityArrival.position - transform.position,transform.forward)));
            cityArrival = null;
        }
        onTeleportBlackout?.Invoke();

        if (!string.IsNullOrEmpty(targetSceneName))
        {
            yield return new WaitForSeconds(blackHoldDuration);
            SceneManager.LoadSceneAsync(targetSceneName);
            yield break;
        }
        else if (teleportDestination != null && playerTransform != null &&
                 (!(preserveRoadSpeed || CityGate) || enteringPlayer == playerTransform))
        {
            var rb = playerTransform.GetComponent<Rigidbody>();
            if (rb != null)
            {
                // Keep speed in the entry road plane, not the old world direction.
                // A slide is straightened at the exit. Do not convert a fall into a boost.
                float speed = preserveRoadSpeed
                    ? Vector3.ProjectOnPlane(rb.velocity, transform.up).magnitude
                    : CityGate ? Mathf.Min(rollingExit, softCover ? 9f : 12f) : 0f;
                rb.position = teleportDestination.position;
                rb.rotation = teleportDestination.rotation;
                rb.angularVelocity = Vector3.zero;
                rb.velocity = teleportDestination.forward * speed;
                rb.WakeUp();
            }
            // With interpolation enabled the rendered pose may still be on the old road.
            // Keep the transform fallback, but don't dirty an already synchronized pose.
            if (!rb || !playerTransform.position.Equals(teleportDestination.position) ||
                !playerTransform.rotation.Equals(teleportDestination.rotation))
                playerTransform.SetPositionAndRotation(teleportDestination.position, teleportDestination.rotation);
        }

        RestoreGate();
        rollingExit = 0f;
        gateDriver = null;
        yield return new WaitForSeconds(blackHoldDuration);

        // 黑屏平滑淡出恢复视野（SmoothStep 缓动曲线，VR 视野更柔和）
        _overlayMat.SetFloat(PropProgress, 0f);
        float fadeT = 0f;
        float reveal = softCover ? Mathf.Max(.68f, fadeOutDuration) : fadeOutDuration;
        while (fadeT < reveal)
        {
            fadeT += Time.deltaTime;
            float t = Mathf.Clamp01(fadeT / Mathf.Max(reveal, 0.01f));
            _overlayMat.SetFloat(PropBlackout, Mathf.SmoothStep(1f, 0f, t));
            yield return null;
        }

        _overlayMat.SetFloat(PropBlackout, 0f);
        if (_overlayQuad != null) _overlayQuad.SetActive(false);

        yield return new WaitForSeconds(1.0f);
        _isPlaying = false;
    }

    private void OnDestroy()
    {
        EndFields();
        VRRacing.PlayerVehicleSwitcher.PlayerVehicleChanged -= OnPlayerVehicleChanged;
        if (_overlayQuad != null) Destroy(_overlayQuad);
        if (_overlayMat != null) Destroy(_overlayMat);
        if (_riftCoreMat != null) Destroy(_riftCoreMat);
    }
}
