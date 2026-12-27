using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace VRRacing.BridgeExt
{
    /// <summary>
    /// 石林 -> 跨海斜拉桥 场景流式切换（方案 2：预加载 + 无缝交替）。
    ///
    /// 设计原则（本项目红线）：不改动任何既有对象、不碰车辆/相机/HUD 代码。
    /// 做法：车接近 PORT_C 时后台 Additive 加载桥场景，到达接缝处只把石林的
    /// Renderer 关掉（collider 保留，车不会掉），桥场景接管视野。
    /// 删掉本组件即完全还原。
    ///
    /// 氛围过渡（天空 / 海面 / 雾 / 环境光）：
    ///   天空盒、雾、环境光是 RenderSettings 上的全局参数，没法只对桥生效，
    ///   所以不能硬切。这里沿行进距离把它们连着一起插值：
    ///     · 桥场景的天空是 skybox 材质，shader 自带 _Blend，
    ///       _Blend=0 时输出的就是石林此刻的雾色（视觉等价，切换无感），
    ///       _Blend=1 才是白天蓝天 + 白云 + 高角度太阳（2026-12-01 从落日改成白天）。
    ///     · 海面是 y=2 的半透明大平面，_Alpha 从 0 推到 1，
    ///       盖在石林原生 Sea_Surface 上，得到「灰雾 -> 亮蓝」的渐变。
    ///     · 雾密度按几何插值（exp 空间）下降，读起来就是「驶出浓雾」。
    ///   过渡完成点（atmoEnd）排在 swapDistance 之前，保证石林渲染被关掉的那一刻
    ///   天色海色已经到位，不会露出空底。
    /// </summary>
    public class BridgeSceneStreamer : MonoBehaviour
    {
        [Header("引用（留空自动找 Player Car）")]
        public Transform player;

        [Header("场景")]
        public string bridgeSceneName = "Bridge_Standalone";

        [Header("接缝（PORT_C，世界坐标）")]
        public Vector3 seamPoint = new Vector3(-1473.138f, 10f, -143.932f);
        public Vector3 seamForward = new Vector3(-0.996219f, 0f, -0.086878f);

        [Header("触发距离（沿切线投影，负数=还没到）")]
        [Tooltip("距接缝多远开始后台预加载桥场景")]
        public float preloadDistance = 400f;
        [Tooltip("距接缝多近开始视觉切换（隐藏石林渲染）")]
        public float swapDistance = 60f;

        [Header("氛围：天空 / 海面淡入（沿行进距离，单位 m）")]
        public Material bridgeSky;
        public Material bridgeSea;
        [Tooltip("开始过渡（此刻仍是完整石林氛围）")]
        public float atmoStart = -650f;
        [Tooltip("过渡完成（此刻已是完整桥氛围），必须早于 swapDistance")]
        public float atmoEnd = -50f;
        [Tooltip("海面完全淡入的距离，要比 atmoEnd 更早，避免关掉石林海面时露底")]
        public float seaDoneAt = -140f;

        [Header("雾 / 环境光（石林侧）")]
        public Color stoneFogColor = new Color(0.660f, 0.710f, 0.720f);
        public float stoneFogDensity = 0.0012f;

        [Header("雾 / 环境光（桥侧）")]
        // 这些值是 **sRGB 语义**（跟你在拾色器里看到的一致），
        // 运行时会先转成 linear 再写进 RenderSettings —— 项目是 Linear 色彩空间，
        // RenderSettings.fogColor 拿到的是 linear，直接塞 sRGB 数值会整体偏亮发灰。
        public Color bridgeFogColor = new Color(0.720f, 0.790f, 0.880f);
        public float bridgeFogDensity = 0.00007f;
        public Color bridgeAmbientSky = new Color(0.58f, 0.64f, 0.70f);
        public Color bridgeAmbientEquator = new Color(0.60f, 0.62f, 0.64f);
        public Color bridgeAmbientGround = new Color(0.34f, 0.33f, 0.31f);
        [Tooltip("桥侧天空地平线色（sRGB），用来让海面地平线跟天空同步")]
        public Color bridgeHorizonColor = new Color(0.784f, 0.847f, 0.910f);   // #C8D8E8

        [Header("切换时隐藏渲染的石林根对象（collider 保留）")]
        // 【不要往这个列表里加 ExitApproach_1300m / ExitPiers】（2026-12-01 修）
        // 跨海桥场景的桥面是**从接缝 PORT_C 才开始**的，而本列表是在 swapDistance（60 m）
        // **之前**就整段关掉的 —— 一旦把高架本体放进来，车距接缝 60 m 时脚下和前方
        // 的路会整段消失，变成一块「悬空看海」的缺口；倒车回去也不会恢复（_swapped 已锁死）。
        // 高架那 14 万三角就是接缝前最后这段路，必须一直留着，宁可多画。
        public string[] hideRoots = new string[]
        {
            "Track_2500_Greybox",
            "StoneForest_Pillars",
            "SkyRings",
            "EntryApproach_550m",
            "Preview_Ground",
            "RingGates",
            "Sea_Surface",
        };

        [Header("状态（只读，Inspector 可见）")]
        [SerializeField] float distanceToSeam;
        [SerializeField] string state = "idle";
        [SerializeField] float atmoT;      // 0=石林 1=桥
        [SerializeField] float seaAlpha;

        Scene _bridgeScene;
        bool _loadStarted, _loadDone, _swapped, _prepareOnApproach;
        readonly List<Renderer> _hidden = new List<Renderer>(7552);
        Material _runtimeBridgeSky;
        bool _sharedDaySky;
        float _nextPlayerFindTime;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        GUIStyle _debugGuiStyle;
#endif

        /// <summary>
        /// 供下游流式器（如 OceanTunnelStreamer）临时接管全局氛围时暂停本组件插值，
        /// 避免禁用组件触发 OnDisable -> RestoreAtmosphere 把氛围闪回石林。
        /// </summary>
        public bool PausedByExternalStreamer { get; set; }

        // 石林原值（Awake 时抓，退出/还原时写回）
        Color _origFogColor;
        float _origFogDensity;
        Material _origSkybox;
        Color _origAmbSky, _origAmbEq, _origAmbGnd;

        static readonly int ID_BLEND = Shader.PropertyToID("_Blend");
        static readonly int ID_ALPHA = Shader.PropertyToID("_Alpha");
        static readonly int ID_HORIZON = Shader.PropertyToID("_HorizonColor");

        /// <summary>sRGB -> linear。项目是 Linear 色彩空间，写进渲染参数前必须转。</summary>
        static Color SrgbToLinear(Color c)
        {
            return new Color(S2L(c.r), S2L(c.g), S2L(c.b), c.a);
        }

        static float S2L(float x)
        {
            return x <= 0.04045f ? x / 12.92f : Mathf.Pow((x + 0.055f) / 1.055f, 2.4f);
        }

        void Awake()
        {
            if (player == null)
            {
                var go = GameObject.Find("Player Car");
                if (go != null) player = go.transform;
            }
            seamForward = seamForward.normalized;

            // 抓石林现场值（不硬编码，场景改了也不会错）
            _origFogColor = RenderSettings.fogColor;
            _origFogDensity = RenderSettings.fogDensity;
            _origSkybox = RenderSettings.skybox;
            _origAmbSky = RenderSettings.ambientSkyColor;
            _origAmbEq = RenderSettings.ambientEquatorColor;
            _origAmbGnd = RenderSettings.ambientGroundColor;

            // 天空盒使用运行时实例化副本，杜绝异常退出污染磁盘上的 M_BridgeSky 材质资产
            if (bridgeSky != null)
            {
                _runtimeBridgeSky = new Material(bridgeSky) { name = bridgeSky.name + " (Runtime)" };
                _runtimeBridgeSky.SetFloat(ID_BLEND, 0f);
                // Reuse the original day cubemap until the existing fog transition.
                // Changing RenderSettings.skybox in the tunnel forces expensive
                // environment work on both eyes on the same frame.
                if (_origSkybox && _origSkybox.HasProperty("_Tex") &&
                    _origSkybox.GetTexture("_Tex") is Cubemap day &&
                    _runtimeBridgeSky.HasProperty("_StartMap") &&
                    (!_origSkybox.HasProperty("_Rotation") || Mathf.Abs(_origSkybox.GetFloat("_Rotation")) < .001f))
                {
                    _runtimeBridgeSky.SetTexture("_StartMap", day);
                    _runtimeBridgeSky.SetColor("_StartTint", _origSkybox.GetColor("_Tint"));
                    _runtimeBridgeSky.SetFloat("_StartGain", _origSkybox.GetFloat("_Exposure"));
                    _sharedDaySky = true;
                    RenderSettings.skybox = _runtimeBridgeSky;
                    VRRacing.Desktop.R161Trace.End("exit.skyReady",VRRacing.Desktop.R161Trace.Now);
                }
                bridgeSky.SetFloat(ID_BLEND, 0f);
            }
            if (bridgeSea != null) bridgeSea.SetFloat(ID_ALPHA, 0f);

            // 防脏自检（2026-12-01）：
            // 曾经出现过「退出 Play 时 RenderSettings 没被还原」——下一次 Play 时
            // 上面这几行快照就会把**桥的一整套氛围**当成「石林原值」抓下来，
            // 于是石林雾从 0.0012 掉到 0.0001、天空盒换成 _Blend=0 的桥天空（一片均匀灰白），
            // 整个石林糊成一团灰白，看着像「什么都没渲染出来」。
            // 这不是相机问题，重开一次主场景就好；这里只负责让下次一眼能认出来。
            if (bridgeSky != null && _origSkybox == bridgeSky)
            {
                Debug.LogWarning("[BridgeStreamer] 石林天空盒快照抓到的是**桥天空盒** —— " +
                                 "内存里的 RenderSettings 已被上一次 Play 污染，画面会是一片灰白。" +
                                 "请 File > Open Scene 重开主场景（不要保存）再 Play。");
            }
        }

        void OnEnable()
        {
            VRRacing.PlayerVehicleSwitcher.PlayerVehicleChanged += OnPlayerVehicleChanged;
        }

        void OnPlayerVehicleChanged(PG.CarController car)
        {
            if (car != null) player = car.transform;
        }

        void Update()
        {
            if (player == null)
            {
                if (Time.unscaledTime >= _nextPlayerFindTime)
                {
                    _nextPlayerFindTime = Time.unscaledTime + 0.5f;
                    var go = GameObject.Find("Player Car");
                    if (go != null) player = go.transform;
                }
                if (player == null) return;
            }

            // 沿出口切线方向的投影距离；负=还没到接缝，正=已过接缝
            distanceToSeam = Vector3.Dot(player.position - seamPoint, seamForward);

            // NEW R14.29. Resolve the additive scene before the mountain exit.
            // Gate on the race grid, never the showroom or an unrelated track.
            // Distance remains the fallback when starting halfway down the route.
            if (!_loadStarted)
            {
                var race = VRRacing.Desktop.R164Race.Current;
                bool grid = race && !race.Started && VRRacing.Desktop.R164Course.Ready &&
                    VRRacing.Desktop.R164Course.PlayerStage == 0;
                if (grid || VRRacing.Desktop.R170Transit.Pending(bridgeSceneName) || distanceToSeam > -preloadDistance)
                    StartCoroutine(LoadBridgeAsync());
            }
            if (_loadDone && !_swapped) {
                if (distanceToSeam > -swapDistance) Swap();
                else if (distanceToSeam < -preloadDistance - 30f && _hidden.Count != 0)
                    UndoRetire();
                else if (distanceToSeam > -preloadDistance) RetireDistant();
            }

            if (!PausedByExternalStreamer)
                ApplyAtmosphere(distanceToSeam);
            else _fullSky=false;
        }

        // ---------------------------------------------------------------- 氛围

        // The bridge owns a runtime instance, never a project material.
        internal Material RuntimeSky => _runtimeBridgeSky;
        bool _fullSky;
        void ApplyAtmosphere(float along)
        {
            // R14.33. Once both curves reach their plateau, avoid invalidating
            // ambient probes and shader state every frame. Reapply on reversal,
            // an external sky change, reset or after the ocean takes control.
            bool full=along>=atmoEnd && along>=seaDoneAt;
            if(full && _fullSky && _runtimeBridgeSky && RenderSettings.skybox==_runtimeBridgeSky)return;
            _fullSky=full;
            // 主过渡系数
            float t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(atmoStart, atmoEnd, along));
            atmoT = t;

            // 海面：比整体更早完成，swap 关掉石林 Sea_Surface 时不能露底
            float seaT = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(atmoStart, seaDoneAt, along));
            seaAlpha = seaT;

            Material activeSky = _runtimeBridgeSky != null ? _runtimeBridgeSky : bridgeSky;
            if (activeSky != null)
            {
                activeSky.SetFloat(ID_BLEND, t);
                // blend=0 与石林天空视觉等价，所以可以放心提前挂上去
                var want = _sharedDaySky || t > 0.001f ? activeSky : _origSkybox;
                if (RenderSettings.skybox != want) RenderSettings.skybox = want;
            }

            if (bridgeSea != null)
            {
                bridgeSea.SetFloat(ID_ALPHA, seaT);
                // 海面的远处淡出色必须**逐帧跟天空同步**。
                // 天空在过渡中会从「雾色」渐变到「克莱因蓝」，如果海面地平线一直
                // 用的是固定克莱因蓝，中途就会在天海交界处留下一条明显的色差直线。
                bridgeSea.SetColor(ID_HORIZON,
                    Color.Lerp(_origFogColor, SrgbToLinear(bridgeHorizonColor), t));
            }

            // 雾密度在 exp 空间插值：线性插值会让「不太浓」的阶段拖得太久
            if (t > 0f)
            {
                float d0 = Mathf.Log(Mathf.Max(_origFogDensity, 1e-6f));
                float d1 = Mathf.Log(Mathf.Max(bridgeFogDensity, 1e-6f));
                RenderSettings.fogDensity = Mathf.Exp(Mathf.Lerp(d0, d1, t));
                RenderSettings.fogColor = Color.Lerp(_origFogColor, SrgbToLinear(bridgeFogColor), t);

                // 环境光跟着走：白桥要靠偏亮偏蓝的天光才不会发灰
                RenderSettings.ambientSkyColor = Color.Lerp(_origAmbSky, SrgbToLinear(bridgeAmbientSky), t);
                RenderSettings.ambientEquatorColor = Color.Lerp(_origAmbEq, SrgbToLinear(bridgeAmbientEquator), t);
                RenderSettings.ambientGroundColor = Color.Lerp(_origAmbGnd, SrgbToLinear(bridgeAmbientGround), t);
            }
            else if (!_sharedDaySky && RenderSettings.skybox != _origSkybox)
            {
                RestoreAtmosphere();
            }
        }

        /// <summary>把全局氛围参数写回石林原值。</summary>
        void RestoreAtmosphere()
        {
            RenderSettings.fogColor = _origFogColor;
            RenderSettings.fogDensity = _origFogDensity;
            RenderSettings.skybox = _origSkybox;
            RenderSettings.ambientSkyColor = _origAmbSky;
            RenderSettings.ambientEquatorColor = _origAmbEq;
            RenderSettings.ambientGroundColor = _origAmbGnd;
            if (_runtimeBridgeSky != null) _runtimeBridgeSky.SetFloat(ID_BLEND, 0f);
            if (bridgeSky != null) bridgeSky.SetFloat(ID_BLEND, 0f);
            if (bridgeSea != null) bridgeSea.SetFloat(ID_ALPHA, 0f);
            _fullSky=false;
            atmoT = 0f;
            seaAlpha = 0f;
        }

        // ---------------------------------------------------------------- 场景

        IEnumerator LoadBridgeAsync()
        {
            _loadStarted = true;
            _prepareOnApproach = distanceToSeam < -preloadDistance-70f;
            state = "loading";

            if (SceneManager.GetSceneByName(bridgeSceneName).isLoaded && !VRRacing.Desktop.R170Transit.Pending(bridgeSceneName))
            {
                _loadDone = true;
                state = "already-loaded";
                yield break;
            }

            var begin = VRRacing.Desktop.R161Trace.Now;
            var op = VRRacing.Desktop.R170Transit.Join(bridgeSceneName);
            VRRacing.Desktop.R161Trace.End("bridge.request",begin);
            if (op == null)
            {
                state = "load-failed(场景未加入 Build Settings?)";
                yield break;
            }

            while (!op.isDone) yield return null;

            VRRacing.Desktop.R161Trace.End("bridge.ready",begin);
            _bridgeScene = SceneManager.GetSceneByName(bridgeSceneName);
            if (!_bridgeScene.IsValid())
            {
                state = "scene-invalid";
                yield break;
            }

            // 桥场景自带的相机 / 音频监听 / 灯光全部关掉：
            // 视野与音频继续由石林场景（车 + 相机 rig + HUD）提供，避免双相机双灯。
            foreach (var root in _bridgeScene.GetRootGameObjects())
            {
                foreach (var cam in root.GetComponentsInChildren<Camera>(true)) cam.enabled = false;
                foreach (var listener in root.GetComponentsInChildren<AudioListener>(true)) listener.enabled = false;
                foreach (var light in root.GetComponentsInChildren<Light>(true)) light.enabled = false;
            }

            _loadDone = true;
            state = "loaded(waiting-seam)";
            // Cache only static membership, retaining the original visibility
            // cut at the seam. Late / teleported arrivals fall back to Swap.
            // Cache the static groups well before the last bend. Allow the
            // dynamic bridge templates to settle first. A late start skips
            // the delay, retaining the existing synchronous seam guard.
            if (_prepareOnApproach) {
                for(int wait=0;wait<45 && !_swapped && distanceToSeam < -preloadDistance-70f;wait++)yield return null;
            }
            if (_swapped) yield break;
            var start = VRRacing.Desktop.R161Trace.Now;
            foreach (var rootName in hideRoots)
            {
                yield return null;
                if (_swapped) yield break;
                var root = GameObject.Find(rootName);
                if (root) Prepare(rootName,root);
            }
            VRRacing.Desktop.R161Trace.End("bridge.prepared",start,_prepared.Count);
        }

        sealed class Set { public GameObject root; public Renderer[] renderers; public bool atSeam; public int live,scan; }
        readonly Dictionary<string,Set> _prepared=new Dictionary<string,Set>();
        Set Prepare(string key,GameObject go)
        {
            var group = new Set { root=go,renderers=go.GetComponentsInChildren<Renderer>(true) };
            group.live=group.renderers.Length;
            group.atSeam=EndsAtSeam(group.renderers);
            _prepared[key]=group;
            return group;
        }
        // NEW R14.28. Compact only the private snapshot. A renderer is eligible
        // only if the distance culler already hid it, well behind the player.
        // No colliders, components near the seam or active sight lines change.
        void RetireDistant()
        {
            int left = distanceToSeam < -swapDistance - 220f ? 84 : 142;
            long deadline=System.Diagnostics.Stopwatch.GetTimestamp()+System.Diagnostics.Stopwatch.Frequency/3000;
            foreach (var pair in _prepared)
            {
                var g = pair.Value;
                if (g.atSeam || !g.root || !g.root.activeInHierarchy) continue;
                while (g.scan < g.live && left-- > 0)
                {
                    if ((left & 15)==0 && System.Diagnostics.Stopwatch.GetTimestamp()>deadline) return;
                    var r = g.renderers[g.scan];
                    if (!r || !r.enabled || !r.forceRenderingOff ||
                        (r.bounds.center - player.position).sqrMagnitude < 900f * 900f)
                    {
                        g.scan++;
                        continue;
                    }
                    r.enabled = false;
                    _hidden.Add(r);
                    g.renderers[g.scan] = g.renderers[--g.live];
                    g.renderers[g.live] = r;
                }
                if (left <= 0) break;
            }
        }

        void UndoRetire()
        {
            foreach (var r in _hidden) if (r) r.enabled = true;
            _hidden.Clear();
            foreach (var g in _prepared.Values) { g.scan = 0; g.live = g.renderers.Length; }
        }

        void Swap()
        {
            var trace = VRRacing.Desktop.R161Trace.Now;
            VRRacing.Desktop.R161Trace.End("bridge.prefilter",trace,_hidden.Count);
            _swapped = true;
            state = "swapped";

            foreach (var name in hideRoots)
            {
                if (!_prepared.TryGetValue(name,out var group) || !group.root)
                {
                    var go = GameObject.Find(name);
                    if (!go) continue;
                    group=Prepare(name,go);
                }
                if (!group.root.activeInHierarchy) continue;

                // 安全阀：几何「正好终止在接缝上」的对象不能隐藏，否则接缝前那段路会凭空消失。
                if (group.atSeam)
                {
                    Debug.LogWarning($"[BridgeStreamer] 跳过隐藏 '{name}'：它的几何终止于接缝，" +
                                     "隐藏会在接缝前留一段看不见的路。");
                    continue;
                }

                for (int k = 0; k < group.live; k++)
                {
                    var r = group.renderers[k];
                    if (!r || !r.enabled) continue;
                    r.enabled = false;
                    _hidden.Add(r);
                }
            }
            VRRacing.Desktop.R161Trace.End("bridge.swap",trace,_hidden.Count);
            _prepared.Clear();
        }

        /// <summary>
        /// 判断一个根对象的几何是否「沿行进方向终止在接缝处」（例如出口段高架本体）：
        /// 远端正落在接缝附近 [−10, +10] m，而近端在 50 m 以外。
        /// 海面 / 地面这类横跨接缝两侧的大平面会返回 false（它们的远侧一直延伸到接缝之外）。
        /// </summary>
        bool EndsAtSeam(Renderer[] rs)
        {
            if (rs.Length == 0) return false;

            float minA = float.PositiveInfinity, maxA = float.NegativeInfinity;
            foreach (var r in rs)
            {
                var b = r.bounds;
                var e=b.extents;
                float radius=Mathf.Abs(seamForward.x)*e.x+Mathf.Abs(seamForward.y)*e.y+Mathf.Abs(seamForward.z)*e.z;
                float centre=Vector3.Dot(b.center-seamPoint,seamForward);
                minA=Mathf.Min(minA,centre-radius);
                maxA=Mathf.Max(maxA,centre+radius);
            }
            return maxA >= -10f && maxA <= 10f && minA < -50f;
        }

        /// <summary>把石林渲染恢复回来（调试 / 倒车回退时用）。</summary>
        [ContextMenu("Restore Stone Forest")]
        public void Restore()
        {
            UndoRetire();
            _swapped = false;
            RestoreAtmosphere();
            state = "restored";
        }

        void OnDisable()
        {
            if (!_swapped && _hidden.Count > 0) UndoRetire();
            VRRacing.PlayerVehicleSwitcher.PlayerVehicleChanged -= OnPlayerVehicleChanged;
            if (!PausedByExternalStreamer)
                RestoreAtmosphere();
        }

        void OnApplicationQuit()
        {
            RestoreAtmosphere();
        }

        void OnDestroy()
        {
            VRRacing.PlayerVehicleSwitcher.PlayerVehicleChanged -= OnPlayerVehicleChanged;
            RestoreAtmosphere();
            if (_runtimeBridgeSky != null)
            {
                Destroy(_runtimeBridgeSky);
                _runtimeBridgeSky = null;
            }
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        void OnGUI()
        {
            // 调试浮层：仅编辑器与开发构建显示
            if (_debugGuiStyle == null)
                _debugGuiStyle = new GUIStyle(GUI.skin.label) { fontSize = 14 };
            GUI.Label(new Rect(12, 12, 620, 90),
                $"BridgeStreamer  state={state}  along={distanceToSeam:F0} m\n" +
                $"预加载 {preloadDistance} m / 切换 {swapDistance} m\n" +
                $"氛围 t={atmoT:F2}  海面 α={seaAlpha:F2}  fogDens={RenderSettings.fogDensity:F5}", _debugGuiStyle);
        }
#endif
    }
}
