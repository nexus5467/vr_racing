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

        public Transform Target
        {
            get => target;
            set { target = value; look = Vector2.zero; lean = 0; }
        }

        void Start()
        {
            director = FindObjectOfType<XrViewDirector>();
            switcher = FindObjectOfType<PlayerVehicleSwitcher>();
        }
        void OnDisable() { look = Vector2.zero; lean = 0; }
        void OnApplicationFocus(bool value) => focused = value;

        void LateUpdate()
        {
            if (target == null)
                return;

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
                position += car.transform.right * lean;
            }
            else lean = 0;
            transform.SetPositionAndRotation(position, Quaternion.Slerp(transform.rotation, facing, blend));
        }
    }
}
