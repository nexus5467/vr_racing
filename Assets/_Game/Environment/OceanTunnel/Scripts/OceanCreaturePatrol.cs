using UnityEngine;

namespace VRRacing.OceanTunnel
{
    public enum OceanPatrolMode
    {
        Ellipse = 0,
        FigureEight = 1,
        BackAndForthCorridor = 2
    }

    /// <summary>
    /// 驱动海底生物（月蚀利维坦、锤头鲨、豹纹鲨、大海龟）沿自然 3D 路径优雅游动。
    /// 支持椭圆、8字、以及专为巨型利维坦设计的「大跨度自然来回折返游动（BackAndForthCorridor）」：
    /// 带方向角旋转、呼吸感变速、多频自然起伏与柔和转弯压弯，彻底消除机械绕圈/播片感，且绝不倒游。
    /// </summary>
    public class OceanCreaturePatrol : MonoBehaviour
    {
        public OceanPatrolMode patrolMode = OceanPatrolMode.Ellipse;
        public Vector3 centerPos;
        [Tooltip("主轴半长（来回游动模式下为单侧游程半长，可设 120~180m）")]
        public float radiusX = 65f;
        [Tooltip("副轴半宽（来回游动模式下为折返弧弯宽度，自然柔和不急转）")]
        public float radiusZ = 45f;
        [Tooltip("路径水平旋转角（度），让多只生物沿不同方向交错游弋")]
        public float pathYawDeg = 0f;
        public float verticalBob = 4f;
        public float speedRadPerSec = 0.14f;
        public float phaseOffset = 0f;
        public bool figureEight = false;
        public float bankAmount = 14f;
        [Tooltip("有机游速波动幅度（0~0.25），模拟尾鳍推进滑行的自然节奏")]
        public float speedBreathAmp = 0.14f;
        [Tooltip("模型本地朝向修正欧拉角，使模型头部严格对齐 +Z 前进方向")]
        public Vector3 modelForwardEulerOffset = Vector3.zero;

        bool _hasRotInit;
        float _startTime;

        public void BeginAtEntry()
        {
            _startTime = Time.time;
            _hasRotInit = false;
        }

        /// <summary>
        /// 按角度参数 t（弧度）精确采样路径点（供运行时与编辑器净空校验共用）
        /// </summary>
        public Vector3 SampleAtAngle(float t)
        {
            OceanPatrolMode mode = patrolMode;
            if (mode == OceanPatrolMode.Ellipse && figureEight)
                mode = OceanPatrolMode.FigureEight;

            float lx, lz, ly;
            if (mode == OceanPatrolMode.BackAndForthCorridor)
            {
                // 大跨度来回折返 S-弧线：长直滑行 + 两端宽裕柔和调头，配合微小横向蛇行摆动
                lx = Mathf.Sin(t) * radiusX;
                lz = Mathf.Cos(t) * radiusZ + Mathf.Sin(t * 2f + 0.6f) * (radiusZ * 0.28f);
                ly = Mathf.Sin(t * 1.0f + 0.4f) * verticalBob + Mathf.Cos(t * 2.0f - 0.5f) * (verticalBob * 0.35f);
            }
            else if (mode == OceanPatrolMode.FigureEight)
            {
                lx = Mathf.Sin(t) * radiusX;
                lz = Mathf.Sin(t * 2f) * 0.5f * radiusZ;
                ly = Mathf.Sin(t * 1.5f + 0.7f) * verticalBob;
            }
            else
            {
                lx = Mathf.Cos(t) * radiusX;
                lz = Mathf.Sin(t) * radiusZ;
                ly = Mathf.Sin(t * 1.5f + 0.7f) * verticalBob;
            }

            float rad = pathYawDeg * Mathf.Deg2Rad;
            float c = Mathf.Cos(rad);
            float s = Mathf.Sin(rad);
            float wx = lx * c - lz * s;
            float wz = lx * s + lz * c;
            return centerPos + new Vector3(wx, ly, wz);
        }

        Vector3 SampleAtTime(float sec)
        {
            float baseT = sec * speedRadPerSec + phaseOffset;
            // 有机推进呼吸感：速度随相位轻微起伏（绝不反向，因 speedBreathAmp <= 0.25）
            float t = baseT + Mathf.Sin(baseT * 1.7f + 0.3f) * Mathf.Clamp(speedBreathAmp, 0f, 0.25f);
            return SampleAtAngle(t);
        }

        void Update()
        {
            float now = Time.time - _startTime;
            float dt = 0.12f;
            Vector3 p0 = SampleAtTime(now);
            Vector3 p1 = SampleAtTime(now + dt);
            Vector3 p2 = SampleAtTime(now + dt * 2f);

            Vector3 fwd = p1 - p0;
            if (fwd.sqrMagnitude < 1e-8f) return;
            fwd.Normalize();

            Vector3 nextFwd = (p2 - p1).normalized;
            float turnSign = Vector3.Dot(Vector3.Cross(fwd, nextFwd), Vector3.up);
            float roll = Mathf.Clamp(-turnSign * 520f, -bankAmount, bankAmount);

            transform.position = p0;
            Quaternion look = Quaternion.LookRotation(fwd, Vector3.up);
            Quaternion bank = Quaternion.AngleAxis(roll, Vector3.forward);
            Quaternion targetRot = look * bank * Quaternion.Euler(modelForwardEulerOffset);

            if (!_hasRotInit)
            {
                transform.rotation = targetRot;
                _hasRotInit = true;
            }
            else
            {
                // 柔和阻尼转向，彻底消除僵硬机械感
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Mathf.Clamp01(Time.deltaTime * 3.8f));
            }
        }
    }
}
