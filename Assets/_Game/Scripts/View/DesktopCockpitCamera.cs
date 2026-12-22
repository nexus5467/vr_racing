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
        XrViewDirector director;

        public Transform Target
        {
            get => target;
            set { target = value; look = Vector2.zero; }
        }

        void Start() => director = FindObjectOfType<XrViewDirector>();
        void OnDisable() => look = Vector2.zero;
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
                look.x = Mathf.Clamp(look.x + delta.x * .16f, -88f, 88f);
                look.y = Mathf.Clamp(look.y - delta.y * .16f, -25f, 61f);
            }
            else look = Vector2.zero;
            float blend = 1f - Mathf.Exp(-followSharpness * Time.deltaTime);
            var facing = target.rotation * Quaternion.Euler(look.y, look.x, 0);
            transform.SetPositionAndRotation(target.position, Quaternion.Slerp(transform.rotation, facing, blend));
        }
    }
}
