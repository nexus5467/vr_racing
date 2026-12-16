// 城市段 AI 比赛发车器（仅编辑器，不进 Build）
// ---------------------------------------------------------------------------
// 用途：Play 模式进入后，自动在城市段出生点建立起跑线，放出 3 辆 AI 车，
//       让它们沿城市段完整路线自动驾驶（出生点 -> 传送门，约 1180 m），
//       玩家可与之同场竞速。
//
// 路线来源（2026-12-14 修正）：
//   · 不再使用 .workbuddy/_center_city.csv —— 那份只有 484 m，终点停在路中间，
//     离传送门（1233.5, 5.9, 498.8）还有 185 m，是残缺数据。
//   · 改为运行时从场景里已有的 788 段空气墙（AirWall_0000..0787）重建：
//     墙体沿赛道两侧成链排布（每链约 392 段、段距 2.9 m），
//     把两条最长链反向配对取中点即得中心线（两侧间距中位 23.9 m）。
//     这样路线永远跟空气墙一致，不需要额外数据文件。
//
// 关键背景：
//   · 场景里 3 辆 AI Car 默认是"禁用"的（activeInHierarchy=false），
//     且没有 AIPath 路线 → 直接进 Play 它们不会动。
//   · 这套 AI（PG.RaceAIControl）只能沿场景中的 AIPath 自动驾驶；
//     传送门只传送 "Player Car"，跨海桥是独立场景，所以 AI 无法跟到后续赛段，
//     比赛范围固定为城市段。
//   · AI 车在 Play 开始前处于非激活，Awake/Start 从未执行。发车时必须：
//       1) 先把车放到起跑线，再 SetActive(true)；
//       2) 手动补做 CarControl 绑定（Awake 没跑）；
//       3) 手动 Invoke Start()，并用 ProgressDistance + ProgressPoint 双重对齐起点
//          （只改进度不改进度点，FixedUpdate 会把车推回终点判定 Finished）。
//
// 设计约束：
//   · 全部是运行时改动（新建的 AIPath/waypoint 挂在临时根、退出 Play 自动销毁），
//     不改、不保存任何场景资产 → 主场景的 dirty 状态不受影响。
// ---------------------------------------------------------------------------
#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace VRRacing.EditorTools
{
    [InitializeOnLoad]
    public static class CityRaceStarter
    {
        const string PathRoot = "__CityRacePath";
        const string PlayerName = "Player Car";
        static readonly string[] AiNames = { "AI Car 1", "AI Car 2", "AI Car 3" };

        // 出生点（玩家车实际停放处），也是起跑线基准
        static readonly Vector3 SpawnPos = new Vector3(1551.34f, 0f, 252.03f);

        const float WaypointLift = 0.55f;   // 路面上方一点，对齐车辆质心
        const float CarY = 3.4f;            // 起跑车身初始 y（略高于路面，靠重力落地）
        const float SampleSpacing = 6f;     // 中心线重采样间距（m）
        const float MaxSpeedMps = 26f;      // 直道限速（m/s，≈94 km/h）
        const float MinSpeedMps = 5f;       // 发夹弯下限
        const float LatAccelMax = 6f;       // 过弯允许侧向加速度（决定逐点限速）

        // 空气墙缺失时的兜底中心线（旧数据，仅保证不崩）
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

        static bool _enabled = true;

        static CityRaceStarter()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        const string DriverObj = "__CityRaceDriver__";

        static void OnPlayModeChanged(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredPlayMode && _enabled)
            {
                if (GameObject.Find(DriverObj) == null)
                {
                    var go = new GameObject(DriverObj);
                    go.hideFlags = HideFlags.HideInHierarchy | HideFlags.HideInInspector;
                    go.AddComponent<CityRaceDriver>();
                    UnityEngine.Object.DontDestroyOnLoad(go);
                }
            }
        }

        // 运行时 driver：等 Play 稳定 0.5 s 后再发车，避开 EnteredPlayMode 时
        // AI 车生命周期（Awake/Start）尚未完成的时序混乱。
        public sealed class CityRaceDriver : MonoBehaviour
        {
            System.Collections.IEnumerator Start()
            {
                yield return new WaitForSeconds(0.5f);
                try { SetupRace(); }
                catch (Exception e) { Debug.LogError("[CityRace] 发车失败: " + e); }
                // SetActive 触发的 AI Start 在 SetupRace 返回后才执行，会覆盖进度。
                yield return null;
                yield return null;
                yield return null;
                try { AlignProgress(); }
                catch (Exception e) { Debug.LogError("[CityRace] 对齐失败: " + e); }
                Destroy(this);
            }
        }

        // 在 AI 的 Start 全部完成之后，把 3 辆车的进度与进度点双重对齐到起点。
        static void AlignProgress()
        {
            var pathGo = FindIncludingInactive(PathRoot);
            if (!pathGo) { Debug.LogError("[CityRace] AlignProgress: 路径丢失"); return; }
            var path = pathGo.GetComponent<PG.AIPath>();
            var pdProp = typeof(PG.PositioningAIControl).GetProperty("ProgressDistance", BindingFlags.Public | BindingFlags.Instance);
            var ppProp = typeof(PG.PositioningAIControl).GetProperty("ProgressPoint", BindingFlags.Public | BindingFlags.Instance);
            GetGrid(out Vector3 basePos, out Vector3 dir, out Vector3 right, out float yaw);
            float[][] slots = { new float[]{0f,2.6f}, new float[]{-7f,-2.6f}, new float[]{-7f,2.6f} };
            for (int i = 0; i < AiNames.Length; i++)
            {
                var go = FindIncludingInactive(AiNames[i]);
                if (!go || !go.activeInHierarchy) continue;
                var ctrl = go.GetComponent<PG.RaceAIControl>();
                if (!ctrl) continue;
                float prog = i * 1.5f;
                pdProp.SetValue(ctrl, prog, null);
                ppProp.SetValue(ctrl, path.GetRoutePoint(prog), null);
                var cc = go.GetComponent<PG.CarController>();
                if (cc && cc.CarControl != ctrl) cc.CarControl = ctrl;
                PlaceCar(go, basePos + dir * slots[i][0] + right * slots[i][1], yaw);
            }
            Debug.Log("[CityRace] 进度已在 AI Start 之后对齐起点。");
        }

        [MenuItem("VR Racing/Race/城市段发车（开）")]
        static void EnableMenu() { _enabled = true; Debug.Log("[CityRace] 已开启：下次进 Play 自动发车。"); }

        [MenuItem("VR Racing/Race/城市段发车（关）")]
        static void DisableMenu() { _enabled = false; Debug.Log("[CityRace] 已关闭：进 Play 不自动发车。"); }

        [MenuItem("VR Racing/Race/立即发车（Play 中）")]
        static void NowMenu()
        {
            if (!EditorApplication.isPlaying) { Debug.LogWarning("[CityRace] 需先进入 Play。"); return; }
            try { SetupRace(); }
            catch (Exception e) { Debug.LogError("[CityRace] 发车失败: " + e); }
        }

        static GameObject FindIncludingInactive(string name)
        {
            foreach (var go in UnityEngine.Object.FindObjectsOfType<GameObject>(true))
                if (go.name == name) return go;
            return null;
        }

        static void PlaceCar(GameObject go, Vector3 pos, float yaw)
        {
            // 同时设 transform 与 rigidbody，保证同帧 transform.position 就是新位置
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0, yaw, 0);
            var rb = go.GetComponent<Rigidbody>();
            rb.position = pos; rb.rotation = Quaternion.Euler(0, yaw, 0);
            rb.velocity = Vector3.zero; rb.angularVelocity = Vector3.zero;
        }

        // ------------------------------------------------------------------
        // 从空气墙重建中心线
        // ------------------------------------------------------------------
        static bool BuildRouteFromAirWalls(out List<Vector3> route, out List<float> speeds)
        {
            route = new List<Vector3>();
            speeds = new List<float>();

            var tfs = new List<Transform>();
            foreach (var go in UnityEngine.Object.FindObjectsOfType<GameObject>(true))
                if (go.name.StartsWith("AirWall_")) tfs.Add(go.transform);
            if (tfs.Count < 40) return false;

            tfs.Sort((a, b) => string.CompareOrdinal(a.name, b.name));

            // 按间距断开成链（相邻链之间有跨到另一侧的 15~18 m 跳变）
            var chains = new List<List<Transform>>();
            var cur = new List<Transform>();
            for (int i = 0; i < tfs.Count; i++)
            {
                if (cur.Count > 0)
                {
                    Vector3 a = cur[cur.Count - 1].position, b = tfs[i].position;
                    if (Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z)) > 8f)
                    {
                        chains.Add(cur); cur = new List<Transform>();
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

            // 反向配对：两条链沿相反方向存储，A[i] 对 B[last-i]
            int n = Mathf.Min(sideA.Count, sideB.Count);
            var mid = new List<Vector3>(n);
            for (int i = 0; i < n; i++)
            {
                Vector3 pa = sideA[i].position;
                Vector3 pb = sideB[sideB.Count - 1 - i].position;
                mid.Add(new Vector3((pa.x + pb.x) * 0.5f, 0f, (pa.z + pb.z) * 0.5f));
            }

            // 朝向：让靠近出生点的一端在前
            if (Vector2.Distance(new Vector2(mid[0].x, mid[0].z), new Vector2(SpawnPos.x, SpawnPos.z)) >
                Vector2.Distance(new Vector2(mid[mid.Count - 1].x, mid[mid.Count - 1].z), new Vector2(SpawnPos.x, SpawnPos.z)))
                mid.Reverse();

            // 出生点补在最前（空气墙从门内开始，可能比发车线靠前十几米）
            if (Vector2.Distance(new Vector2(mid[0].x, mid[0].z), new Vector2(SpawnPos.x, SpawnPos.z)) > 4f)
                mid.Insert(0, new Vector3(SpawnPos.x, 0f, SpawnPos.z));

            // 重采样到固定间距
            var pts = new List<Vector3> { mid[0] };
            float acc = 0f;
            for (int i = 1; i < mid.Count; i++)
            {
                acc += Vector3.Distance(mid[i - 1], mid[i]);
                if (acc >= SampleSpacing || i == mid.Count - 1)
                {
                    pts.Add(mid[i]); acc = 0f;
                }
            }

            // 取路面高度
            for (int i = 0; i < pts.Count; i++)
            {
                RaycastHit hit;
                float y = 2.84f;
                if (Physics.Raycast(new Vector3(pts[i].x, 60f, pts[i].z), Vector3.down, out hit, 120f,
                        ~0, QueryTriggerInteraction.Ignore))
                    y = hit.point.y;
                pts[i] = new Vector3(pts[i].x, y + WaypointLift, pts[i].z);
            }

            // 逐点限速：按三点曲率估半径，v = sqrt(a_lat * R)
            var raw = new float[pts.Count];
            for (int i = 0; i < pts.Count; i++)
            {
                Vector3 p0 = pts[Mathf.Max(i - 2, 0)];
                Vector3 p1 = pts[i];
                Vector3 p2 = pts[Mathf.Min(i + 2, pts.Count - 1)];
                Vector3 d1 = p1 - p0, d2 = p2 - p1;
                float arc = d1.magnitude + d2.magnitude;
                float ang = Vector3.Angle(d1, d2) * Mathf.Deg2Rad;
                float R = ang > 1e-4f ? arc / ang : 1e5f;
                raw[i] = Mathf.Clamp(Mathf.Sqrt(LatAccelMax * R), MinSpeedMps, MaxSpeedMps);
            }
            // 提前减速：取前方 3 点的最小值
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
            var pathGo = FindIncludingInactive(PathRoot);
            dir = new Vector3(-0.76f, 0f, 0.65f);
            if (pathGo && pathGo.transform.childCount >= 2)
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

        static void SetupRace()
        {
            // 1. 重建路线
            List<Vector3> pts;
            List<float> speeds;
            if (!BuildRouteFromAirWalls(out pts, out speeds))
            {
                Debug.LogWarning("[CityRace] 空气墙不足，回退到旧中心线。");
                pts = new List<Vector3>();
                speeds = new List<float>();
                for (int i = 0; i < FallbackCenter.Length; i++)
                {
                    pts.Add(new Vector3(FallbackCenter[i][0], 2.84f + WaypointLift, FallbackCenter[i][1]));
                    speeds.Add(15f);
                }
            }

            // 2. 建 AIPath + waypoint
            var old = FindIncludingInactive(PathRoot);
            if (old) UnityEngine.Object.DestroyImmediate(old);

            var root = new GameObject(PathRoot);
            var path = root.AddComponent<PG.AIPath>();
            var wps = new List<PG.AIPath.WaypointData>();
            for (int i = 0; i < pts.Count; i++)
            {
                var wgo = new GameObject("WP" + i.ToString("D3"));
                wgo.transform.SetParent(root.transform);
                wgo.transform.position = pts[i];
                wps.Add(new PG.AIPath.WaypointData(wgo.transform, 2f, 2f, speeds[i]));
            }
            path.Waypoints = wps;
            path.LoopedPath = false;
            path.MaxSpeedLimit = MaxSpeedMps;

            // Awake() 在 AddComponent 时已用空列表跑过，这里重建内部缓存
            var cache = typeof(PG.AIPath).GetMethod("CachePositionsAndDistances", BindingFlags.NonPublic | BindingFlags.Instance);
            cache.Invoke(path, null);
            typeof(PG.AIPath).GetField("PointsCount", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(path, pts.Count);
            float length = path.Length;

            // 3. 起跑线
            GetGrid(out Vector3 basePos, out Vector3 dir, out Vector3 right, out float yaw);
            float[][] slots =
            {
                new float[]{ 0f, -2.6f},   // Player
                new float[]{ 0f,  2.6f},   // AI 1
                new float[]{-7f, -2.6f},   // AI 2
                new float[]{-7f,  2.6f}    // AI 3
            };
            Func<int, Vector3> place = (slot) => basePos + dir * slots[slot][0] + right * slots[slot][1];

            var player = FindIncludingInactive(PlayerName);
            if (player) PlaceCar(player, place(0), yaw);

            // 4. AI 车
            var startM = typeof(PG.RaceAIControl).GetMethod("Start", BindingFlags.Public | BindingFlags.Instance);
            var pdProp = typeof(PG.PositioningAIControl).GetProperty("ProgressDistance", BindingFlags.Public | BindingFlags.Instance);
            var ppProp = typeof(PG.PositioningAIControl).GetProperty("ProgressPoint", BindingFlags.Public | BindingFlags.Instance);
            for (int i = 0; i < AiNames.Length; i++)
            {
                var go = FindIncludingInactive(AiNames[i]);
                if (!go) { Debug.LogWarning("[CityRace] " + AiNames[i] + " 未找到"); continue; }

                PlaceCar(go, place(i + 1), yaw);
                go.SetActive(true);

                var ctrl = go.GetComponent<PG.RaceAIControl>();
                ctrl.AIPath = path;
                var cc = go.GetComponent<PG.CarController>();
                cc.CarControl = ctrl;

                try { startM.Invoke(ctrl, null); }
                catch (Exception e) { Debug.LogWarning("[CityRace] " + AiNames[i] + " Start: " + e.Message); }

                float prog = i * 1.5f;
                pdProp.SetValue(ctrl, prog, null);
                ppProp.SetValue(ctrl, path.GetRoutePoint(prog), null);
                PlaceCar(go, place(i + 1), yaw);
            }

            Debug.Log("[CityRace] 发车完成：路线 " + length.ToString("F0") + " m / " + pts.Count +
                      " 点（空气墙重建），3 辆 AI 已放出，玩家 pole 位。yaw=" + yaw.ToString("F1"));
        }
    }
}
#endif
