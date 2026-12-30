using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace VRRacing
{
    /// <summary>
    /// 城市段 AI 比赛运行时发车器（同时支持 Unity Editor 与 Standalone PCVR 构建）。
    ///
    /// 替代原先仅在 Assets/Editor/ 下生效的 CityRaceStarter：
    /// 1) 在主场景 RaceTest_NewTrack_2500 加载后自动挂载，确保打成独立 .exe 后 3 辆 AI 车同样正常发车；
    /// 2) 优先通过失活状态下初始化 PG.AIPath 触发其原生 Awake() 缓存路径，避免不必要的反射；
    /// 3) 全部为运行时临时节点，不污染、不修改磁盘上的场景资产。
    /// </summary>
    public sealed class CityRaceManager : MonoBehaviour
    {
        public const string TargetSceneName = "RaceTest_NewTrack_2500";
        const string DriverObjectName = "__CityRaceManager__";
        const string PathRootName = "__CityRacePath";
        const string PlayerName = "Player Car";
        static readonly string[] AiNames = { "AI Car 1", "AI Car 2", "AI Car 3" };

        static readonly Vector3 SpawnPos = new Vector3(1551.34f, 0f, 252.03f);
        static readonly Vector3 CityRegionCenter = new Vector3(1420f, 3f, 390f);

        const float CityHibernateDistSq = 950f * 950f;
        const float CityWakeDistSq = 700f * 700f;
        const float CityHibernateAltitudeY = 120f;
        const float CityWakeAltitudeY = 80f;
        const string RouteResourceName = "CityRaceRoute";

        const float WaypointLift = 0.55f;
        const float CarY = 3.4f;
        const float SampleSpacing = 6f;
        const float MaxSpeedMps = 26f;
        const float MinSpeedMps = 5f;
        const float LatAccelMax = 6f;

        static readonly float[][] FallbackCenter =
        {
            new float[]{1551.34f,252.03f}, new float[]{1536.39f,264.88f},
            new float[]{1524.92f,287.05f}, new float[]{1537.94f,306.11f},
            new float[]{1559.12f,319.33f}, new float[]{1569.40f,340.82f},
            new float[]{1567.41f,365.73f}, new float[]{1561.98f,390.02f},
            new float[]{1537.78f,394.62f}, new float[]{1513.39f,389.42f},
            new float[]{1488.62f,387.86f}, new float[]{1466.53f,397.97f},
            new float[]{1468.58f,422.74f}, new float[]{1479.70f,444.98f},
            new float[]{1486.23f,468.53f}, new float[]{1469.00f,485.01f},
            new float[]{1444.99f,491.89f}, new float[]{1420.42f,494.58f},
            new float[]{1397.45f,485.12f}, new float[]{1397.36f,463.34f},
            new float[]{1411.75f,443.00f}
        };

        static readonly PropertyInfo ProgressPointSetter =
            typeof(PG.PositioningAIControl).GetProperty(
                "ProgressPoint",
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);

        static bool autoStartEnabled = true;
        static bool sceneHookRegistered;

        public static bool AutoStartEnabled
        {
            get => autoStartEnabled;
            set => autoStartEnabled = value;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            sceneHookRegistered = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (!sceneHookRegistered)
            {
                sceneHookRegistered = true;
                SceneManager.sceneLoaded += OnSceneLoaded;
            }

            TrySpawnForScene(SceneManager.GetActiveScene());
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Single)
                TrySpawnForScene(scene);
        }

        static void TrySpawnForScene(Scene scene)
        {
            if (!autoStartEnabled || !scene.IsValid() || scene.name != TargetSceneName)
                return;

            if (GameObject.Find(DriverObjectName) != null)
                return;

            var go = new GameObject(DriverObjectName);
            go.hideFlags = HideFlags.HideInHierarchy | HideFlags.HideInInspector;
            go.AddComponent<CityRaceManager>();
        }

        // NEW R14.56. Time trials, drift, free drive and practice deliberately
        // disable R162Rivals before Start. They still own the player grid.
        static bool DesktopOwnsGrid => Desktop.R164Course.Ready &&
            (Desktop.R162Rivals.Current || (Desktop.R164Race.Current && Desktop.R195Event.Solo));

        public static void TriggerStartNow()
        {
            if (DesktopOwnsGrid) return;
            var existing = FindObjectOfType<CityRaceManager>();
            if (existing != null)
            {
                existing.StopAllCoroutines();
                existing.StartCoroutine(existing.RunStartSequence(0f));
                return;
            }

            var go = new GameObject(DriverObjectName);
            go.hideFlags = HideFlags.HideInHierarchy | HideFlags.HideInInspector;
            var mgr = go.AddComponent<CityRaceManager>();
            mgr.skipAutoStart = true;
            mgr.StartCoroutine(mgr.RunStartSequence(0f));
        }

        bool skipAutoStart;
        bool aiActive;
        bool aiHibernated;
        float nextCullCheckTime;
        Transform playerTransform;
        readonly GameObject[] cachedAiCars = new GameObject[3];
        GameObject cachedRacePath;

        void OnEnable()
        {
            PlayerVehicleSwitcher.PlayerVehicleChanged += OnPlayerVehicleChanged;
        }

        void OnDisable()
        {
            PlayerVehicleSwitcher.PlayerVehicleChanged -= OnPlayerVehicleChanged;
        }

        void OnPlayerVehicleChanged(PG.CarController car)
        {
            if (car != null) playerTransform = car.transform;
        }

        // NEW R14.24. A single fleet owns the entire route. Park the three
        // scene donors before the first physics step. Keep the baked manager
        // available in projects without the full-course runtime.
        bool HandOverGrid()
        {
            if (!DesktopOwnsGrid)
                return false;
            foreach (var name in AiNames)
            {
                var donor = FindIncludingInactive(name);
                if (donor && donor.activeSelf) donor.SetActive(false);
            }
            aiActive = false;
            Debug.Log("R164 grid owned by full-course race or solo mode");
            return true;
        }

        void Start()
        {
            if (HandOverGrid()) return;
            if (!skipAutoStart)
                StartCoroutine(RunStartSequence(0.5f));
        }

        void Update()
        {
            if (!aiActive || Time.unscaledTime < nextCullCheckTime)
                return;

            nextCullCheckTime = Time.unscaledTime + 0.5f;

            if (playerTransform == null)
            {
                var pgo = FindIncludingInactive(PlayerName);
                if (pgo != null) playerTransform = pgo.transform;
                if (playerTransform == null) return;
            }

            Vector3 p = playerTransform.position;
            float dx = p.x - CityRegionCenter.x;
            float dz = p.z - CityRegionCenter.z;
            float distSq = dx * dx + dz * dz;

            if (!aiHibernated && (distSq > CityHibernateDistSq || p.y > CityHibernateAltitudeY))
            {
                SetAiCarsActive(false);
                aiHibernated = true;
                Debug.Log("[CityRaceManager] 玩家已离开城市赛段，自动休眠 3 辆 AI 法拉利以释放 CPU/GPU 开销。");
            }
            else if (aiHibernated && distSq < CityWakeDistSq && p.y < CityWakeAltitudeY)
            {
                aiHibernated = false;
                SetAiCarsActive(true);
                Debug.Log("[CityRaceManager] 玩家返回城市赛段，已唤醒 3 辆 AI 车。");
            }
        }

        void SetAiCarsActive(bool active)
        {
            for (int i = 0; i < AiNames.Length; i++)
            {
                if (cachedAiCars[i] == null)
                    cachedAiCars[i] = FindIncludingInactive(AiNames[i]);
                if (cachedAiCars[i] != null && cachedAiCars[i].activeSelf != active)
                    cachedAiCars[i].SetActive(active);
            }

            var pathGo = cachedRacePath ? cachedRacePath : FindIncludingInactive(PathRootName);
            if (pathGo != null && pathGo.activeSelf != active)
                pathGo.SetActive(active);
        }

        IEnumerator RunStartSequence(float initialDelay)
        {
            // Settle the chosen vehicle while the entry fade still covers the grid.
            // Do not teleport it or zero the player's speed after releasing input.
            bool boarding = VRRacing.Desktop.R148Drive.Starting;
            if (boarding)
                yield return null; // PlayerVehicleSwitcher.Start binds the selected prefab.
            else if (initialDelay > 0f)
                yield return new WaitForSeconds(initialDelay);

            try
            {
                SetupRace(boarding);
            }
            catch (Exception e)
            {
                Debug.LogError("[CityRaceManager] 发车失败: " + e);
                yield break;
            }

            if (boarding)
            {
                while (VRRacing.Desktop.R148Drive.Starting)
                    yield return null;
                foreach (var opponent in cachedAiCars)
                    if (opponent != null) opponent.SetActive(true);
            }
            aiActive = true;
            aiHibernated = false;

            // 等待 AI 车激活后自身的 Start() 执行完毕，再将进度双重对齐起点
            yield return null;
            yield return null;
            yield return null;

            try
            {
                AlignProgress();
            }
            catch (Exception e)
            {
                Debug.LogError("[CityRaceManager] 对齐起点进度失败: " + e);
            }
        }

        static GameObject FindIncludingInactive(string targetName)
        {
            Scene active = SceneManager.GetActiveScene();
            if (active.IsValid() && active.isLoaded)
            {
                var roots = active.GetRootGameObjects();
                // The three cars and path are roots. Avoid walking unrelated scenery.
                for (int j = 0; j < roots.Length; j++)
                    if (roots[j].name == targetName) return roots[j];
                for (int i = 0; i < roots.Length; i++)
                {
                    if (roots[i].name == targetName)
                        return roots[i];
                    var found = FindChildRecursive(roots[i].transform, targetName);
                    if (found != null)
                        return found.gameObject;
                }
            }

            foreach (var go in FindObjectsOfType<GameObject>(true))
            {
                if (go.name == targetName)
                    return go;
            }
            return null;
        }

        static Transform FindChildRecursive(Transform parent, string targetName)
        {
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform c = parent.GetChild(i);
                if (c.name == targetName)
                    return c;
                Transform r = FindChildRecursive(c, targetName);
                if (r != null)
                    return r;
            }
            return null;
        }

        static void PlaceCar(GameObject go, Vector3 pos, float yaw)
        {
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            go.transform.SetPositionAndRotation(pos, rot);
            var rb = go.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.position = pos;
                rb.rotation = rot;
                rb.velocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
        }

        static bool TryLoadBakedRoute(out List<Vector3> route, out List<float> speeds)
        {
            var asset = Resources.Load<CityRaceRouteAsset>(RouteResourceName);
            if (asset != null && asset.Points != null && asset.SpeedLimits != null &&
                asset.Points.Length >= 2 && asset.Points.Length == asset.SpeedLimits.Length)
            {
                route = new List<Vector3>(asset.Points);
                speeds = new List<float>(asset.SpeedLimits);
                return true;
            }

            route = null;
            speeds = null;
            return false;
        }

        public static bool BuildRouteFromAirWalls(out List<Vector3> route, out List<float> speeds)
        {
            route = new List<Vector3>();
            speeds = new List<float>();

            var tfs = new List<Transform>();
            foreach (var go in FindObjectsOfType<GameObject>(true))
            {
                if (go.name.StartsWith("AirWall_", StringComparison.Ordinal))
                    tfs.Add(go.transform);
            }
            if (tfs.Count < 40) return false;

            tfs.Sort((a, b) => string.CompareOrdinal(a.name, b.name));

            var chains = new List<List<Transform>>();
            var cur = new List<Transform>();
            for (int i = 0; i < tfs.Count; i++)
            {
                if (cur.Count > 0)
                {
                    Vector3 a = cur[cur.Count - 1].position;
                    Vector3 b = tfs[i].position;
                    if (Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z)) > 8f)
                    {
                        chains.Add(cur);
                        cur = new List<Transform>();
                    }
                }
                cur.Add(tfs[i]);
            }
            chains.Add(cur);
            if (chains.Count < 2) return false;
            chains.Sort((a, b) => b.Count.CompareTo(a.Count));

            var sideA = chains[0];
            var sideB = chains[1];
            if (sideA.Count < 20 || sideB.Count < 20) return false;

            int n = Mathf.Min(sideA.Count, sideB.Count);
            var mid = new List<Vector3>(n);
            for (int i = 0; i < n; i++)
            {
                Vector3 pa = sideA[i].position;
                Vector3 pb = sideB[sideB.Count - 1 - i].position;
                mid.Add(new Vector3((pa.x + pb.x) * 0.5f, 0f, (pa.z + pb.z) * 0.5f));
            }

            if (Vector2.Distance(new Vector2(mid[0].x, mid[0].z), new Vector2(SpawnPos.x, SpawnPos.z)) >
                Vector2.Distance(new Vector2(mid[mid.Count - 1].x, mid[mid.Count - 1].z), new Vector2(SpawnPos.x, SpawnPos.z)))
            {
                mid.Reverse();
            }

            if (Vector2.Distance(new Vector2(mid[0].x, mid[0].z), new Vector2(SpawnPos.x, SpawnPos.z)) > 4f)
                mid.Insert(0, new Vector3(SpawnPos.x, 0f, SpawnPos.z));

            var pts = new List<Vector3> { mid[0] };
            float acc = 0f;
            for (int i = 1; i < mid.Count; i++)
            {
                acc += Vector3.Distance(mid[i - 1], mid[i]);
                if (acc >= SampleSpacing || i == mid.Count - 1)
                {
                    pts.Add(mid[i]);
                    acc = 0f;
                }
            }

            for (int i = 0; i < pts.Count; i++)
            {
                float y = 2.84f;
                if (Physics.Raycast(new Vector3(pts[i].x, 60f, pts[i].z), Vector3.down, out RaycastHit hit, 120f,
                        ~0, QueryTriggerInteraction.Ignore))
                {
                    y = hit.point.y;
                }
                pts[i] = new Vector3(pts[i].x, y + WaypointLift, pts[i].z);
            }

            var raw = new float[pts.Count];
            for (int i = 0; i < pts.Count; i++)
            {
                Vector3 p0 = pts[Mathf.Max(i - 2, 0)];
                Vector3 p1 = pts[i];
                Vector3 p2 = pts[Mathf.Min(i + 2, pts.Count - 1)];
                Vector3 d1 = p1 - p0;
                Vector3 d2 = p2 - p1;
                float arc = d1.magnitude + d2.magnitude;
                float ang = Vector3.Angle(d1, d2) * Mathf.Deg2Rad;
                float radius = ang > 1e-4f ? arc / ang : 1e5f;
                raw[i] = Mathf.Clamp(Mathf.Sqrt(LatAccelMax * radius), MinSpeedMps, MaxSpeedMps);
            }

            for (int i = 0; i < pts.Count; i++)
            {
                float v = raw[i];
                for (int k = 1; k <= 3; k++)
                    v = Mathf.Min(v, raw[Mathf.Min(i + k, raw.Length - 1)]);
                speeds.Add(v);
            }

            route = pts;
            return true;
        }

        static void GetGrid(out Vector3 basePos, out Vector3 dir, out Vector3 right, out float yaw)
        {
            var pathGo = FindIncludingInactive(PathRootName);
            dir = new Vector3(-0.76f, 0f, 0.65f);
            if (pathGo != null && pathGo.transform.childCount >= 2)
            {
                Vector3 a = pathGo.transform.GetChild(0).position;
                Vector3 b = pathGo.transform.GetChild(1).position;
                Vector3 d = new Vector3(b.x - a.x, 0f, b.z - a.z);
                if (d.sqrMagnitude > 0.01f) dir = d.normalized;
            }
            right = Vector3.Cross(Vector3.up, dir).normalized;
            yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            basePos = new Vector3(SpawnPos.x, CarY, SpawnPos.z);
        }

        void SetupRace(bool holdOpponents)
        {
            string routeSource = "baked";
            if (!TryLoadBakedRoute(out List<Vector3> pts, out List<float> speeds))
            {
                routeSource = "airwalls";
                if (!BuildRouteFromAirWalls(out pts, out speeds))
                {
                    routeSource = "fallback";
                    Debug.LogWarning("[CityRaceManager] 空气墙不足，回退到兜底中心线。");
                    pts = new List<Vector3>(FallbackCenter.Length);
                    speeds = new List<float>(FallbackCenter.Length);
                    for (int i = 0; i < FallbackCenter.Length; i++)
                    {
                        pts.Add(new Vector3(FallbackCenter[i][0], 2.84f + WaypointLift, FallbackCenter[i][1]));
                        speeds.Add(15f);
                    }
                }
            }

            var old = FindIncludingInactive(PathRootName);
            if (old != null) DestroyImmediate(old);

            // 先在失活状态组装好 Waypoints，再 SetActive(true) 让 PG.AIPath.Awake() 原生构建缓存（零反射）
            var root = new GameObject(PathRootName);
            cachedRacePath = root;
            root.SetActive(false);

            var path = root.AddComponent<PG.AIPath>();
            var wps = new List<PG.AIPath.WaypointData>(pts.Count);
            for (int i = 0; i < pts.Count; i++)
            {
                var wgo = new GameObject("WP" + i.ToString("D3"));
                wgo.transform.SetParent(root.transform, false);
                wgo.transform.position = pts[i];
                wps.Add(new PG.AIPath.WaypointData(wgo.transform, 2f, 2f, speeds[i]));
            }
            path.Waypoints = wps;
            path.LoopedPath = false;
            path.MaxSpeedLimit = MaxSpeedMps;
            root.SetActive(true);

            GetGrid(out Vector3 basePos, out Vector3 dir, out Vector3 right, out float yaw);
            float[][] slots =
            {
                new float[]{ 0f, -2.6f},   // Player
                new float[]{ 0f,  2.6f},   // AI 1
                new float[]{-7f, -2.6f},   // AI 2
                new float[]{-7f,  2.6f}    // AI 3
            };

            Vector3 SlotPos(int slot) => basePos + dir * slots[slot][0] + right * slots[slot][1];

            var player = FindIncludingInactive(PlayerName);
            if (player != null)
            {
                playerTransform = player.transform;
                PlaceCar(player, SlotPos(0), yaw);
            }

            for (int i = 0; i < AiNames.Length; i++)
            {
                var go = FindIncludingInactive(AiNames[i]);
                cachedAiCars[i] = go;
                if (go == null)
                {
                    Debug.LogWarning("[CityRaceManager] 未找到 " + AiNames[i]);
                    continue;
                }

                PlaceCar(go, SlotPos(i + 1), yaw);
                // These three AI overrides omit the stock 812 wheel tuner.
                // Start applies its default 30 m/s, 24/6 substeps after Wheel.Awake.
                // Leave Settings null, keeping the global physics timestep unchanged.
                if (go.GetComponent<PG.RaceAIControl>() && go.GetComponent<PG.CarController>() &&
                    !go.GetComponent<VehicleSubstepTuner>())
                    go.AddComponent<VehicleSubstepTuner>();
                go.SetActive(!holdOpponents);

                var ctrl = go.GetComponent<PG.RaceAIControl>();
                var cc = go.GetComponent<PG.CarController>();
                if (ctrl != null)
                {
                    ctrl.AIPath = path;
                    if (cc != null)
                        cc.CarControl = ctrl;
                }
            }

            Debug.Log($"[CityRaceManager] 运行时发车完成（{routeSource}）：路线 {path.Length:F0} m / {pts.Count} 点，3 辆 AI 已放出，yaw={yaw:F1}");
        }

        static void AlignProgress()
        {
            var pathGo = FindIncludingInactive(PathRootName);
            if (pathGo == null) return;
            var path = pathGo.GetComponent<PG.AIPath>();
            if (path == null) return;

            GetGrid(out Vector3 basePos, out Vector3 dir, out Vector3 right, out float yaw);
            float[][] slots =
            {
                new float[]{ 0f,  2.6f},
                new float[]{-7f, -2.6f},
                new float[]{-7f,  2.6f}
            };

            for (int i = 0; i < AiNames.Length; i++)
            {
                var go = FindIncludingInactive(AiNames[i]);
                if (go == null || !go.activeInHierarchy) continue;

                var ctrl = go.GetComponent<PG.RaceAIControl>();
                if (ctrl == null) continue;

                float prog = i * 1.5f;
                ctrl.ProgressDistance = prog;
                ProgressPointSetter?.SetValue(ctrl, path.GetRoutePoint(prog), null);

                var cc = go.GetComponent<PG.CarController>();
                if (cc != null && !ReferenceEquals(cc.CarControl, ctrl))
                    cc.CarControl = ctrl;

                PlaceCar(go, basePos + dir * slots[i][0] + right * slots[i][1], yaw);
            }
        }
    }
}
