using UnityEngine;

namespace VRRacing.Whitebox
{
    // The model's bow points along local +X. Poses are relative to the finale root.
    // Uniform circular motion with a small coordinated bank. No camera or rigidbody writes.
    [DisallowMultipleComponent]
    public sealed class R04CloudRoute : MonoBehaviour
    {
        [Min(5)] public float radiusMetres = 82;
        [Min(20)] public float periodSeconds = 64;
        [Range(0f, 3f)] public float heaveMetres = 1.4f;
        private Vector3 startPoint;
        private Quaternion startHeading;
        private bool initialized;
        private float elapsed;

        private void Awake() => Capture();
        private void Capture()
        {
            if (initialized) return;
            startPoint = transform.localPosition;
            startHeading = transform.localRotation;
            initialized = true;
        }

        private void LateUpdate()
        {
            elapsed = Mathf.Repeat(elapsed + Time.deltaTime, Mathf.Max(periodSeconds,20f));
            PoseAt(elapsed);
        }

        public void PoseAt(float seconds)
        {
            Capture();
            float w = 2f * Mathf.PI / Mathf.Max(20f, periodSeconds);
            float t = seconds * w;
            float r = Mathf.Max(radiusMetres, 5f);
            var offset = new Vector3(r * Mathf.Sin(t), heaveMetres * Mathf.Sin(2f*t), r * (1f - Mathf.Cos(t)));
            float bank = Mathf.Atan2(r*w*w,9.81f) * Mathf.Rad2Deg;
            float pitch = Mathf.Atan2(2f*heaveMetres*Mathf.Cos(2f*t),r) * Mathf.Rad2Deg;
            transform.localPosition = startPoint + startHeading * offset;
            transform.localRotation = startHeading * Quaternion.AngleAxis(-t*Mathf.Rad2Deg,Vector3.up)
                * Quaternion.AngleAxis(pitch,Vector3.forward) * Quaternion.AngleAxis(bank,Vector3.right);
        }
    }
}
