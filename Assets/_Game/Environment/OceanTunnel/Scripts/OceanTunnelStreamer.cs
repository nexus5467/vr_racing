using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace VRRacing.OceanTunnel
{
    /// <summary>
    /// 跨海斜拉桥 PORT_D -> 封闭入水下潜道 -> 深海生态球三幕式赛道（-50m 珊瑚/水母双线 -> -102m 海底山丘岩洞 -> 深渊利维坦海盆）无缝衔接控制器。
    ///
    /// 核心改进（v3）：
    /// 1) 提前低优先级异步预加载（preloadBeforePortD = 1250m），加载后立刻关闭海底光与水下生态批次，彻底根除“桥中段卡顿”与“桥突然变白”！
    /// 2) 车在海面上方时仅显示入水引桥与封闭入水罩，彻底杜绝透过海面看到水下物体。
    /// 3) 车进入封闭入水罩后分帧逐批唤醒水下生态批次（零卡顿），同时交叉淡入海底光（0->1）与淡出主日光（3.1->0）。
    /// 4) 随深度（-48m 中层珊瑚 -> -72m 荧光水母谷 -> -102m 深渊海盆）及海底山丘岩洞区间，实时平滑过渡雾色、雾浓度与光照压迫感。
    /// 5) 退出 Play 或传回桥面/城市时完整还原所有 RenderSettings 与主光源，零场景污染。
    /// </summary>
    public class OceanTunnelStreamer : MonoBehaviour
    {
        [Header("目标车辆（留空自动查找 Player Car）")]
        public Transform player;

        [Header("海底赛道场景名（需加入 Build Settings）")]
        public string oceanSceneName = "Ocean_Tunnel_Track";

        [Header("海底生态球天空盒材质（VRRacing/OceanUnderwaterSky）")]
        public Material underwaterSkybox;

        [Header("PORT_D 接缝与方向")]
        public Vector3 portD = new Vector3(-4063.307f, 52.0f, -369.814f);
        public Vector3 portDForward = new Vector3(-0.996219f, 0f, -0.086878f);

        [Header("预加载与穿水触发（海面 y = 2.0m）")]
        public float preloadBeforePortD = 1250f;
        public float diveStartY = 2.2f;
        public float diveFullY = -8.5f;

        [Header("三段深度氛围（写实星月夜海 -> -74m 深海裂谷 -> -96m 岩洞/深渊海盆）")]
        public Color midFogColor = new Color(0.045f, 0.105f, 0.215f);
        public float midFogDensity = 0.0062f;
        public Color abyssFogColor = new Color(0.012f, 0.026f, 0.062f);
        public float abyssFogDensity = 0.0108f;

        public Color midAmbientSky = new Color(0.11f, 0.20f, 0.36f);
        public Color midAmbientEq  = new Color(0.055f, 0.105f, 0.21f);
        public Color midAmbientGnd = new Color(0.022f, 0.042f, 0.095f);
        public Color abyssAmbientSky = new Color(0.020f, 0.042f, 0.095f);
        public Color abyssAmbientEq  = new Color(0.012f, 0.026f, 0.060f);
        public Color abyssAmbientGnd = new Color(0.006f, 0.012f, 0.028f);

        [Header("海底星辉光基准强度（入水前严格为 0，绝不照白斜拉桥）")]
        public float oceanLightMidIntensity = 0.58f;
        public float oceanLightAbyssIntensity = 0.14f;

        [Header("深海自动车灯（入水自动开启，下潜增强远光，离水还原）")]
        public bool autoHeadlightsUnderwater = true;
        public float underwaterHeadlightMinIntensity = 95f;
        public float underwaterHeadlightMaxIntensity = 220f;
        public float underwaterHeadlightRange = 145f;
        public Color underwaterHeadlightColor = new Color(0.95f, 0.98f, 1.0f);

        [Header("状态（只读）")]
        [SerializeField] string state = "idle";
        [SerializeField] float underwaterT;
        [SerializeField] float depthT;

        static readonly int ID_DEPTH = Shader.PropertyToID("_Depth");

        bool _loadStarted, _loadDone, _inBiosphere, _staggerStarted, _staggerDone;
        bool _oceanObjectsCached;
        VRRacing.BridgeExt.BridgeSceneStreamer _bridgeStreamer;
        bool _pausedBridgeStreamer;
        bool _searchedBridgeStreamer;
        float _nextPlayerFindTime;
        Material _runtimeUnderwaterSkybox;
        readonly List<Renderer> _hiddenBridgeRends = new List<Renderer>(2600);
        readonly List<Renderer> _bridgeDraw = new List<Renderer>(2600);
        readonly List<Renderer> _scan = new List<Renderer>(1350);
        readonly List<Light> _surface = new List<Light>(6);
        bool _hasBridgeIndex;
        int _farCursor;
        IEnumerator PrepareExit()
        {
            var s=SceneManager.GetSceneByName("Bridge_Standalone");
            if(!s.isLoaded)yield break;
            foreach(var root in s.GetRootGameObjects()){
                if(!root || root.name=="OceanTunnelStreamer")continue;
                if(root.TryGetComponent<VRRacing.Desktop.R164Span>(out var span)){
                    while(span && span.enabled && !span.Complete)yield return null;
                }
                if(!s.isLoaded||!root||_inBiosphere)yield break;
                root.GetComponentsInChildren(true,_scan);
                _bridgeDraw.AddRange(_scan);
                yield return null;
            }
            _scan.Clear();
            _hasBridgeIndex=true;
            foreach(var light in FindObjectsOfType<Light>()){
                if(light && light.type==LightType.Directional && light!=_oceanDirLight)
                    _surface.Add(light);
            }
            VRRacing.Desktop.R161Trace.End("ocean.exitIndex",VRRacing.Desktop.R161Trace.Now,_bridgeDraw.Count);
        }
        void HideBridgePart(Renderer r){
            if(!r||!r.enabled||!r.gameObject.activeInHierarchy)return;
            r.enabled=false;
            _hiddenBridgeRends.Add(r);
        }
        readonly List<(Light light, float origIntensity)> _dimmedSurfaceLights = new List<(Light, float)>();

        struct HeadlightSnapshot
        {
            public Light Light;
            public bool OrigActive;
            public bool OrigEnabled;
            public float OrigIntensity;
            public float OrigRange;
            public Color OrigColor;
        }
        readonly List<HeadlightSnapshot> _playerHeadlights = new List<HeadlightSnapshot>();
        Transform _headlightOwner;
        PG.CarLighting _playerCarLighting;
        bool _turnedOnMainLights;

        // 分批激活的水下生态组（严格先隐藏，钻入入水罩后分帧唤醒）
        readonly List<GameObject> _underwaterBatches = new List<GameObject>();
        Light _oceanDirLight;
        GameObject _waterSurfaceCeiling;
        AudioSource[] _underwaterAudio;

        // 快照（用于退出水下或退出 Play 还原）
        bool _hasSnapshot;
        Color _snapFogCol;
        float _snapFogDens;
        FogMode _snapFogMode;
        bool _snapFogEnabled;
        Material _snapSky;
        UnityEngine.Rendering.AmbientMode _snapAmbMode;
        float _snapAmbInt;
        Color _snapAmbSky, _snapAmbEq, _snapAmbGnd;

        void Awake()
        {
            portDForward = portDForward.normalized;
            if (underwaterSkybox != null)
            {
                _runtimeUnderwaterSkybox = new Material(underwaterSkybox) { name = underwaterSkybox.name + " (Runtime)" };
                _runtimeUnderwaterSkybox.SetFloat(ID_DEPTH, 0f);
                underwaterSkybox.SetFloat(ID_DEPTH, 0f);
            }
            FindPlayer(true);
            FindBridgeStreamer();
        }

        void OnEnable()
        {
            VRRacing.PlayerVehicleSwitcher.PlayerVehicleChanged += OnPlayerVehicleChanged;
        }

        int _originalSlice;
        ThreadPriority _originalPriority;
        bool _hasUploadBudget;
        void RestoreUploadBudget()
        {
            if (!_hasUploadBudget) return;
            _hasUploadBudget = false;
            if (QualitySettings.asyncUploadTimeSlice == 1)
                QualitySettings.asyncUploadTimeSlice = _originalSlice;
            if (Application.backgroundLoadingPriority == ThreadPriority.Low)
                Application.backgroundLoadingPriority = _originalPriority;
        }

        void OnDisable()
        {
            RestoreUploadBudget();
            VRRacing.PlayerVehicleSwitcher.PlayerVehicleChanged -= OnPlayerVehicleChanged;
        }

        void OnPlayerVehicleChanged(PG.CarController car)
        {
            RestorePlayerHeadlights();
            if (car != null) player = car.transform;
        }

        void FindPlayer(bool force = false)
        {
            if (player != null) return;
            if (!force && Time.unscaledTime < _nextPlayerFindTime) return;
            _nextPlayerFindTime = Time.unscaledTime + 0.5f;
            var go = GameObject.Find("Player Car");
            if (go != null) player = go.transform;
        }

        void FindBridgeStreamer()
        {
            if (_bridgeStreamer != null || _searchedBridgeStreamer) return;
            _searchedBridgeStreamer = true;
            _bridgeStreamer = FindObjectOfType<VRRacing.BridgeExt.BridgeSceneStreamer>();
        }

        void CacheOceanSceneObjects()
        {
            if (_oceanObjectsCached) return;
            var trace = VRRacing.Desktop.R161Trace.Now;
            var scene = SceneManager.GetSceneByName(oceanSceneName);
            if (!scene.IsValid() || !scene.isLoaded) return;
            // All named batches, the directional light and audio are root objects.
            // The optional ceiling belongs under the tunnel core in older layouts.
            var roots = scene.GetRootGameObjects();
            GameObject FindInOceanScene(string key)
            {
                Transform core = null;
                foreach (var item in roots)
                {
                    if (item.name == key) return item;
                    if (item.name == "Ocean_TunnelCore") core = item.transform;
                }
                var child = core ? core.Find(key) : null;
                return child ? child.gameObject : null;
            }
            _oceanObjectsCached = true;
            if (_oceanDirLight == null)
            {
                var lgo = FindInOceanScene("Ocean_DirectionalLight");
                if (lgo != null)
                {
                    _oceanDirLight = lgo.GetComponent<Light>();
                    if (_oceanDirLight != null && !_inBiosphere)
                    {
                        _oceanDirLight.intensity = 0f;
                        _oceanDirLight.enabled = false;
                    }
                }
            }
            if (_waterSurfaceCeiling == null)
                _waterSurfaceCeiling = FindInOceanScene("Ocean_WaterPlane_Ceiling");

            if (_underwaterAudio == null || _underwaterAudio.Length == 0)
            {
                var audRoot = FindInOceanScene("Ocean_UnderwaterAudio");
                if (audRoot != null)
                    _underwaterAudio = audRoot.GetComponentsInChildren<AudioSource>(true);
            }

            if (_underwaterBatches.Count == 0)
            {
                string[] batchNames = {
                    "Ocean_Batch_Seabed",
                    "Ocean_Batch_SeamountCave",
                    "Ocean_Batch_ReefRocks",
                    "Ocean_Batch_CoralsAndShip",
                    "Ocean_Batch_CreaturesAndAbyss"
                };
                foreach (var bn in batchNames)
                {
                    var g = FindInOceanScene(bn);
                    if (g != null) _underwaterBatches.Add(g);
                }
            }
            VRRacing.Desktop.R161Trace.End("ocean.roots",trace,_underwaterBatches.Count);
        }

        // NEW R14.29. A single outstanding additive request at the grid.
        // In practice this component lives on the bridge scene. Never issue
        // the second load until that scene exists. Distance fallback stays live.
        bool GridWindow()
        {
            var race=VRRacing.Desktop.R164Race.Current;
            return race && !race.Started && VRRacing.Desktop.R164Course.Ready &&
                VRRacing.Desktop.R164Course.PlayerStage==0 &&
                SceneManager.GetSceneByName("Bridge_Standalone").isLoaded;
        }

        void LateUpdate()
        {
            if (player == null) { FindPlayer(); if (player == null) return; }
            if (_bridgeStreamer == null) FindBridgeStreamer();

            float alongFromD = Vector3.Dot(player.position - portD, portDForward);

            if (!_loadStarted && (alongFromD > -preloadBeforePortD || GridWindow() || VRRacing.Desktop.R170Transit.Pending(oceanSceneName)))
            {
                StartCoroutine(LoadOceanAsync());
            }

            if (_loadDone && !_oceanObjectsCached) CacheOceanSceneObjects();
            if (_hasBridgeIndex && !_inBiosphere && alongFromD > 120f && _farCursor<_bridgeDraw.Count){
                int end=Mathf.Min(_farCursor+44,_bridgeDraw.Count);
                while(_farCursor<end){
                    var r=_bridgeDraw[_farCursor++];
                    if(r && r.forceRenderingOff && (r.bounds.center-player.position).sqrMagnitude>1600000f)
                        HideBridgePart(r);
                }
            }
            if (_farCursor>0 && !_inBiosphere && alongFromD<0f){
                SetBridgeVisible(true);
            }

            // 在车真正俯冲贴近海面（y < 4.5m）时才分帧唤醒深海批次，确保海面上方两侧纯星河海水、零沙滩穿帮
            if (_loadDone && !_staggerStarted && VRRacing.Desktop.R164Course.PlayerStage != 6 && alongFromD > 640f && player.position.y < 4.5f)
            {
                StartCoroutine(ActivateUnderwaterBatchesStaggered());
            }

            bool wantUnderwater = alongFromD > 350f && player.position.y < diveStartY;

            if (wantUnderwater)
            {
                if (!_hasSnapshot) SnapshotAtmosphere();

                // 使用 PausedByExternalStreamer 暂停桥氛围插值，避免触发 BridgeSceneStreamer.OnDisable() 闪回石林氛围
                if (_bridgeStreamer != null && !_bridgeStreamer.PausedByExternalStreamer)
                {
                    _bridgeStreamer.PausedByExternalStreamer = true;
                    _pausedBridgeStreamer = true;
                }

                float t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(diveStartY, diveFullY, player.position.y));
                underwaterT = t;
                // -42m 星月夜海中层 (0.0) -> -96m / 岩洞入口 x=-7555 进入深渊黑蓝 (1.0)
                float yDepthT = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-42f, -96f, player.position.y));
                float caveDepthT = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-7220f, -7555f, player.position.x));
                depthT = Mathf.Max(yDepthT, caveDepthT);

                ApplyUnderwaterBiosphere(t, depthT);

                if (t > 0.30f && !_inBiosphere)
                {
                    SetBridgeVisible(false);
                    SetOceanUnderwaterOnlyObjects(true);
                    _inBiosphere = true;
                    state = "inside-ocean-biosphere";
                }
            }
            else if (_hasSnapshot && (alongFromD <= 260f || player.position.y > diveStartY + 2.0f))
            {
                ExitBiosphereRestore();
                state = _loadDone ? "loaded-above-water" : "idle";
            }
            else if (_loadDone && !_inBiosphere)
            {
                // 确保在海面上方时海底太阳光绝对关闭，不照白斜拉桥
                if (_oceanDirLight != null && _oceanDirLight.enabled)
                {
                    _oceanDirLight.intensity = 0f;
                    _oceanDirLight.enabled = false;
                }
                SetOceanUnderwaterOnlyObjects(false);
            }
        }

        IEnumerator LoadOceanAsync()
        {
            _loadStarted = true;
            state = "loading";
            var existing = SceneManager.GetSceneByName(oceanSceneName);
            if (!existing.isLoaded || VRRacing.Desktop.R170Transit.Pending(oceanSceneName))
            {
                // Limit work per render frame only while this additive scene
                // is streaming. Retain the existing upload buffer and its size.
                _originalSlice = QualitySettings.asyncUploadTimeSlice;
                _originalPriority = Application.backgroundLoadingPriority;
                _hasUploadBudget = true;
                try
                {
                    Application.backgroundLoadingPriority = ThreadPriority.Low;
                    if (_originalSlice > 1) QualitySettings.asyncUploadTimeSlice = 1;
                    var begin = VRRacing.Desktop.R161Trace.Now;
                    var op = VRRacing.Desktop.R170Transit.Join(oceanSceneName);
                    VRRacing.Desktop.R161Trace.End("ocean.request",begin,QualitySettings.asyncUploadTimeSlice);
                    if (op == null)
                    {
                        state = "load-failed(not in BuildSettings)";
                        yield break;
                    }
                    while (!op.isDone) yield return null;
                    VRRacing.Desktop.R161Trace.End("ocean.ready",begin);
                }
                finally
                {
                    RestoreUploadBudget();
                    VRRacing.Desktop.R161Trace.End("ocean.restore",VRRacing.Desktop.R161Trace.Now,QualitySettings.asyncUploadTimeSlice);
                }
            }

            _loadDone = true;
            CacheOceanSceneObjects();

            // 加载完毕立即确认：水下生态批次与海底光均处于关闭状态，零视觉穿帮、零桥面变白
            if (_oceanDirLight != null)
            {
                _oceanDirLight.intensity = 0f;
                _oceanDirLight.enabled = false;
            }
            SetUnderwaterBatchesActive(false);
            SetOceanUnderwaterOnlyObjects(false);
            state = "loaded-above-water";
            StartCoroutine(PrepareExit());
        }

        // NEW R14.30. Only split direct children which were active before
        // the dive. Keep every authored inactive flag and nested LOD intact.
        // An interrupted dive restores the pending flags under disabled roots.
        readonly List<GameObject> _wave = new List<GameObject>(448);
        int _dive;
        void RestoreWave(){
            for(int j=0;j<_wave.Count;j++)if(_wave[j])_wave[j].SetActive(true);
            _wave.Clear();
        }
        IEnumerator ActivateUnderwaterBatchesStaggered()
        {
            int token=++_dive;
            _staggerStarted = true;
            for(int i=0;i<_underwaterBatches.Count;i++){
                var root=_underwaterBatches[i];
                if(!root||root.activeSelf)continue;
                var stamp=VRRacing.Desktop.R161Trace.Now;
                if(root.transform.childCount>100){
                    foreach(Transform child in root.transform){
                        if(!child.gameObject.activeSelf)continue;
                        _wave.Add(child.gameObject);
                        child.gameObject.SetActive(false);
                    }
                }
                root.SetActive(true);
                VRRacing.Desktop.R161Trace.End("ocean.batch",stamp,i);
                yield return null;
                if(token!=_dive)yield break;
            }
            int at=0;
            var body=player?player.GetComponentInParent<Rigidbody>():null;
            while(at<_wave.Count){
                var stamp=VRRacing.Desktop.R161Trace.Now;
                int count=Mathf.Clamp(Mathf.CeilToInt((body?body.velocity.magnitude:38f)*Time.deltaTime*8f),8,36);
                int end=Mathf.Min(_wave.Count,at+count);
                for(;at<end;at++){
                    if(_wave[at])_wave[at].SetActive(true);
                    _wave[at]=null;
                }
                VRRacing.Desktop.R161Trace.End("ocean.wave",stamp,at);
                yield return null;
                if(token!=_dive)yield break;
            }
            _wave.Clear();
            _staggerDone = true;
        }

        void SetUnderwaterBatchesActive(bool on)
        {
            for (int i = 0; i < _underwaterBatches.Count; i++)
            {
                if (_underwaterBatches[i] != null)
                    _underwaterBatches[i].SetActive(on);
            }
            if (!on)
            {
                ++_dive;
                RestoreWave();
                _staggerStarted = false;
                _staggerDone = false;
            }
        }

        void SnapshotAtmosphere()
        {
            _snapFogEnabled = RenderSettings.fog;
            _snapFogMode = RenderSettings.fogMode;
            _snapFogCol = RenderSettings.fogColor;
            _snapFogDens = RenderSettings.fogDensity;
            _snapSky = RenderSettings.skybox;
            _snapAmbMode = RenderSettings.ambientMode;
            _snapAmbInt = RenderSettings.ambientIntensity;
            _snapAmbSky = RenderSettings.ambientSkyColor;
            _snapAmbEq = RenderSettings.ambientEquatorColor;
            _snapAmbGnd = RenderSettings.ambientGroundColor;
            _hasSnapshot = true;
        }

        void ApplyUnderwaterBiosphere(float t, float dT)
        {
            Material activeSky = _runtimeUnderwaterSkybox != null ? _runtimeUnderwaterSkybox : underwaterSkybox;
            if (activeSky != null)
            {
                activeSky.SetFloat(ID_DEPTH, dT);
                if (t > 0.12f && RenderSettings.skybox != activeSky)
                    RenderSettings.skybox = activeSky;
            }

            Color targetFog = Color.Lerp(midFogColor, abyssFogColor, dT);
            float targetDens = Mathf.Lerp(midFogDensity, abyssFogDensity, dT);

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = Color.Lerp(_snapFogCol, targetFog.linear, t);
            RenderSettings.fogDensity = Mathf.Lerp(_snapFogDens, targetDens, t);

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor     = Color.Lerp(_snapAmbSky, Color.Lerp(midAmbientSky, abyssAmbientSky, dT).linear, t);
            RenderSettings.ambientEquatorColor = Color.Lerp(_snapAmbEq,  Color.Lerp(midAmbientEq,  abyssAmbientEq,  dT).linear, t);
            RenderSettings.ambientGroundColor  = Color.Lerp(_snapAmbGnd, Color.Lerp(midAmbientGnd, abyssAmbientGnd, dT).linear, t);

            // 交叉淡出主日光（3.1 -> 0），交叉淡入海底青蓝光（0 -> 1.15 -> 深渊 0.42）
            if (_dimmedSurfaceLights.Count == 0)
            {
                if(_surface.Count==0 && !_hasBridgeIndex)_surface.AddRange(FindObjectsOfType<Light>());
                foreach (var l in _surface)
                {
                    if (l != null && l.type == LightType.Directional && l.gameObject.name != "Ocean_DirectionalLight" && l.enabled)
                    {
                        _dimmedSurfaceLights.Add((l, l.intensity));
                    }
                }
            }
            for (int i = 0; i < _dimmedSurfaceLights.Count; i++)
            {
                var item = _dimmedSurfaceLights[i];
                if (item.light != null)
                    item.light.intensity = Mathf.Lerp(item.origIntensity, 0f, t);
            }

            if (_oceanDirLight != null)
            {
                if (t > 0.02f && !_oceanDirLight.enabled) _oceanDirLight.enabled = true;
                float targetOceanInt = Mathf.Lerp(oceanLightMidIntensity, oceanLightAbyssIntensity, dT);
                _oceanDirLight.intensity = targetOceanInt * t;
            }

            if (autoHeadlightsUnderwater && t > 0.12f)
            {
                ApplyPlayerHeadlights(t, dT);
            }
        }

        void ApplyPlayerHeadlights(float t, float dT)
        {
            if (player == null) return;

            if (_headlightOwner != player)
            {
                RestorePlayerHeadlights();
                _headlightOwner = player;
                _playerCarLighting = player.GetComponentInChildren<PG.CarLighting>(true);

                var spots = player.GetComponentsInChildren<Light>(true);
                for (int i = 0; i < spots.Length; i++)
                {
                    var l = spots[i];
                    if (l == null || l.type != LightType.Spot) continue;
                    _playerHeadlights.Add(new HeadlightSnapshot
                    {
                        Light = l,
                        OrigActive = l.gameObject.activeSelf,
                        OrigEnabled = l.enabled,
                        OrigIntensity = l.intensity,
                        OrigRange = l.range,
                        OrigColor = l.color
                    });
                }
            }

            if (!_turnedOnMainLights && _playerCarLighting != null)
            {
                _playerCarLighting.SetActiveMainLights(true);
                _turnedOnMainLights = true;
            }

            float beamIntensity = Mathf.Lerp(underwaterHeadlightMinIntensity, underwaterHeadlightMaxIntensity, dT) * Mathf.Clamp01((t - 0.12f) / 0.35f);
            for (int i = 0; i < _playerHeadlights.Count; i++)
            {
                var h = _playerHeadlights[i];
                if (h.Light == null) continue;
                if (!h.Light.gameObject.activeSelf) h.Light.gameObject.SetActive(true);
                if (!h.Light.enabled) h.Light.enabled = true;
                h.Light.intensity = Mathf.Max(h.OrigIntensity, beamIntensity);
                h.Light.range = Mathf.Max(h.OrigRange, underwaterHeadlightRange);
                h.Light.color = underwaterHeadlightColor;
            }
        }

        void RestorePlayerHeadlights()
        {
            if (_turnedOnMainLights && _playerCarLighting != null)
            {
                _playerCarLighting.SetActiveMainLights(false);
            }
            _turnedOnMainLights = false;

            for (int i = 0; i < _playerHeadlights.Count; i++)
            {
                var h = _playerHeadlights[i];
                if (h.Light == null) continue;
                h.Light.intensity = h.OrigIntensity;
                h.Light.range = h.OrigRange;
                h.Light.color = h.OrigColor;
                h.Light.enabled = h.OrigEnabled;
                if (h.Light.gameObject.activeSelf != h.OrigActive)
                    h.Light.gameObject.SetActive(h.OrigActive);
            }
            _playerHeadlights.Clear();
            _playerCarLighting = null;
            _headlightOwner = null;
        }

        void SetOceanUnderwaterOnlyObjects(bool on)
        {
            if (_waterSurfaceCeiling != null && _waterSurfaceCeiling.activeSelf != on)
                _waterSurfaceCeiling.SetActive(on);

            if (_underwaterAudio != null)
            {
                for (int i = 0; i < _underwaterAudio.Length; i++)
                {
                    var a = _underwaterAudio[i];
                    if (a == null) continue;
                    if (on) { if (!a.isPlaying) a.Play(); }
                    else    { if (a.isPlaying)  a.Stop(); }
                }
            }
        }

        void SetBridgeVisible(bool visible)
        {
            if (!visible)
            {
                var stamp=VRRacing.Desktop.R161Trace.Now;
                if(_hasBridgeIndex){
                    for(int i=0;i<_bridgeDraw.Count;i++)HideBridgePart(_bridgeDraw[i]);
                    VRRacing.Desktop.R161Trace.End("ocean.cut",stamp,_hiddenBridgeRends.Count);
                    return;
                }
                var brScene = SceneManager.GetSceneByName("Bridge_Standalone");
                if (brScene.IsValid() && brScene.isLoaded)
                {
                    foreach (var root in brScene.GetRootGameObjects())
                    {
                        if (root.name == "OceanTunnelStreamer") continue;
                        foreach (var r in root.GetComponentsInChildren<Renderer>(false))
                        {
                            if (r.enabled)
                            {
                                r.enabled = false;
                                _hiddenBridgeRends.Add(r);
                            }
                        }
                    }
                }
            }
            else
            {
                for (int i = 0; i < _hiddenBridgeRends.Count; i++)
                {
                    if (_hiddenBridgeRends[i] != null)
                        _hiddenBridgeRends[i].enabled = true;
                }
                _hiddenBridgeRends.Clear();
                _farCursor=0;
            }
        }

        void ExitBiosphereRestore()
        {
            RestorePlayerHeadlights();
            SetBridgeVisible(true);
            SetOceanUnderwaterOnlyObjects(false);
            SetUnderwaterBatchesActive(false);

            if (_oceanDirLight != null)
            {
                _oceanDirLight.intensity = 0f;
                _oceanDirLight.enabled = false;
            }

            for (int i = 0; i < _dimmedSurfaceLights.Count; i++)
            {
                var item = _dimmedSurfaceLights[i];
                if (item.light != null)
                    item.light.intensity = item.origIntensity;
            }
            _dimmedSurfaceLights.Clear();

            if (_hasSnapshot)
            {
                RenderSettings.fog = _snapFogEnabled;
                RenderSettings.fogMode = _snapFogMode;
                RenderSettings.fogColor = _snapFogCol;
                RenderSettings.fogDensity = _snapFogDens;
                if (_snapSky != null) RenderSettings.skybox = _snapSky;
                RenderSettings.ambientMode = _snapAmbMode;
                RenderSettings.ambientIntensity = _snapAmbInt;
                RenderSettings.ambientSkyColor = _snapAmbSky;
                RenderSettings.ambientEquatorColor = _snapAmbEq;
                RenderSettings.ambientGroundColor = _snapAmbGnd;
                _hasSnapshot = false;
            }

            if (_runtimeUnderwaterSkybox != null)
                _runtimeUnderwaterSkybox.SetFloat(ID_DEPTH, 0f);
            if (underwaterSkybox != null)
                underwaterSkybox.SetFloat(ID_DEPTH, 0f);

            if (_pausedBridgeStreamer && _bridgeStreamer != null)
            {
                _bridgeStreamer.PausedByExternalStreamer = false;
                _pausedBridgeStreamer = false;
            }

            _inBiosphere = false;
            underwaterT = 0f;
            depthT = 0f;
        }

        void OnApplicationQuit()
        {
            ExitBiosphereRestore();
        }

        void OnDestroy()
        {
            VRRacing.PlayerVehicleSwitcher.PlayerVehicleChanged -= OnPlayerVehicleChanged;
            ExitBiosphereRestore();
            if (_runtimeUnderwaterSkybox != null)
            {
                Destroy(_runtimeUnderwaterSkybox);
                _runtimeUnderwaterSkybox = null;
            }
        }
    }
}
