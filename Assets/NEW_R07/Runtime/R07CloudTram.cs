using UnityEngine;

namespace VRRacing.Whitebox
{
    [DisallowMultipleComponent]
    public sealed class R07CloudTram : MonoBehaviour
    {
        [Min(16f)] public float period = 30f;
        float elapsed;
        public void PoseAt(float seconds)
        {
            float x = -29f * Mathf.Cos(seconds * 2f * Mathf.PI / Mathf.Max(period,16f));
            float height = 21.4f + 2f * x * x / 841f;
            transform.localPosition = new Vector3(529.53394f + x, 126f + height, 3790.37573f);
        }
        void LateUpdate()
        {
            elapsed = Mathf.Repeat(elapsed + Time.deltaTime, Mathf.Max(period,16f));
            PoseAt(elapsed);
        }
    }
}
