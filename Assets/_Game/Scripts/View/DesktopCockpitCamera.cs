using UnityEngine;
using UnityEngine.InputSystem;

namespace VRRacing
{
    public class DesktopCockpitCamera : MonoBehaviour
    {
        [SerializeField] Transform target;
        [SerializeField] float followSharpness = 25f;
        Vector2 look;
        bool focused = true;
        float lean;
        PlayerVehicleSwitcher switcher;
        XrViewDirector director;

        // NEW R14.45. Small displacement in the driver's local seat frame.
        // No rotation, head bob, FOV change or modification of tracked mounts.
        public Vector3 InertiaOffset { get; private set; }
        PG.CarController sampledCar;
        Rigidbody chassis;
        Vector3 lastVelocity, lastPosition, seatGoal;
        float sampledAt;
        bool primed;

        void ClearInertia()
        {
            primed = false;
            seatGoal = InertiaOffset = Vector3.zero;
        }

        void SampleInertia(PG.CarController car)
        {
            if (sampledCar != car)
            {
                sampledCar = car;
                chassis = car.GetComponent<Rigidbody>();
                ClearInertia();
            }
            var race = Desktop.R164Race.Current;
            var flight = Desktop.R161Flight.Current;
            if (!chassis || chassis.isKinematic || Desktop.R164Course.Relocated ||
                (race && (race.ContactProtected || race.Finished)) ||
                UnityEngine.XR.XRSettings.isDeviceActive || Desktop.R148Drive.Starting ||
                (flight && (flight.LockVehicle || flight.InAir || flight.LandingValve > .01f)))
            {
                ClearInertia();
                return;
            }
            // At high refresh rates multiple renders can share one physics step.
            // Differentiate world velocities only when another step is available.
            float now = Time.fixedTime;
            float step = now - sampledAt;
            if (!primed || step > 0f)
            {
                Vector3 velocity = chassis.velocity;
                Vector3 centre = chassis.position;
                Vector3 change = velocity - lastVelocity;
                if (!primed || step > .085f || (centre - lastPosition).sqrMagnitude > 64f ||
                    change.sqrMagnitude > 16f)
                    ClearInertia();
                else
                {
                    var accel = car.transform.InverseTransformDirection(change / step);
                    float moving = Mathf.InverseLerp(1f, 5f, velocity.magnitude);
                    seatGoal = moving * new Vector3(
                        -.013f * Mathf.Clamp(accel.x / 14f, -1, 1), 0f,
                        -.010f * Mathf.Clamp(accel.z / 10f, -1, 1));
                }
                lastVelocity = velocity;
                lastPosition = centre;
                sampledAt = now;
                primed = true;
            }
            float follow = 1 - Mathf.Exp(-Mathf.Min(.05f, Time.deltaTime) * 12f);
            InertiaOffset = Vector3.Lerp(InertiaOffset, seatGoal, follow);
        }

        public Transform Target
        {
            get => target;
            set { target = value; look = Vector2.zero; lean = 0; ClearInertia(); }
        }

        void Start()
        {
            director = FindObjectOfType<XrViewDirector>();
            switcher = FindObjectOfType<PlayerVehicleSwitcher>();
        }
        void OnDisable() { look = Vector2.zero; lean = 0; ClearInertia(); }
        void OnApplicationFocus(bool value) => focused = value;

        void LateUpdate()
        {
            if (target == null)
            {
                ClearInertia();
                return;
            }

            // Do not take mouse ownership or change the tracked seat or HUD transforms.
            var mouse = Mouse.current;
            bool desktop = director && !director.XrActive && director.DesktopCockpit;
            if (desktop && (focused || Application.isBatchMode) && mouse != null && mouse.rightButton.isPressed)
            {
                var delta = mouse.delta.ReadValue();
                look.x = Mathf.Clamp(look.x + delta.x * .16f, -155f, 155f);
                look.y = Mathf.Clamp(look.y - delta.y * .16f, -25f, 61f);
            }
            else look = Vector2.zero;
            float blend = 1f - Mathf.Exp(-followSharpness * Time.deltaTime);
            var facing = target.rotation * Quaternion.Euler(look.y, look.x, 0);
            // Only lean towards the centre when deliberately looking over the
            // inboard shoulder. The default eye point and tracked VR rig stay fixed.
            var position = target.position;
            var car = switcher ? switcher.CurrentCar : null;
            if (desktop && car)
            {
                float x = car.transform.InverseTransformPoint(position).x;
                float amount = Mathf.InverseLerp(90f, 147f, -Mathf.Sign(x) * look.x);
                float desired = -Mathf.Clamp(x, -.32f, .32f) * Mathf.SmoothStep(0, 1, amount);
                lean = Mathf.Lerp(lean, desired, blend);
                SampleInertia(car);
                float eyeFreedom = 1 - Mathf.InverseLerp(28, 80, Mathf.Abs(look.x));
                position += car.transform.right * lean +
                    car.transform.TransformDirection(InertiaOffset) * eyeFreedom;
            }
            else { lean = 0; ClearInertia(); }
            transform.SetPositionAndRotation(position, Quaternion.Slerp(transform.rotation, facing, blend));
        }
    }
}
