using UnityEngine;
using UnityEngine.XR;
using XRKeys = UnityEngine.XR.CommonUsages;

namespace VRRacing
{
    // Touch controllers as an analog driver source for the headset cockpit.
    // Left stick steers when the left controller is tracked; otherwise the right
    // stick steers. Right trigger is throttle, left trigger (or right grip) is brake.
    [DisallowMultipleComponent]
    public class XrDriverInput : MonoBehaviour, IDriverInputSource
    {
        [SerializeField] float deadZone = .16f;
        [SerializeField] float steerCurve = 1.35f;
        [SerializeField] float triggerDeadZone = .06f;

        public string DisplayName => "VR controller";
        public bool IsAvailable => XRSettings.isDeviceActive;
        public bool Active { get; private set; }
        public float Steer { get; private set; }
        public float Throttle { get; private set; }
        public float Brake { get; private set; }

        void OnDisable()
        {
            Active = false;
            Steer = Throttle = Brake = 0f;
        }

        public DriverInput Read()
        {
            DriverInput result = default;
            if (!XRSettings.isDeviceActive)
            {
                Active = false;
                Steer = Throttle = Brake = 0f;
                return result;
            }

            var left = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
            var right = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
            bool hasLeft = left.isValid;
            bool hasRight = right.isValid;

            float steer = 0f, gas = 0f, brake = 0f;
            if (hasLeft)
            {
                if (left.TryGetFeatureValue(XRKeys.primary2DAxis, out var ls)) steer = ls.x;
                if (left.TryGetFeatureValue(XRKeys.trigger, out var lt)) brake = lt;
            }
            if (hasRight)
            {
                if (hasLeft == false && right.TryGetFeatureValue(XRKeys.primary2DAxis, out var rs))
                    steer = rs.x;
                if (right.TryGetFeatureValue(XRKeys.trigger, out var rt)) gas = rt;
                // Right grip doubles as brake, so a single right controller can drive.
                if (right.TryGetFeatureValue(XRKeys.grip, out var rg)) brake = Mathf.Max(brake, rg);
                else if (right.TryGetFeatureValue(XRKeys.gripButton, out var gb) && gb) brake = Mathf.Max(brake, 1f);
            }

            float mag = Mathf.Abs(steer);
            float shaped = mag <= deadZone ? 0f : Mathf.Pow((mag - deadZone) / (1f - deadZone), steerCurve) * Mathf.Sign(steer);
            gas = gas <= triggerDeadZone ? 0f : Mathf.InverseLerp(triggerDeadZone, .95f, gas);
            brake = brake <= triggerDeadZone ? 0f : Mathf.InverseLerp(triggerDeadZone, .95f, brake);

            Steer = shaped;
            Throttle = Mathf.Clamp01(gas);
            Brake = Mathf.Clamp01(brake);
            Active = Mathf.Abs(shaped) > .01f || Throttle > .01f || Brake > .01f;

            result.Steer = Steer;
            result.Throttle = Throttle;
            result.Brake = Brake;
            return result;
        }
    }
}
