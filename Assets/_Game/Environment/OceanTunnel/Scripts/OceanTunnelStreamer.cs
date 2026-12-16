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

        [Header("三段深度氛围（-48m 中层 -> -74m 深海裂谷 -> -102m 深渊海盆）")]
        public Color midFogColor = new Color(0.045f, 0.34f, 0.58f);
        public float midFogDensity = 0.0056f;
        public Color abyssFogColor = new Color(0.008f, 0.036f, 0.105f);
        public float abyssFogDensity = 0.0095f;

        public Color midAmbientSky = new Color(0.20f, 0.58f, 0.80f);
        public Color midAmbientEq  = new Color(0.09f, 0.32f, 0.54f);
        public Color midAmbientGnd = new Color(0.03f, 0.11f, 0.22f);
        public Color abyssAmbientSky = new Color(0.025f, 0.09f, 0.22f);
        public Color abyssAmbientEq  = new Color(0.014f, 0.05f, 0.13f);
        public Color abyssAmbientGnd = new Color(0.006f, 0.018f, 0.05f);

        [Header("海底光基准强度（入水前严格为 0，绝不照白斜拉桥）")]
        public float oceanLightMidIntensity = 1.45f;
        public float oceanLightAbyssIntensity = 0.52f;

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
        readonly List<Renderer> _hiddenBridgeRends = new List<Renderer>();
        readonly List<(Light light, float origIntensity)> _dimmedSurfaceLights = new List<(Light, float)>();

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

        void OnDisable()
        {
            VRRacing.PlayerVehicleSwitcher.PlayerVehicleChanged -= OnPlayerVehicleChanged;
        }

        void OnPlayerVehicleChanged(PG.CarController car)
        {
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
        }

        GameObject FindInOceanScene(string exactName)
        {
            var sc = SceneManager.GetSceneByName(oceanSceneName);
            if (!sc.IsValid() || !sc.isLoaded) return null;
            var roots = sc.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i].name == exactName) return roots[i];
                var t = FindChildRecursive(roots[i].transform, exactName);
                if (t != null) return t.gameObject;
            }
            return null;
        }

        static Transform FindChildRecursive(Transform parent, string exactName)
        {
            for (int i = 0; i < parent.childCount; i++)
            {
                var c = parent.GetChild(i);
                if (c.name == exactName) return c;
                var r = FindChildRecursive(c, exactName);
                if (r != null) return r;
            }
            return null;
        }

        void LateUpdate()
        {
            if (player == null) { FindPlayer(); if (player == null) return; }
            if (_bridgeStreamer == null) FindBridgeStreamer();

            float alongFromD = Vector3.Dot(player.position - portD, portDForward);

            if (!_loadStarted && alongFromD > -preloadBeforePortD)
            {
                StartCoroutine(LoadOceanAsync());
            }

            if (_loadDone && !_oceanObjectsCached) CacheOceanSceneObjects();

            // 在车真正俯冲贴近海面（y < 4.5m）时才分帧唤醒深海批次，确保海面上方两侧纯星河海水、零沙滩穿帮
            if (_loadDone && !_staggerStarted && alongFromD > 640f && player.position.y < 4.5f)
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
                // -48m 中层浅蓝 (0.0) -> -75m 深海靛蓝 (0.5) -> -102m 深渊黑蓝 (1.0)
                depthT = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-46f, -100f, player.position.y));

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
            var prevPrio = Application.backgroundLoadingPriority;
            Application.backgroundLoadingPriority = ThreadPriority.Low;

            var existing = SceneManager.GetSceneByName(oceanSceneName);
            if (!existing.isLoaded)
            {
                var op = SceneManager.LoadSceneAsync(oceanSceneName, LoadSceneMode.Additive);
                if (op == null)
                {
                    Application.backgroundLoadingPriority = prevPrio;
                    state = "load-failed(not in BuildSettings)";
                    yield break;
                }
                while (!op.isDone) yield return null;
            }

            Application.backgroundLoadingPriority = prevPrio;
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
        }

        IEnumerator ActivateUnderwaterBatchesStaggered()
        {
            _staggerStarted = true;
            for (int i = 0; i < _underwaterBatches.Count; i++)
            {
                var b = _underwaterBatches[i];
                if (b != null && !b.activeSelf)
                {
                    b.SetActive(true);
                    yield return null;
                    yield return null;
                }
            }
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
                foreach (var l in FindObjectsOfType<Light>())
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
                _hiddenBridgeRends.Clear();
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
            }
        }

        void ExitBiosphereRestore()
        {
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
