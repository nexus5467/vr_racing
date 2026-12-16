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

            if (cachedTarget != target)
            {
                cachedTarget = target;
                cachedRb = target.GetComponent<Rigidbody>();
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

            Vector3 desired = target.position + smoothedBackDir * Mathf.Abs(localOffset.z) + Vector3.up * localOffset.y;
            float posBlend = 1f - Mathf.Exp(-followSharpness * Time.deltaTime);
            Vector3 position = Vector3.Lerp(transform.position, desired, posBlend);
            Quaternion rotation = Quaternion.LookRotation(
                target.position + Vector3.up * lookHeight - position,
                Vector3.up);

            transform.SetPositionAndRotation(position, rotation);
        }
    }
}
