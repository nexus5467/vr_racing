using UnityEngine;

namespace VRRacing
{
    public class DesktopCockpitCamera : MonoBehaviour
    {
        [SerializeField] Transform target;
        [SerializeField] float followSharpness = 25f;

        public Transform Target
        {
            get => target;
            set => target = value;
        }

        void LateUpdate()
        {
            if (target == null)
                return;

            float blend = 1f - Mathf.Exp(-followSharpness * Time.deltaTime);
            transform.SetPositionAndRotation(
                Vector3.Lerp(transform.position, target.position, blend),
                Quaternion.Slerp(transform.rotation, target.rotation, blend));
        }
    }
}
