using UnityEngine;
using UnityEngine.XR;
using UnityEngine.InputSystem;

namespace VRRacing
{
    public class XrViewDirector : MonoBehaviour
    {
        [SerializeField] RacingSettings settings;
        [SerializeField] GameObject vrRigRoot;
        [SerializeField] Camera xrCamera;
        [SerializeField] Camera desktopCamera;
        [SerializeField] Camera desktopCockpitCamera;
        [SerializeField] bool allowDesktopToggle = true;

        [Header("Desktop view")]
        [Tooltip("Keyboard key that switches the desktop camera between chase and cockpit.")]
        [SerializeField] Key desktopViewKey = Key.V;
        [Tooltip("Keyboard key that forces desktop rendering while a headset is connected.")]
        [SerializeField] Key desktopToggleKey = Key.O;
        [SerializeField] bool desktopCockpit;

        bool desktopOverride;
        bool lastDeviceActive;

        public bool XrActive => XRSettings.isDeviceActive && !desktopOverride && (settings == null || settings.VrEnabled);
        public bool DesktopCockpit => desktopCockpit;

        public Camera ActiveCamera
        {
            get
            {
                if (XrActive && xrCamera != null)
                    return xrCamera;
                if (desktopCockpit && desktopCockpitCamera != null)
                    return desktopCockpitCamera;
                if (desktopCamera != null)
                    return desktopCamera;
                return xrCamera;
            }
        }

        public Camera XrCamera
        {
            get => xrCamera;
            set => xrCamera = value;
        }

        public Camera DesktopCockpitCamera
        {
            get => desktopCockpitCamera;
            set => desktopCockpitCamera = value;
        }

        void Start()
        {
            lastDeviceActive = XRSettings.isDeviceActive;
            Apply();
        }

        void Update()
        {
            // OpenXR can finish initializing after Start in the editor, so the device state is
            // re-checked every frame instead of trusting the first read.
            bool deviceActive = XRSettings.isDeviceActive;
            if (deviceActive != lastDeviceActive)
            {
                lastDeviceActive = deviceActive;
                Apply();
            }

            if (allowDesktopToggle && Keyboard.current != null && Keyboard.current[desktopToggleKey].wasPressedThisFrame)
            {
                desktopOverride = !desktopOverride;
                Apply();
            }

            if (!Desktop.R195Session.Consumes &&
                ((Keyboard.current != null && Keyboard.current[desktopViewKey].wasPressedThisFrame) ||
                 (!XrActive && Desktop.R197Wheel.Workshop)))
            {
                desktopCockpit = !desktopCockpit;
                Apply();
            }
        }

        void Apply()
        {
            bool xr = XrActive;

            if (vrRigRoot != null)
                vrRigRoot.SetActive(xr);

            bool chase = !xr && !desktopCockpit;
            bool cockpit = !xr && desktopCockpit;
            SetDesktopCamera(desktopCamera, chase);
            SetDesktopCamera(desktopCockpitCamera, cockpit);

            Debug.Log($"[XrViewDirector] XR device active={XRSettings.isDeviceActive}, " +
                      $"using={(xr ? "VR cockpit" : (cockpit ? "desktop cockpit" : "desktop chase"))}");
        }

        static void SetDesktopCamera(Camera cameraComponent, bool active)
        {
            if (cameraComponent == null)
                return;

            cameraComponent.enabled = active;

            var listener = cameraComponent.GetComponent<AudioListener>();
            if (listener != null)
                listener.enabled = active;
        }
    }
}
