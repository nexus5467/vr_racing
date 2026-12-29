using UnityEngine;
using UnityEngine.InputSystem;

namespace VRRacing
{
    [RequireComponent(typeof(PG.CarController))]
    public class UvcpDriverAdapter : MonoBehaviour, PG.ICarControl
    {
        [SerializeField] DriverInputRouter router;
        [SerializeField] RacingSettings settings;

        PG.CarController car;
        DriverInput input;
        Transform visualSteerWheel;
        float visualSteerWheelStartX;
        // Headset comfort: keyboard steering is digital full-lock, which snaps the
        // cockpit yaw. In VR slew-limit the steering and shrink lock at speed.
        float vrSteer;
        [SerializeField] float vrSteerInRate = 2.4f;
        [SerializeField] float vrSteerReturnRate = 4.2f;
        [SerializeField] float vrLockAtSpeed = .45f;

        public DriverInput LastInput => input;
        public RacingSettings Settings
        {
            get => settings;
            set => settings = value;
        }

        public bool SuppressUvcpHandbrake { get; set; }

        public float Acceleration => input.Throttle;
        public float BrakeReverse => input.Brake;
        public float Horizontal => input.Steer;
        public float Pitch => 0f;
        public bool HandBrake => !SuppressUvcpHandbrake && input.Handbrake;
        public bool Boost => input.Boost;

        void Awake()
        {
            car = GetComponent<PG.CarController>();
            car.IsPlayerVehicle = true;

            // UVCP rotates the visual wheel by (steerAngle / MaxSteerAngle) * SteerWheelMaxAngle.
            // The prefabs ship with 120, which visually saturates before the 180-degree input lock.
            if (settings != null && car.SteerWheelMaxAngle > 0f)
                car.SteerWheelMaxAngle = settings.VisualSteerWheelAngle;

            if (router == null)
                router = GetComponent<DriverInputRouter>();

            visualSteerWheel = car.SteerWheel;
            if (visualSteerWheel != null)
                visualSteerWheelStartX = visualSteerWheel.localRotation.eulerAngles.x;
        }

        void OnEnable()
        {
            car.CarControl = this;
        }

        void OnDisable()
        {
            if (car != null && ReferenceEquals(car.CarControl, this))
                car.CarControl = null;
        }

        void Update()
        {
            if (Desktop.R148Drive.Starting)
            {
                input = default;
                return;
            }
            if (router != null)
                input = router.Read();

            bool headset = UnityEngine.XR.XRSettings.isDeviceActive;
            bool keyboardSteering = router == null || string.IsNullOrEmpty(router.ActiveSourceName) ||
                                    router.ActiveSourceName.Contains("Keyboard");
            if (headset && keyboardSteering)
            {
                float speed = car != null && car.RB != null ? car.RB.velocity.magnitude * 3.6f : 0f;
                float limit = Mathf.Lerp(1f, vrLockAtSpeed, Mathf.InverseLerp(40f, 160f, speed));
                float target = Mathf.Clamp(input.Steer * limit, -1f, 1f);
                float rate = Mathf.Abs(target) > Mathf.Abs(vrSteer) ? vrSteerInRate : vrSteerReturnRate;
                vrSteer = Mathf.MoveTowards(vrSteer, target, rate * Time.deltaTime);
                input.Steer = vrSteer;
            }
            else
            {
                vrSteer = input.Steer;
            }

            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.rKey.wasPressedThisFrame)
            {
                var flight = Desktop.R161Flight.Current;
                if (flight && flight.LockVehicle) return;
                car.ResetVehicle();
                Debug.Log("[UvcpDriverAdapter] vehicle reset");
            }
        }

        // UVCP drives the visual wheel from CurrentSteerAngle, which is reduced by its
        // speed-based steer limit, so full lock rarely reaches the wheel's max angle. The
        // in-car wheel follows the driver input instead: the game's steering range maps
        // full lock to half the range (360 degrees -> 180 at full lock).
        void LateUpdate()
        {
            if (visualSteerWheel == null)
                return;

            float maxAngle = settings != null ? settings.VisualSteerWheelAngle : 180f;
            // Replays and scripted drives can supply a different ICarControl.
            // Do not overwrite their visual steering with an idle keyboard value.
            var active = car.CarControl;
            float steer = active != null && !ReferenceEquals(active, this) ? active.Horizontal : input.Steer;
            float angle = Mathf.Clamp(steer * maxAngle, -maxAngle, maxAngle);
            visualSteerWheel.localRotation =
                Quaternion.AngleAxis(visualSteerWheelStartX, Vector3.right) *
                Quaternion.AngleAxis(angle, Vector3.back);
        }
    }
}
