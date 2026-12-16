// 赛段传送热键（仅编辑器，不进 Build）
// ---------------------------------------------------------------------------
// 用途：Play 模式下按 Ctrl+Alt+数字 直接把 Player Car 摆到赛段关键点，不用从头跑。
//
// v2 修复（2026-12-14 09:2x）：
//   原实现把 Input.GetKeyDown 放在 EditorApplication.update 里 → 编辑器帧与游戏帧
//   不同步，Play 模式下按键读不到。改为在 Play 模式自动挂一个隐藏的运行时
//   MonoBehaviour，在其 Update() 里读键（游戏帧，可靠）。另加可视化面板可点按钮。
//
// 设计约束：
//   · 只改运行时 Transform/Rigidbody，不碰车辆脚本、不碰场景资产 → 退出 Play 自动回滚。
//   · 键位用 Ctrl+Alt+ 修饰，避免和 KeyboardDriverInput / G923DriverInput 抢键。
//   · 桥上两个点需要 Bridge_Standalone 场景先加载好，否则车会掉海。
//     先把车挪到 PORT_C 前 300 m 触发 BridgeSceneStreamer 预加载，加载完再落点。
//
// 点位来源：2026-12-14 从路面网格顶面点云实测中心线（不是设计 JSON）。
// ---------------------------------------------------------------------------
#if UNITY_EDITOR
using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using VRRacing.BridgeExt;

namespace VRRacing.EditorTools
{
    [InitializeOnLoad]
    public static class SegmentTeleportHotkeys
    {
        const string CarName = "Player Car";
        const string BridgeSceneName = "Bridge_Standalone";
        const string DriverObjectName = "__SegTeleportDriver__";

        struct Spot
        {
            public string label;
            public Vector3 pos;
            public float yaw;
            public bool needsBridge;

            public Spot(string label, float x, float y, float z, float yaw, bool needsBridge = false)
            {
                this.label = label;
                this.pos = new Vector3(x, y, z);
                this.yaw = yaw;
                this.needsBridge = needsBridge;
            }
        }

        const float DropUp = 0.8f;

        // 顺序 = 行车顺序：城市段 → 传送门 → 螺旋 → 入场段 → 主赛道 → 出口段 → 跨海桥
        static readonly Spot[] Spots =
        {
            new Spot("1  城市段起点（出生）",      1551.34f,  2.69f + DropUp,  252.03f,  -27.5f),
            new Spot("2  城市段尽头 / 传送门前",   1411.75f,  2.84f + DropUp,  443.00f,  -72.9f),
            new Spot("3  螺旋顶 / 传送落点",        642.41f, 549.92f + DropUp, 1047.49f,  -49.1f),
            new Spot("4  螺旋中段",                   4.58f, 415.37f + DropUp,  448.66f,  123.6f),
            new Spot("5  螺旋下段",                 196.93f, 220.33f + DropUp,  503.22f,   96.2f),
            new Spot("6  PORT_A 入场→主赛道",      -302.18f,  50.83f + DropUp,  -36.94f, -149.9f),
            new Spot("7  主赛道中点",              -117.51f,  27.78f + DropUp,  158.79f, -167.5f),
            new Spot("8  PORT_B 主赛道→出口段",    -204.30f,  62.03f + DropUp,   68.52f, -103.3f),
            new Spot("9  出口段中点",              -825.73f,  46.39f + DropUp,  -83.79f,  -95.0f),
            new Spot("0  PORT_C 出口段→跨海桥",   -1472.80f,  42.00f + DropUp, -140.22f,  -95.0f),
            new Spot("-  跨海桥中段",             -2768.20f,  78.00f + DropUp, -256.90f,  -95.0f, true),  // 实测桥面拱顶 y=78（非设计线性插值47）
            new Spot("=  PORT_D 桥末端",          -4063.31f,  52.00f + DropUp, -369.81f,  -95.0f, true),
        };

        static readonly Spot BridgePreload =
            new Spot("桥预载点（PORT_C 前 300 m）", -1174.40f, 43.24f + DropUp, -114.20f, -95.0f);

        static readonly KeyCode[] Keys =
        {
            KeyCode.Alpha1, KeyCode.Alpha2, KeyCode.Alpha3, KeyCode.Alpha4,
            KeyCode.Alpha5, KeyCode.Alpha6, KeyCode.Alpha7, KeyCode.Alpha8,
            KeyCode.Alpha9, KeyCode.Alpha0, KeyCode.Minus,  KeyCode.Equals,
        };

        static bool _waiting;
        static Spot _pending;
        static double _deadline;

        static SegmentTeleportHotkeys()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        static void OnPlayModeChanged(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredPlayMode)
            {
                if (GameObject.Find(DriverObjectName) == null)
                {
                    var go = new GameObject(DriverObjectName);
                    go.hideFlags = HideFlags.HideInHierarchy | HideFlags.HideInInspector;
                    go.AddComponent<SegmentTeleportDriver>();
                    UnityEngine.Object.DontDestroyOnLoad(go);
                    Debug.Log("[SegTeleport] 热键驱动器已挂载：Ctrl+1..9/0/-/=（Shift 也行），或用菜单「VR Racing/Teleport/传送面板」点按钮。");
                }
            }
            else if (change == PlayModeStateChange.ExitingPlayMode)
            {
                _waiting = false;
            }
        }

        // 由运行时 Driver 的 Update() 每帧调用（游戏帧，读键可靠）
        internal static void PollInput()
        {
            if (_waiting)
            {
                if (BridgeReady() || EditorApplication.timeSinceStartup > _deadline)
                {
                    _waiting = false;
                    Apply(_pending);
                }
                return;
            }

            if (!ModifierDown()) return;
            for (int i = 0; i < Spots.Length && i < Keys.Length; i++)
            {
                if (Input.GetKeyDown(Keys[i]))
                {
                    Request(i);
                    return;
                }
            }
        }

        static bool ModifierDown()
        {
            // 注意：Alt 在 Windows 会激活菜单栏、让 Game 视图失焦 → 数字键读不到。
            // 所以修饰键用 Ctrl 或 Shift 任一即可（都认，兼容老习惯的 Ctrl+Alt）。
            bool ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
            bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            return ctrl || shift;
        }

        // ------------------------------------------------------------------ 传送

        internal static void Request(int index)
        {
            if (index < 0 || index >= Spots.Length) return;
            var s = Spots[index];
            if (!s.needsBridge || BridgeReady())
            {
                Apply(s);
                return;
            }

            _pending = s;
            _waiting = true;
            _deadline = EditorApplication.timeSinceStartup + 15.0;
            Apply(BridgePreload);
            Debug.Log("[SegTeleport] 桥场景未加载：已把车放到 PORT_C 前 300 m 触发预加载，" +
                      "加载完成后会自动跳到「" + s.label + "」。");
        }

        internal static void ApplyByIndex(int index)
        {
            if (index >= 0 && index < Spots.Length) Apply(Spots[index]);
        }

        internal static string SpotLabel(int index)
        {
            return index >= 0 && index < Spots.Length ? Spots[index].label : "";
        }

        static void Apply(Spot s)
        {
            // 关键修复（2026-12-14）：BridgeSceneStreamer 在过接缝时会 Swap()，把主赛道
            // 渲染体全部关掉（碰撞体保留）。若之前去过桥，传回主赛段就会「车站在路上但
            // 看不见路」。所以传送到非桥点时，若 streamer 处于 swapped 状态，先 Restore()。
            if (!s.needsBridge) RestoreMainSceneIfNeeded();

            var car = GameObject.Find(CarName);
            if (car == null)
            {
                Debug.LogError("[SegTeleport] 场景里找不到 " + CarName);
                return;
            }

            var rot = Quaternion.Euler(0f, s.yaw, 0f);
            var rb = car.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.position = s.pos;
                rb.rotation = rot;
                rb.velocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
                rb.WakeUp();
            }
            else
            {
                car.transform.SetPositionAndRotation(s.pos, rot);
            }

            Debug.Log(string.Format("[SegTeleport] → {0}   pos={1}  yaw={2:F1}",
                s.label, s.pos.ToString("F2"), s.yaw));
        }

        // ------------------------------------------------------------------ 桥状态

        static bool BridgeReady()
        {
            var scene = SceneManager.GetSceneByName(BridgeSceneName);
            if (!scene.IsValid() || !scene.isLoaded) return false;

            var st = UnityEngine.Object.FindObjectOfType<BridgeSceneStreamer>();
            if (st == null) return true;

            var f = typeof(BridgeSceneStreamer).GetField("_loadDone",
                BindingFlags.NonPublic | BindingFlags.Instance);
            return f == null || (bool)f.GetValue(st);
        }

        // 桥 Swap() 隐藏了主赛道渲染体时，恢复它们（ReadOnly：只调 streamer 的公开 Restore）
        static void RestoreMainSceneIfNeeded()
        {
            var st = UnityEngine.Object.FindObjectOfType<BridgeSceneStreamer>();
            if (st == null) return;
            var f = typeof(BridgeSceneStreamer).GetField("_swapped",
                BindingFlags.NonPublic | BindingFlags.Instance);
            if (f != null && (bool)f.GetValue(st))
            {
                st.Restore();
                Debug.Log("[SegTeleport] 已恢复主赛道路面渲染（桥流此前 Swap 隐藏了路面）。");
            }
        }

        // ------------------------------------------------------------------ 菜单

        [MenuItem("VR Racing/Teleport/传送面板")]
        static void OpenPanel()
        {
            var w = EditorWindow.GetWindow<SegmentTeleportWindow>("赛段传送");
            w.Show();
        }

        [MenuItem("VR Racing/Teleport/打印赛段传送点表 %&t")]
        static void DumpSpots()
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("[SegTeleport] 赛段传送点（Play 模式按 Ctrl+Alt+键）：");
            for (int i = 0; i < Spots.Length; i++)
                sb.AppendLine(string.Format("  {0,-28} pos={1}  yaw={2:F1}{3}",
                    Spots[i].label, Spots[i].pos.ToString("F2"), Spots[i].yaw,
                    Spots[i].needsBridge ? "  [需桥场景]" : ""));
            Debug.Log(sb.ToString());
        }
    }

    // 运行时驱动器：只在 Play 模式存在，退出 Play 自动销毁，不写入场景
    public sealed class SegmentTeleportDriver : MonoBehaviour
    {
        void Update()
        {
            SegmentTeleportHotkeys.PollInput();
        }
    }

    // 可点击面板：不依赖按键捕获，最稳的传送入口
    public sealed class SegmentTeleportWindow : EditorWindow
    {
        void OnGUI()
        {
            EditorGUILayout.LabelField("赛段传送（Play 模式下点击）", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "点击按钮直接把车摆到对应赛段。若按钮无反应，请先进入 Play 模式。\n" +
                "也可在 Game 视图按 Ctrl+1..9 / 0 / - / =（Shift 也行）。", MessageType.Info);

            for (int i = 0; i < 12; i++)
            {
                if (GUILayout.Button(SegmentTeleportHotkeys.SpotLabel(i), GUILayout.Height(26)))
                {
                    SegmentTeleportHotkeys.Request(i);
                }
            }
        }
    }
}
#endif
