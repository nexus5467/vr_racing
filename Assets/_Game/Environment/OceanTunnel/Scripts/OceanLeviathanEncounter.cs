using UnityEngine;

namespace VRRacing.OceanTunnel
{
    /// <summary>
    /// 冲出海底山丘岩洞后的「深渊利维坦压轴登场」电影级触发控制器：
    /// 1) 平时隐藏在深渊远端暗影迷雾中待命；
    /// 2) 当玩家赛车冲到海底山洞出口附近（triggerCenter 半径内）时瞬间触发入场：
    ///    利维坦从正前方幽暗深渊中亮起生物荧光，沿精确计算的 3D 三次贝塞尔曲线迎面低空掠过玻璃穹顶上方
    ///    （严格保持穹顶外侧安全净空，绝不穿模），带来遮天蔽日的巨物压迫感；
    /// 3) 入场飞掠完成后，平滑衔接转入深渊大环绕巡游（OceanCreaturePatrol）；
    /// 4) 若玩家传回桥面/远离深渊（> resetDistance），自动重置，保证每次试跑都能再次吃到完整压轴镜头！
    /// </summary>
    [DefaultExecutionOrder(50)]
    public class OceanLeviathanEncounter : MonoBehaviour
    {
        [Header("触发点（设在海底山丘岩洞出口处）")]
        public Vector3 triggerCenter;
        public float triggerRadius = 125f;
        public float resetDistance = 900f;

        [Header("电影级低空掠顶贝塞尔曲线控制点（世界坐标，全部高于玻璃穹顶安全净空）")]
        public Vector3 p0Start;     // 远端深渊迷雾起点（洞口正前方偏右）
        public Vector3 p1Approach;  // 迎面迫近点
        public Vector3 p2Flyover;   // 正上方低空掠顶压迫点
        public Vector3 p3Exit;      // 掠过后向左上方盘旋衔接巡游起点

        [Header("入场时长与顺滑衔接")]
        public float entranceDuration = 11.5f;
        public float blendToPatrolSeconds = 2.5f;
        public Vector3 modelForwardEulerOffset = Vector3.zero;

        [Header("可选深海低频鸣叫（触发时播放）")]
        public AudioSource encounterAudio;

        Transform _player;
        OceanCreaturePatrol _patrol;
        enum State { Waiting, Entrance, BlendingToPatrol, Patrolling }
        State _state = State.Waiting;
        float _elapsed;
        Vector3 _blendStartPos;
        Quaternion _blendStartRot;

        void Awake()
        {
            _patrol = GetComponent<OceanCreaturePatrol>();
            if (_patrol != null) _patrol.enabled = false;
            ResetToWaiting();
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
            if (car != null) _player = car.transform;
        }

        void FindPlayer()
        {
            if (_player != null) return;
            var go = GameObject.Find("Player Car");
            if (go != null) _player = go.transform;
        }

        void ResetToWaiting()
        {
            if (encounterAudio != null) encounterAudio.Stop();
            _state = State.Waiting;
            _elapsed = 0f;
            if (_patrol != null) _patrol.enabled = false;
            transform.position = p0Start;
            Vector3 d = (p1Approach - p0Start);
            if (d.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.LookRotation(d.normalized, Vector3.up) * Quaternion.Euler(modelForwardEulerOffset);
        }

        static Vector3 EvalCubicBezier(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t)
        {
            float u = 1f - t;
            return u * u * u * a + 3f * u * u * t * b + 3f * u * t * t * c + t * t * t * d;
        }

        void Update()
        {
            FindPlayer();
            if (_player == null) return;

            float distToTrigger = Vector3.Distance(_player.position, triggerCenter);

            // 玩家传回桥面/起点后自动重置触发器
            if (_state != State.Waiting && distToTrigger > resetDistance)
            {
                ResetToWaiting();
                return;
            }

            if (_state == State.Waiting)
            {
                // 保持在深渊远雾中微微呼吸起伏
                transform.position = p0Start + Vector3.up * Mathf.Sin(Time.time * 0.8f) * 2.0f;
                if (distToTrigger <= triggerRadius)
                {
                    _state = State.Entrance;
                    _elapsed = 0f;
                    if (encounterAudio != null && !encounterAudio.isPlaying)
                        encounterAudio.Play();
                }
                return;
            }

            if (_state == State.Entrance)
            {
                _elapsed += Time.deltaTime;
                float u = Mathf.Clamp01(_elapsed / Mathf.Max(entranceDuration, 1f));
                // 略带加速压迫感的缓动
                float t = Mathf.SmoothStep(0f, 1f, u);
                float tNext = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u + 0.02f));

                Vector3 pos = EvalCubicBezier(p0Start, p1Approach, p2Flyover, p3Exit, t);
                Vector3 next = EvalCubicBezier(p0Start, p1Approach, p2Flyover, p3Exit, tNext);
                Vector3 fwd = next - pos;
                transform.position = pos;
                if (fwd.sqrMagnitude > 1e-4f)
                {
                    Quaternion targetRot = Quaternion.LookRotation(fwd.normalized, Vector3.up) * Quaternion.Euler(modelForwardEulerOffset);
                    // 掠顶时给一点优雅的侧倾压迫感
                    float roll = Mathf.Sin(t * Mathf.PI) * -5f;
                    transform.rotation = Quaternion.Slerp(transform.rotation, targetRot * Quaternion.Euler(0f, 0f, roll), Time.deltaTime * 3.5f);
                }

                if (u >= 1f)
                {
                    _blendStartPos = transform.position;
                    _blendStartRot = transform.rotation;
                    _elapsed = 0f;
                    _state = State.BlendingToPatrol;
                    if (_patrol != null) { _patrol.BeginAtEntry(); _patrol.enabled = true; }
                }
                return;
            }

            if (_state == State.BlendingToPatrol)
            {
                _elapsed += Time.deltaTime;
                float w = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_elapsed / Mathf.Max(blendToPatrolSeconds, 0.5f)));
                // _patrol.Update() 已计算巡游目标位姿，此处做平滑混合
                transform.position = Vector3.Lerp(_blendStartPos, transform.position, w);
                transform.rotation = Quaternion.Slerp(_blendStartRot, transform.rotation, w);
                if (w >= 1f) _state = State.Patrolling;
            }
        }
    }
}
