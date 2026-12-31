using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using DiveTrace=VRRacing.Desktop.R161Trace;

namespace VRRacing.OceanTunnel
{
    /// <summary>
    /// 跨海斜拉桥 PORT_D -> 封闭入水下潜道 -> 深海生态球三幕式赛道（-50m 珊瑚/水母双线 -> -102m 海底山丘岩洞 -> 深渊利维坦海盆）无缝衔接控制器。
    ///
    /// 核心改进（v3）：
    /// 1) 提前低优先级异步预加载（preloadBeforePortD = 1250m），加载后立刻关闭海底光与水下生态批次，降低桥面激活负担。
    /// 2) 车在海面上方时仅显示入水引桥与封闭入水罩，彻底杜绝透过海面看到水下物体。
    /// 3) 车进入封闭入水罩后分帧逐批唤醒水下生态批次，同时交叉淡入海底光（0->1）与淡出主日光（3.1->0）。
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
        readonly List<HeadlightSnapshot> _playerHeadlights = new List<HeadlightSnapshot>(16);
        readonly List<Light> _candidateSpots = new List<Light>(16);
        Transform _indexedCar;
        PG.CarLighting _indexedLighting;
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
            EndRoadScan(false);
            EndScan(2);
            ReportRoadScan();
            ReportScan();
            ReportReef();
            if(_hasSnapshot)ExitBiosphereRestore();
            else if(_restoreBridge)SetBridgeVisible(true);
            RestoreUploadBudget();
            if(_warming)Destroy(_warming);
            VRRacing.PlayerVehicleSwitcher.PlayerVehicleChanged -= OnPlayerVehicleChanged;
        }

        void OnPlayerVehicleChanged(PG.CarController car)
        {
            EndRoadScan(false);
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

        OceanProximityCuller _proximity;
        internal bool BatchesOpen=>_staggerStarted;
        bool _reefReport;
        int _handled,_enabledHere;
        void WakeEntry(Pending item){
            var g=item.go;
            if(!g)return;
            _handled++;
            if(g.activeSelf)return;
            if(_proximity && _proximity.HoldFar(g,player,item.index))return;
            g.SetActive(true);_enabledHere++;
        }
        void ReportReef(){
            if(_reefReport||!_proximity||VRRacing.Desktop.R161Trace.Now<=0)return;
            _reefReport=true;
            var c=_proximity;
            Debug.Log(System.FormattableString.Invariant($"R177 REEF handled={_handled} enabled={_enabledHere} deferred={c.Deferred} reached={c.Reached} checks={c.HiddenChecks} seeks={c.FastChecks} hidden={c.Suppressed} unresolved={c.RemainingNear}"));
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
            var cullRoot=FindInOceanScene("Ocean_TunnelCore");
            if(cullRoot && cullRoot.TryGetComponent<OceanProximityCuller>(out _proximity))
                _proximity.Attach(this,player,_underwaterBatches);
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

        // NEW R14.36. Budget only the renderer scan in a settled desktop
        // dive. Do not change texture residency, quality, upload bandwidth,
        // memory limits, camera selection or the gate into the next scene.
        int _scanOriginal,_scanTarget,_scanLevel,_scanPopulation;
        int _scanFirst,_scanLast,_scanQuiet,_scanReason;
        bool _scanHeld,_scanAttempted,_scanReported;
        int _scanRuns,_scanEndA,_scanBeginB,_scanEndB,_scanBeginC;
        int _scanPeak,_scanBacklog,_scanLoadStops,_scanSizeStops;

        static int ScanBudget(int population,int baseline){
            if(baseline<=256 || population<=0)return baseline;
            // NEW R14.53. Outside XR, on an empty texture queue give
            // road tiles at most eight extra frames per scan, reefs nine.
            // Population and backpressure are checked again every frame.
            int passes=(population+baseline-1)/baseline;
            int extra=population<=3500?9:8;
            int required=(population+passes+extra-1)/(passes+extra);
            int limit=Mathf.Max((baseline+2)/3,Mathf.Max(192,required));
            return Mathf.Min(baseline,((limit+15)/16)*16);
        }

        void EndScan(int reason){
            if(!_scanHeld)return;
            _scanHeld=false;
            _scanLast=Time.frameCount;
            if(_scanRuns==1)_scanEndA=_scanLast;
            else if(_scanRuns==2)_scanEndB=_scanLast;
            _scanQuiet=0;
            _scanReason=reason;
            // A quality switch or external override owns its new value.
            if(QualitySettings.GetQualityLevel()==_scanLevel &&
               QualitySettings.streamingMipmapsRenderersPerFrame==_scanTarget){
                QualitySettings.streamingMipmapsRenderersPerFrame=_scanOriginal;
            }else _scanReason=4;
        }

        void ReportScan(){
            if(_scanReported || !_scanAttempted || VRRacing.Desktop.R161Trace.Now<=0)return;
            _scanReported=true;
            // Probe only, after the measured gameplay. No synchronous logging
            // in the waterline, budgeting or scene handoff frames.
            Debug.Log(System.FormattableString.Invariant($"R176 STREAM first={_scanFirst} last={_scanLast} baseline={_scanOriginal} target={_scanTarget} population={_scanPopulation} reason={_scanReason} restored={QualitySettings.streamingMipmapsRenderersPerFrame} runs={_scanRuns} endA={_scanEndA} beginB={_scanBeginB} endB={_scanEndB} beginC={_scanBeginC} peakPopulation={_scanPeak} peakPending={_scanBacklog} queueStops={_scanLoadStops} sizeStops={_scanSizeStops}"));
        }

        void StreamWork(){
            // Only a real pressure event can be retried. XR, level changes,
            // relocation and the approach to the portal are terminal exits.
            bool retry=_scanAttempted && !_scanHeld;
            if(retry && (_scanReason!=5 || _scanRuns>=3))return;
            if(!_inBiosphere || !_staggerDone || !player || !VRRacing.Desktop.R164Course.Ready ||
               VRRacing.Desktop.R164Course.PlayerStage!=5 || VRRacing.Desktop.R164Course.Relocated){
                if(retry)_scanReason=2;
                EndScan(2);_scanQuiet=0;return;
            }
            float station=VRRacing.Desktop.R164Course.PlayerMetres;
            if(station<VRRacing.Desktop.R164Course.Start(5)+1020f ||
               station>=VRRacing.Desktop.R164Course.End(5)-100f){
                if(retry)_scanReason=1;
                EndScan(1);_scanQuiet=0;return;
            }
            if(Application.platform!=RuntimePlatform.WindowsPlayer ||
               UnityEngine.XR.XRSettings.isDeviceActive || !QualitySettings.streamingMipmapsActive ||
               Time.unscaledDeltaTime>.075f){
                if(retry)_scanReason=3;
                EndScan(3);_scanQuiet=0;return;
            }
            if(_scanHeld){
                if((Time.frameCount&7)!=0)return;
                if(QualitySettings.GetQualityLevel()!=_scanLevel ||
                   QualitySettings.streamingMipmapsRenderersPerFrame!=_scanTarget){
                    EndScan(4);return;
                }
                int pressure=Mathf.Max((int)Texture.streamingTexturePendingLoadCount,(int)Texture.streamingTextureLoadingCount);
                int population=(int)Texture.streamingRendererCount;
                _scanPeak=Mathf.Max(_scanPeak,population);
                _scanBacklog=Mathf.Max(_scanBacklog,pressure);
                // A growing population is normal as more reef groups appear.
                // Keep the budget while it still satisfies the full scan bound.
                // An actual queue spike still returns to the baseline at once.
                if(pressure>4){_scanLoadStops++;EndScan(5);}
                else if(ScanBudget(population,_scanOriginal)>_scanTarget){
                    _scanSizeStops++;EndScan(5);
                }
                return;
            }
            if(retry){
                // Stay on the original throughput for at least 48/96 frames,
                // then require 16 quiet frames. Never override another owner.
                if(Time.frameCount-_scanLast<48*_scanRuns)return;
                if(station>=VRRacing.Desktop.R164Course.End(5)-300f)return;
                if(QualitySettings.GetQualityLevel()!=_scanLevel ||
                   QualitySettings.streamingMipmapsRenderersPerFrame!=_scanOriginal){
                    _scanReason=4;return;
                }
            }
            if(Texture.streamingTexturePendingLoadCount!=0 || Texture.streamingTextureLoadingCount!=0){
                _scanQuiet=0;
                return;
            }
            if(++_scanQuiet<(retry?16:8))return;
            _scanAttempted=true;
            _scanLevel=QualitySettings.GetQualityLevel();
            _scanOriginal=QualitySettings.streamingMipmapsRenderersPerFrame;
            int live=(int)Texture.streamingRendererCount;
            int target=ScanBudget(live,_scanOriginal);
            if(target>=_scanOriginal){
                if(!retry){_scanTarget=target;_scanPopulation=live;}
                _scanReason=6;return;
            }
            _scanPopulation=live;_scanTarget=target;
            _scanPeak=Mathf.Max(_scanPeak,live);
            QualitySettings.streamingMipmapsRenderersPerFrame=_scanTarget;
            _scanHeld=true;
            ++_scanRuns;
            if(_scanRuns==1)_scanFirst=Time.frameCount;
            else if(_scanRuns==2)_scanBeginB=Time.frameCount;
            else _scanBeginC=Time.frameCount;
        }

        // R14.38. City and stone-forest tests found no queued texture loads
        // through the settled first three legs. Share the bounded scan formula,
        // but never hold this budget across the portal, a seek or a dive.
        bool _roadHeld,_roadExternal,_roadReported;
        int _roadBase,_roadTarget,_roadLevel,_roadQuiet,_roadResume,_roadRuns;
        int _roadFirst,_roadLast,_roadPeak,_roadPressure,_roadStops;
        int _cityFrames,_mountainFrames,_forestFrames;
        void EndRoadScan(bool pressure){
            _roadQuiet=0;
            if(!_roadHeld)return;
            _roadHeld=false;
            _roadLast=Time.frameCount;
            if(QualitySettings.GetQualityLevel()==_roadLevel &&
               QualitySettings.streamingMipmapsRenderersPerFrame==_roadTarget)
                QualitySettings.streamingMipmapsRenderersPerFrame=_roadBase;
            else _roadExternal=true;
            if(pressure){
                _roadStops++;
                _roadResume=_roadLast+Mathf.Min(480,60*_roadStops);
            }
        }
        void ReportRoadScan(){
            if(_roadReported||_roadRuns==0||VRRacing.Desktop.R161Trace.Now<=0)return;
            _roadReported=true;
            Debug.Log(System.FormattableString.Invariant($"R178 ROAD first={_roadFirst} last={_roadLast} baseline={_roadBase} target={_roadTarget} runs={_roadRuns} city={_cityFrames} mountain={_mountainFrames} forest={_forestFrames} peakPopulation={_roadPeak} peakPending={_roadPressure} stops={_roadStops} external={(_roadExternal?1:0)} restored={QualitySettings.streamingMipmapsRenderersPerFrame}"));
        }
        void RoadScan(){
            var race=VRRacing.Desktop.R164Race.Current;
            int stage=VRRacing.Desktop.R164Course.PlayerStage;
            float station=VRRacing.Desktop.R164Course.PlayerMetres;
            if(_roadExternal||!_loadDone||!_hasBridgeIndex||_scanHeld||_inBiosphere||
               !player||!race||!race.Started||race.Finished||race.ContactProtected||
               !VRRacing.Desktop.R164Course.Ready||VRRacing.Desktop.R164Course.Relocated||
               stage<0||stage>2||station>=VRRacing.Desktop.R164Course.End(2)-100f||
               Mathf.Abs(station-VRRacing.Desktop.R164Course.End(0))<100f||
               Time.unscaledDeltaTime>.075f||Application.platform!=RuntimePlatform.WindowsPlayer||
               UnityEngine.XR.XRSettings.isDeviceActive||!QualitySettings.streamingMipmapsActive){
                EndRoadScan(false);return;
            }
            if(Time.frameCount<_roadResume)return;
            if(_roadRuns>0 && (QualitySettings.GetQualityLevel()!=_roadLevel ||
                QualitySettings.streamingMipmapsRenderersPerFrame!=(_roadHeld?_roadTarget:_roadBase))){
                _roadExternal=true;EndRoadScan(false);return;
            }
            int pressure=Mathf.Max((int)Texture.streamingTexturePendingLoadCount,(int)Texture.streamingTextureLoadingCount);
            if(pressure>0){
                _roadPressure=Mathf.Max(_roadPressure,pressure);
                EndRoadScan(true);return;
            }
            if(!_roadHeld && ++_roadQuiet<12)return;
            int live=(int)Texture.streamingRendererCount;
            _roadPeak=Mathf.Max(_roadPeak,live);
            if(!_roadHeld){
                _roadBase=QualitySettings.streamingMipmapsRenderersPerFrame;
                _roadLevel=QualitySettings.GetQualityLevel();
                _roadTarget=ScanBudget(live,_roadBase);
                if(_roadTarget>=_roadBase){
                    _roadQuiet=0;_roadResume=Time.frameCount+120;return;
                }
                if(_roadRuns++==0)_roadFirst=Time.frameCount;
                QualitySettings.streamingMipmapsRenderersPerFrame=_roadTarget;
                _roadHeld=true;
            }else if(live<=0||ScanBudget(live,_roadBase)>_roadTarget){
                EndRoadScan(true);return;
            }
            if(stage==0)_cityFrames++;
            else if(stage==1)_mountainFrames++;
            else _forestFrames++;
        }

        // NEW R14.62. Follow the observer only while inspecting a tape.
        // Keep the original car and its lamps out of the replay camera.
        internal void ReplayTarget202(Transform next)
        {
            if(player==next)return;
            if(_hasSnapshot)ExitBiosphereRestore();
            player=next;
            if(_proximity&&player)_proximity.Attach(this,player,_underwaterBatches);
        }
        void LateUpdate()
        {
            if(_roadHeld||VRRacing.Desktop.R164Course.PlayerStage<=2)RoadScan();
            if(_inBiosphere || _scanHeld)StreamWork();
            if (player == null) { FindPlayer(); if (player == null) return; }
            if (_bridgeStreamer == null) FindBridgeStreamer();

            float alongFromD = Vector3.Dot(player.position - portD, portDForward);

            bool surfacing=_hasSnapshot && (alongFromD<=260f||player.position.y>diveStartY+2f);
            if(_staggerStarted && _proximity && !surfacing)_proximity.CheckSeek(player);
            // Bridge restoration is only deferred high above the far tunnel.
            // Any return, disable, rewind, or re-entry drains the remainder now.
            if(_restoreBridge){
                if(player.position.x>-8770 || player.position.y<=diveStartY+2f) SetBridgeVisible(true);
                else DrainBridge(48);
            }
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
            int sceneStage=VRRacing.Desktop.R202View.Eye?VRRacing.Desktop.R202View.Stage:VRRacing.Desktop.R164Course.PlayerStage;
            if (_loadDone && !_planned && sceneStage==5 && alongFromD>280f)
                PlanWave(false);
            // Gather references on the straight, without changing the state
            // of a single lamp. Capture original settings only at handover.
            if (_loadDone && autoHeadlightsUnderwater && _indexedCar!=player &&
                sceneStage==5 && alongFromD>415f)
                IndexPlayerLamps();
            double waveGate=0;
            if (_loadDone && !_staggerStarted && sceneStage != 6 && alongFromD > 640f && player.position.y < 4.5f)
            {
                waveGate=DiveTrace.Now;
                var wave=_reservedWave;
                _reservedWave=null;
                DiveTrace.End("ocean.waveGate",waveGate,wave==null?0:1);
                StartCoroutine(wave??ActivateUnderwaterBatchesStaggered(false));
                DiveTrace.End("ocean.waveYield",waveGate,_queued);
            }

            bool wantUnderwater = alongFromD > 350f && player.position.y < diveStartY;

            if (wantUnderwater)
            {
                if (!_hasSnapshot) {
                    SnapshotAtmosphere();
                    VRRacing.Desktop.R161Trace.End("ocean.waterline",VRRacing.Desktop.R161Trace.Now);
                }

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
                ExitBiosphereRestore(_inBiosphere&&player.position.x<-8900&&player.position.y>diveStartY+2f&&_hasBridgeIndex);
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
            if(waveGate>0)DiveTrace.WaveLate(waveGate);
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
            PrepareSky();
            StartCoroutine(PrepareExit());
            StartCoroutine(WarmReef());
        }

        // NEW R14.31. Pre-submit a zero-area primitive for a bounded set of
        // actual reef materials. Use the active URP camera and its current
        // stereo keywords. No camera, render target, shadow or extra lights.
        Mesh _warming;
        IEnumerator WarmReef(){
            var view=FindObjectOfType<VRRacing.XrViewDirector>();
            if(!view||!view.ActiveCamera||_staggerStarted)yield break;
            // Never add warm-up work to a mid-race fallback load.
            var race=VRRacing.Desktop.R164Race.Current;
            if(!race||race.Started)yield break;
            // R14.39. Prime the actual iterator during grid warmup. Advance
            // only to its reservation point, without starting a Unity coroutine.
            // No token, player, queue or root state is captured before the gate.
            var wave=ActivateUnderwaterBatchesStaggered(true);
            if(wave.MoveNext())_reservedWave=wave;
            // Include the fixed tunnel and glass as well as skinned sea life.
            // Only submit materials, never a second view or animated geometry.
            var draws=new List<Renderer>(1152);
            var core=SceneManager.GetSceneByName(oceanSceneName);
            var roots=new List<GameObject>(_underwaterBatches.Count+1);
            if(core.isLoaded)foreach(var root in core.GetRootGameObjects()){
                if(root && root.name=="Ocean_TunnelCore")roots.Add(root);
            }
            roots.AddRange(_underwaterBatches);
            var seen=new HashSet<Material>();
            var unique=new HashSet<string>();
            var slots=new List<Material>(6);
            int step=0,n=0,rearSubmitted=0,particles=0;
            Camera mirror=null;
            var fleet=VRRacing.Desktop.R10Fleet.Instance;
            var mesh=new Mesh{name="R171 reef pipeline primer"};
            _warming=mesh;
            mesh.vertices=new[]{Vector3.zero,Vector3.zero,Vector3.zero};
            mesh.normals=new[]{Vector3.up,Vector3.up,Vector3.up};
            mesh.tangents=new[]{new Vector4(1,0,0,1),new Vector4(1,0,0,1),new Vector4(1,0,0,1)};
            mesh.uv=new[]{Vector2.zero,Vector2.zero,Vector2.zero};
            mesh.colors32=new[]{new Color32(255,255,255,0),new Color32(255,255,255,0),new Color32(255,255,255,0)};
            mesh.triangles=new[]{0,1,2};mesh.bounds=new Bounds(Vector3.zero,Vector3.one*.1f);
            mesh.UploadMeshData(true);
            try{
                foreach(var root in roots){
                    if(!root)continue;
                    root.GetComponentsInChildren(true,draws);
                    foreach(var r in draws){
                        if(!r||(!(r is MeshRenderer)&&!(r is SkinnedMeshRenderer)&&!(r is ParticleSystemRenderer)))continue;
                        if(++step>=180){step=0;yield return null;}
                        if(!race||race.Started||_staggerStarted||!view||!view.ActiveCamera||!mesh||!r)yield break;
                        r.GetSharedMaterials(slots);
                        foreach(var m in slots){
                            if(!m||!seen.Add(m)||!m.shader||!m.shader.isSupported)continue;
                            if(!unique.Add(m.shader.name+"|"+string.Join(";",m.shaderKeywords)))continue;
                            if(r is ParticleSystemRenderer)particles++;
                            var cam=view.ActiveCamera;
                            var tr=cam.transform;
                            Graphics.DrawMesh(mesh,Matrix4x4.TRS(tr.position+tr.forward*2,tr.rotation,Vector3.one),m,0,cam,0,null,
                                UnityEngine.Rendering.ShadowCastingMode.Off,true,null,UnityEngine.Rendering.LightProbeUsage.Off);
                            // The existing desktop mirror uses a different
                            // shadow path. Cover that pass on the grid only.
                            // Never create, schedule or force an extra camera.
                            if(!view.XrActive && fleet && view.DesktopCockpit){
                                if(!mirror){
                                    var anchor=fleet.transform.Find("R10 rear camera");
                                    if(anchor)mirror=anchor.GetComponent<Camera>();
                                }
                                if(mirror && mirror.targetTexture){
                                    var rear=mirror.transform;
                                    Graphics.DrawMesh(mesh,Matrix4x4.TRS(rear.position+rear.forward*2,rear.rotation,Vector3.one),m,0,mirror,0,null,
                                        UnityEngine.Rendering.ShadowCastingMode.Off,true,null,UnityEngine.Rendering.LightProbeUsage.Off);
                                    ++rearSubmitted;
                                }
                            }
                            ++n;
                            yield return null;
                            if(n>=32||!race||race.Started||!view||!view.ActiveCamera||!mesh)yield break;
                        }
                    }
                    yield return null;
                }
            }finally{
                VRRacing.Desktop.R161Trace.End("ocean.particleMaterials",VRRacing.Desktop.R161Trace.Now,particles);
                VRRacing.Desktop.R161Trace.End("ocean.primed",VRRacing.Desktop.R161Trace.Now,n);
                VRRacing.Desktop.R161Trace.End("ocean.rearSubmitted",VRRacing.Desktop.R161Trace.Now,rearSubmitted);
                if(mesh)Destroy(mesh);
                _warming=null;
            }
        }

        // Prepare the work queue while the roots are still invisible. Sort
        // by projected distance so the closest pieces come online first.
        int _dive,_queued,_escortOwned;
        bool _planned;
        struct Pending {
            public GameObject go;
            public float distance;
            public int index,rootIndex;
        }
        readonly List<Pending> _pending=new List<Pending>(448);
        // R14.33. Insert after equal distances to preserve authored sibling
        // order across frame boundaries. No whole-list sort or copy on the
        // final slice. The existing capacity covers every authored child.
        void QueueEntry(GameObject go,float distance){
            int lo=0,hi=_pending.Count;
            while(lo<hi){
                int mid=lo+((hi-lo)>>1);
                if(_pending[mid].distance.CompareTo(distance)<=0)lo=mid+1;
                else hi=mid;
            }
            _pending.Insert(lo,new Pending{go=go,distance=distance,rootIndex=_planRoot,index=_proximity?_proximity.PlanIndex(go):-1});
        }
        // R14.33. The exported coral/rock cells have (0,0,0) pivots.
        // Pick the nearest child mesh bounds, even while the parent is inactive.
        // A transform-only sort used to put the whole static reef behind fish
        // several kilometres away. Keep authored positions for moving groups.
        static float EntryDistance(Transform t,Vector3 eye){
            float dist=(t.position-eye).sqrMagnitude;
            if(t.childCount==0 || t.position.sqrMagnitude>1f)return dist;
            for(int i=0;i<t.childCount;i++){
                var child=t.GetChild(i);
                if(!child.TryGetComponent<MeshFilter>(out var filter))continue;
                var mesh=filter.sharedMesh;
                if(mesh)dist=Mathf.Min(dist,(child.TransformPoint(mesh.bounds.center)-eye).sqrMagnitude);
            }
            return dist;
        }
        int _planRoot,_planChild,_planSlices;
        double _planPeak;
        void PlanWave(bool immediate){
            if(_planned)return;
            var stamp=VRRacing.Desktop.R161Trace.Now;
            long start=System.Diagnostics.Stopwatch.GetTimestamp();
            var eye=portD+portDForward*720;
            // R11Companion wakes the escort at x=-4360. That happens in
            // the middle of a normal approach, while this queue is being
            // assembled. Never take over the actor or restore it on rollback.
            var fleet=VRRacing.Desktop.R10Fleet.Instance;
            var owner=fleet?fleet.GetComponent<VRRacing.Desktop.R11Companion>():null;
            var escort=owner&&owner.Companion?owner.Companion.gameObject:null;
            int quota=16;
            // Consume a small slice each approach frame. A teleport completes the
            // unfinished queue before any parent can become visible.
            while(_planRoot<_underwaterBatches.Count){
                var root=_underwaterBatches[_planRoot];
                if(root&&!root.activeSelf&&root.transform.childCount>=16){
                    var tr=root.transform;
                    while(_planChild<tr.childCount){
                        if(!immediate && (quota--<=0 ||
                             (quota<15 && System.Diagnostics.Stopwatch.GetTimestamp()-start>System.Diagnostics.Stopwatch.Frequency/5000))){
                            RecordPlanSlice(start);
                            return;
                        }
                        var t=tr.GetChild(_planChild++);
                        var g=t.gameObject;
                        if(escort && g==escort){_escortOwned++;continue;}
                        if(!g.activeSelf)continue;
                        QueueEntry(g,EntryDistance(t,eye));
                        g.SetActive(false);
                    }
                }
                _planRoot++;
                _planChild=0;
            }
            _queued=_pending.Count;
            _planned=true;
            RecordPlanSlice(start);
            VRRacing.Desktop.R161Trace.End("ocean.plan",stamp,_queued);
            VRRacing.Desktop.R161Trace.End("ocean.escortOwned",VRRacing.Desktop.R161Trace.Now,_escortOwned);
            VRRacing.Desktop.R161Trace.End("ocean.planSlices",VRRacing.Desktop.R161Trace.Now,_planSlices);
            VRRacing.Desktop.R161Trace.End("ocean.planPeakUs",VRRacing.Desktop.R161Trace.Now,(int)_planPeak);
        }
        void RecordPlanSlice(long start){
            _planSlices++;
            _planPeak=System.Math.Max(_planPeak,1000000.0*(System.Diagnostics.Stopwatch.GetTimestamp()-start)/System.Diagnostics.Stopwatch.Frequency);
        }
        void RestoreWave(){
            foreach(var item in _pending)if(item.go)item.go.SetActive(true);
            _planRoot=_planChild=_planSlices=_escortOwned=0;_planPeak=0;
            _pending.Clear();_planned=false;
        }
        IEnumerator _reservedWave;
        IEnumerator ActivateUnderwaterBatchesStaggered(bool reserve)
        {
            // A pre-advanced iterator resumes here on StartCoroutine. A late
            // load or return visit enters directly, with no extra frame.
            if(reserve)yield return null;
            int token=++_dive;
            _staggerStarted=true;
            PlanWave(true);
            VRRacing.Desktop.R161Trace.End("ocean.waveStart",VRRacing.Desktop.R161Trace.Now,_queued);
            int at=0,frames=0,early=0;
            double rootPeak=0;
            for(int i=0;i<_underwaterBatches.Count;i++){
                var root=_underwaterBatches[i];
                if(!root||root.activeSelf)continue;
                double rootStamp=i==0?DiveTrace.Now:0;
                var begin=System.Diagnostics.Stopwatch.GetTimestamp();
                root.SetActive(true);
                // A sleeping front entry can belong to the last (living)
                // root. Look only among the first 48 entries of the static
                // groups. Do not advance the original cursor or anybody's
                // normal activation deadline. Cleared slots cost no extra work.
                if(i>0 && i<4){
                    int limit=Mathf.Min(48,_pending.Count),taken=0;
                    var parent=root.transform;
                    for(int k=0;k<limit && taken<3;k++){
                        if(System.Diagnostics.Stopwatch.GetTimestamp()-begin>=System.Diagnostics.Stopwatch.Frequency/4000)break;
                        // Skip unrelated siblings using the planning pass.
                        // Recheck the actual hierarchy before every early wake.
                        var item=_pending[k];
                        if(item.rootIndex!=i)continue;
                        var g=item.go;
                        if(!g || g.transform.parent!=parent || !parent.gameObject.activeInHierarchy)continue;
                        _pending[k]=default;
                        WakeEntry(item);taken++;early++;
                    }
                }
                rootPeak=System.Math.Max(rootPeak,1000000.0*(System.Diagnostics.Stopwatch.GetTimestamp()-begin)/System.Diagnostics.Stopwatch.Frequency);
                if(rootStamp>0)DiveTrace.End("ocean.waveRoot",rootStamp,i);
                yield return null;
                if(token!=_dive)yield break;
            }
            var body=player?player.GetComponentInParent<Rigidbody>():null;
            double peak=0;
            while(at<_pending.Count){
                var tick=System.Diagnostics.Stopwatch.GetTimestamp();
                float step=(body?body.velocity.magnitude:38f)*Mathf.Min(.08f,Time.deltaTime);
                // Prioritise the entrance on the first dozen metres. Continue
                // feeding distant objects at a lower rate. Never stall if parked.
                int quota=Mathf.Clamp(Mathf.CeilToInt(step*(at<96?5f:3.5f)),4,28);
                int end=Mathf.Min(_pending.Count,at+quota);
                // Respect the budget even when a child contains a large
                // nested LOD hierarchy. Always make forward progress.
                do{
                    var item=_pending[at];_pending[at++]=default;
                    WakeEntry(item);
                }while(at<end && System.Diagnostics.Stopwatch.GetTimestamp()-tick<System.Diagnostics.Stopwatch.Frequency/3200);
                double ms=1000.0*(System.Diagnostics.Stopwatch.GetTimestamp()-tick)/System.Diagnostics.Stopwatch.Frequency;
                if(ms>peak)peak=ms;
                ++frames;
                yield return null;
                if(token!=_dive)yield break;
            }
            _pending.Clear();_staggerDone=true;
            VRRacing.Desktop.R161Trace.End("ocean.children",VRRacing.Desktop.R161Trace.Now,at);
            VRRacing.Desktop.R161Trace.End("ocean.early",VRRacing.Desktop.R161Trace.Now,early);
            VRRacing.Desktop.R161Trace.End("ocean.rootPeakUs",VRRacing.Desktop.R161Trace.Now,(int)rootPeak);
            VRRacing.Desktop.R161Trace.End("ocean.waveFrames",VRRacing.Desktop.R161Trace.Now,frames);
            VRRacing.Desktop.R161Trace.End("ocean.peakMicroseconds",VRRacing.Desktop.R161Trace.Now,(int)(peak*1000));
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
                if(_proximity)_proximity.ResetQueue();
                RestoreWave();
                _staggerStarted = false;
                _staggerDone = false;
            }
        }

        // R14.33. The initial sky, deck and underwater sky share one bound
        // runtime material. No skybox rebinding on the waterline, no global
        // keyword or stereo changes. Custom / standalone skies keep the old path.
        Material _linkedSky;
        bool _singleSky,_below;
        static readonly int WaterMode=Shader.PropertyToID("_Dive173");

        void PrepareSky(){
            if(!_bridgeStreamer || !_runtimeUnderwaterSkybox)return;
            var deck=_bridgeStreamer.RuntimeSky;
            var reef=_runtimeUnderwaterSkybox;
            if(!deck || !deck.HasProperty(WaterMode) || !reef.shader ||
               reef.shader.name!="VRRacing/OceanUnderwaterSky")return;
            foreach(var key in new[]{"_ShallowTop","_ShallowMid","_ShallowBottom",
                "_DeepTop","_DeepMid","_DeepBottom","_SunGlowColor","_CosmicRimTint"})
                deck.SetColor(key,reef.GetColor(key));
            deck.SetFloat("_SunGlowStrength",reef.GetFloat("_SunGlowStrength"));
            deck.SetFloat("_RayStrength",reef.GetFloat("_RayStrength"));
            _linkedSky=deck;
        }

        // R14.34. Keep one stable URP sun through the glass canopy. On this
        // route the surface key previously reached zero at the same frame
        // that the unshadowed ocean directional became the new main light.
        // Preserve the authored endpoints and use an intensity-weighted
        // interpolation of light colour and direction between them.
        Light _key;
        Quaternion _dayRotation,_reefRotation;
        Color _dayColor,_reefColor;
        float _dayIntensity,_dayShadow,_lastT=-1f,_lastDepth=-1f;
        bool _linear,_atDepth;

        void BindKey(){
            var sun=RenderSettings.sun;
            if(!_hasBridgeIndex || !sun || !sun.isActiveAndEnabled || sun.intensity<=0 ||
               !_oceanDirLight || _oceanDirLight==sun || _oceanDirLight.enabled ||
               sun.type!=LightType.Directional || _oceanDirLight.type!=LightType.Directional ||
               sun.transform.childCount!=0 || sun.cullingMask!=_oceanDirLight.cullingMask ||
               !_surface.Contains(sun) || sun.cookie || _oceanDirLight.cookie)return;
            _key=sun;
            _dayRotation=sun.transform.rotation;
            _reefRotation=Quaternion.FromToRotation(sun.transform.forward,_oceanDirLight.transform.forward)*_dayRotation;
            _dayColor=sun.color;
            _reefColor=_oceanDirLight.color;
            _linear=QualitySettings.activeColorSpace==ColorSpace.Linear;
            _dayIntensity=sun.intensity;
            _dayShadow=sun.shadowStrength;
        }

        void RestoreKey(){
            if(_key){
                _key.transform.rotation=_dayRotation;
                _key.color=_dayColor;
                _key.intensity=_dayIntensity;
                _key.shadowStrength=_dayShadow;
            }
            _key=null;_lastT=_lastDepth=-1f;_atDepth=false;
        }

        void TransferKey(float t,float depth){
            float sea=Mathf.Lerp(oceanLightMidIntensity,oceanLightAbyssIntensity,depth)*t;
            float level=_dayIntensity*(1f-t)+sea;
            float mix=level>1e-6f?sea/level:t;
            if(_lastT!=t){
                _key.transform.rotation=Quaternion.Slerp(_dayRotation,_reefRotation,mix);
                _key.color=t>=1?_reefColor:t<=0?_dayColor:(_linear?
                    Color.Lerp(_dayColor.linear,_reefColor.linear,mix).gamma:
                    Color.Lerp(_dayColor,_reefColor,mix));
                // The original underwater directional has no cast shadows.
                // Preserve that look without switching light or shadow type.
                _key.shadowStrength=_dayShadow*(1f-mix);
            }
            _key.intensity=level;
        }

        void SnapshotAtmosphere()
        {
            BindKey();
            VRRacing.Desktop.R161Trace.End("ocean.sharedKey",VRRacing.Desktop.R161Trace.Now,_key?1:0);
            _snapFogEnabled = RenderSettings.fog;
            _snapFogMode = RenderSettings.fogMode;
            _snapFogCol = RenderSettings.fogColor;
            _snapFogDens = RenderSettings.fogDensity;
            _snapSky = RenderSettings.skybox;
            _singleSky=_linkedSky && _snapSky==_linkedSky;
            _snapAmbMode = RenderSettings.ambientMode;
            _snapAmbInt = RenderSettings.ambientIntensity;
            _snapAmbSky = RenderSettings.ambientSkyColor;
            _snapAmbEq = RenderSettings.ambientEquatorColor;
            _snapAmbGnd = RenderSettings.ambientGroundColor;
            _hasSnapshot = true;
        }

        void ApplyUnderwaterBiosphere(float t, float dT)
        {
            if(_key && (!_key.isActiveAndEnabled || RenderSettings.sun!=_key))RestoreKey();
            if(!_atDepth && t>=1f){
                _atDepth=true;
                VRRacing.Desktop.R161Trace.End("ocean.fullDepth",VRRacing.Desktop.R161Trace.Now,_key?1:0);
            }
            // No repeated ambient-probe invalidation on the long flat portions.
            // Lamp circuits and the moving car still update on every frame.
            if(_key && t==_lastT && dT==_lastDepth && _singleSky &&
               _linkedSky && RenderSettings.skybox==_linkedSky){
                if(autoHeadlightsUnderwater && t>.12f)ApplyPlayerHeadlights(t,dT);
                return;
            }
            Material activeSky = _runtimeUnderwaterSkybox != null ? _runtimeUnderwaterSkybox : underwaterSkybox;
            if (activeSky != null)
            {
                if(t>.12f && !_below){
                    _below=true;
                    VRRacing.Desktop.R161Trace.End("ocean.keepSky",VRRacing.Desktop.R161Trace.Now,_singleSky?1:0);
                }
                if(_singleSky && _linkedSky && RenderSettings.skybox==_linkedSky){
                    if(_below)_linkedSky.SetFloat(WaterMode,dT);
                }else{
                    activeSky.SetFloat(ID_DEPTH,dT);
                    if(t>.12f && RenderSettings.skybox!=activeSky)RenderSettings.skybox=activeSky;
                }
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
                    if (l != null && l!=_key && l.type == LightType.Directional && l!=_oceanDirLight && l.enabled)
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

            if (_key)TransferKey(t,dT);
            else if (_oceanDirLight != null)
            {
                if (t > 0.02f && !_oceanDirLight.enabled) _oceanDirLight.enabled = true;
                float targetOceanInt = Mathf.Lerp(oceanLightMidIntensity, oceanLightAbyssIntensity, dT);
                _oceanDirLight.intensity = targetOceanInt * t;
            }

            _lastT=t;_lastDepth=dT;
            if (autoHeadlightsUnderwater && t > 0.12f)
            {
                ApplyPlayerHeadlights(t, dT);
            }
        }

        void IndexPlayerLamps(){
            double begin=VRRacing.Desktop.R161Trace.Now;
            _indexedCar=player;
            _indexedLighting=player.GetComponentInChildren<PG.CarLighting>(true);
            player.GetComponentsInChildren(true,_candidateSpots);
            VRRacing.Desktop.R161Trace.End("ocean.lampIndex",begin,_candidateSpots.Count);
        }

        void ApplyPlayerHeadlights(float t, float dT)
        {
            if (player == null) return;

            if (_headlightOwner != player)
            {
                RestorePlayerHeadlights();
                _headlightOwner = player;
                if(_indexedCar!=player)IndexPlayerLamps();
                _playerCarLighting=_indexedLighting;
                for (int i = 0; i < _candidateSpots.Count; i++)
                {
                    var l = _candidateSpots[i];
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
                // A stable beam must not invalidate the same light every
                // frame. Keep the live readback so external switches and
                // actual depth changes still get the original final values.
                float intensity=Mathf.Max(h.OrigIntensity,beamIntensity);
                float range=Mathf.Max(h.OrigRange,underwaterHeadlightRange);
                if(h.Light.intensity!=intensity)h.Light.intensity=intensity;
                if(h.Light.range!=range)h.Light.range=range;
                if(!h.Light.color.Equals(underwaterHeadlightColor))h.Light.color=underwaterHeadlightColor;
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
                _restoreBridge=false;
                _farCursor=0;
            }
        }

        bool _restoreBridge;
        void DrainBridge(int budget){
            int n=_hiddenBridgeRends.Count;
            int from=Mathf.Max(0,n-budget);
            for(int i=from;i<n;i++){
                var r=_hiddenBridgeRends[i];
                if(r)r.enabled=true;
            }
            _hiddenBridgeRends.RemoveRange(from,n-from);
            if(from==0){
                _restoreBridge=false;_farCursor=0;
                DiveTrace.End("finale.bridgeReady",DiveTrace.Now);
            }
        }

        void ExitBiosphereRestore(bool spread=false)
        {
            EndScan(2);_scanQuiet=0;
            RestoreKey();
            RestorePlayerHeadlights();
            if(spread){
                _restoreBridge=true;_farCursor=_bridgeDraw.Count;
                DiveTrace.End("finale.bridgeQueue",DiveTrace.Now,_hiddenBridgeRends.Count);
            }else SetBridgeVisible(true);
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
                if(_linkedSky)_linkedSky.SetFloat(WaterMode,-1f);
                _singleSky=false;_below=false;
                if (_snapSky != null && RenderSettings.skybox != _snapSky) RenderSettings.skybox = _snapSky;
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
            EndRoadScan(false);
            EndScan(2);
            ReportRoadScan();
            ReportScan();
            ReportReef();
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
