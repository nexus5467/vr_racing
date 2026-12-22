using UnityEngine;

namespace VRRacing
{
    public class DesktopChaseCamera : MonoBehaviour
    {
        [SerializeField] Transform target;
        [SerializeField] Vector3 localOffset = new Vector3(0f, 3.2f, -8f);
        [SerializeField] float lookHeight = 1.1f;
        [SerializeField] float followSharpness = 8f;
        [SerializeField, Range(0f, 0.85f)] float driftVelocityFollow = 0.58f;

        Rigidbody cachedRb;
        Transform cachedTarget;
        Vector3 smoothedBackDir = Vector3.back;

        Vector3 lastBase;
        float extraSize, heightBuffer, speedBlend;
        readonly RaycastHit[] hits = new RaycastHit[12];

        public Transform Target
        {
            get => target;
            set
            {
                target = value;
                cachedTarget = null;
                cachedRb = null;
            }
        }

        void LateUpdate()
        {
            if (target == null)
                return;

            bool reset = cachedTarget != target || (target.position - lastBase).sqrMagnitude > 1600f;
            lastBase = target.position;
            if (reset)
            {
                cachedTarget = target;
                cachedRb = target.GetComponent<Rigidbody>();
                float z0 = 0, z1 = 0;
                foreach (var wheel in target.GetComponentsInChildren<WheelCollider>())
                {
                    float z = target.InverseTransformPoint(wheel.transform.position).z;
                    z0 = Mathf.Min(z0, z);
                    z1 = Mathf.Max(z1, z);
                }
                extraSize = Mathf.Clamp(z1 - 2.8f - z0, 0, 4f);
                heightBuffer = 0;
                smoothedBackDir = -target.forward;
                smoothedBackDir.y = 0f;
                if (smoothedBackDir.sqrMagnitude < 1e-4f) smoothedBackDir = Vector3.back;
                else smoothedBackDir.Normalize();
            }

            // 追尾视角融合速度方向（地平线/极品飞车/QQ飞车做法）：
            // 正常抓地时车头≈速度方向，相机与原版一致；漂移时相机沿弯道轨迹跟随，
            // 让玩家直观看到整台法拉利 45°~55° 大角度横甩的漂移姿态！
            Vector3 carFwd = target.forward;
            carFwd.y = 0f;
            if (carFwd.sqrMagnitude > 1e-4f) carFwd.Normalize();
            else carFwd = Vector3.forward;

            Vector3 followFwd = carFwd;
            if (cachedRb != null)
            {
                Vector3 hVel = cachedRb.velocity;
                hVel.y = 0f;
                float speedMs = hVel.magnitude;
                if (speedMs > 7f && Vector3.Dot(carFwd, hVel / speedMs) > 0.1f)
                {
                    float speedWeight = Mathf.InverseLerp(7f, 16f, speedMs);
                    followFwd = Vector3.Slerp(carFwd, hVel / speedMs, driftVelocityFollow * speedWeight).normalized;
                }
            }

            float rotBlend = 1f - Mathf.Exp(-7.0f * Time.deltaTime);
            smoothedBackDir = Vector3.Slerp(smoothedBackDir, -followFwd, rotBlend).normalized;

            // Smooth the arm heading and extension independently of translation.
            // A spring on the world position also adds v / sharpness metres of drift.
            float speed = cachedRb ? cachedRb.velocity.magnitude : 0f;
            float desiredBlend = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(4, 55, speed));
            speedBlend = reset ? desiredBlend : Mathf.Lerp(speedBlend, desiredBlend, 1f - Mathf.Exp(-3f * Time.deltaTime));
            float arm = Mathf.Abs(localOffset.z) * (.71f + speedBlend * .14f) + extraSize * 1.11f;
            float height = localOffset.y * (.76f + .12f * speedBlend) + extraSize * .42f;
            Vector3 anchor = target.position + Vector3.up * (1.2f + extraSize * .33f);
            Vector3 cameraArm = smoothedBackDir * arm + Vector3.up * (height - 1.2f - extraSize * .33f);
            // Keep the roof of a close pursuer from filling the bottom edge at the grid.
            int count = Physics.SphereCastNonAlloc(anchor, .71f, cameraArm.normalized, hits,
                cameraArm.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float nearest = cameraArm.magnitude;
            float lift = 0;
            for (int i = 0; i < count; i++)
            {
                var hit = hits[i];
                if (hit.transform.IsChildOf(target) || (cachedRb && hit.rigidbody == cachedRb)) continue;
                if (hit.rigidbody) lift = .68f;
                else nearest = Mathf.Min(nearest, Mathf.Max(2.6f, hit.distance - .12f));
            }
            heightBuffer = Mathf.Max(lift, heightBuffer * Mathf.Exp(-followSharpness * .5f * Time.deltaTime));
            Vector3 position = anchor + cameraArm.normalized * nearest + Vector3.up * heightBuffer;
            Vector3 aim = target.position + Vector3.up * (lookHeight + .29f * extraSize)
                - smoothedBackDir * (1.52f + .79f * speedBlend);
            transform.SetPositionAndRotation(position, Quaternion.LookRotation(aim - position, Vector3.up));
        }
    }
}
