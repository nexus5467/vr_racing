using System;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.XR;

namespace VRRacing
{
    public class VrCockpitRig : MonoBehaviour
    {
        [SerializeField] Transform rigRoot;
        [Tooltip("Scene-authored mount inside the car that the headset eye tracks every frame. The rig itself stays unparented so switching cars only rebinds this target.")]
        [SerializeField] Transform playerTarget;
        [SerializeField] Camera viewCamera;
        [SerializeField] RacingSettings settings;
        [SerializeField] float calibrationTimeout = 3f;

        [Header("Recenter")]
        [Tooltip("Wheel button that re-pins the headset eye onto the player target. G923 R3 is button11.")]
        [SerializeField] string recenterButtonName = "button11";
        [Tooltip("Keyboard fallback with the same effect.")]
        [SerializeField] Key recenterKey = Key.H;

        [Tooltip("0 = camera only follows position, 0.5 = half body tilt, 1 = full body follow.")]
        [SerializeField, Range(0f, 1f)] float tiltWeight = 1f;

        PG.CarController car;
        ButtonControl recenterButton;
        Vector3 headLocalOffset;
        bool hasHeadOffset;
        bool wasRigActive;
        float rigActiveTime;

        public Transform RigRoot
        {
            get => rigRoot;
            set => rigRoot = value;
        }

        public Transform PlayerTarget
        {
            get => playerTarget;
            set => playerTarget = value;
        }

        public RacingSettings Settings
        {
            get => settings;
            set => settings = value;
        }

        public Camera ViewCamera
        {
            get => viewCamera;
            set => viewCamera = value;
        }

        void Awake()
        {
            car = GetComponent<PG.CarController>();

            if (settings != null)
            {
                tiltWeight = settings.TiltTransfer switch
                {
                    TiltTransferLevel.Soft => 0f,
                    TiltTransferLevel.Standard => 0.5f,
                    _ => 1f
                };
            }

            if (rigRoot != null)
            {
                if (viewCamera == null)
                    viewCamera = rigRoot.GetComponentInChildren<Camera>(true);

                // The template rig carries a CharacterController; a seated rig must not push the car.
                foreach (var controller in rigRoot.GetComponentsInChildren<CharacterController>(true))
                    controller.enabled = false;
            }
        }

        void OnEnable()
        {
            InputSystem.onDeviceChange += OnDeviceChange;
        }

        void OnDisable()
        {
            InputSystem.onDeviceChange -= OnDeviceChange;
        }

        void OnDeviceChange(UnityEngine.InputSystem.InputDevice device, InputDeviceChange change)
        {
            recenterButton = null;
        }

        void Start()
        {
            if (car != null && car.RB != null)
                car.RB.interpolation = RigidbodyInterpolation.Interpolate;
        }

        void LateUpdate()
        {
            if (rigRoot == null || playerTarget == null)
                return;

            bool rigActive = rigRoot.gameObject.activeInHierarchy;
            if (rigActive && !wasRigActive)
            {
                hasHeadOffset = false;
                rigActiveTime = Time.unscaledTime;
            }
            wasRigActive = rigActive;

            if (!rigActive)
                return;

            ButtonControl button = FindRecenterButton();
            bool recenterPressed = (Keyboard.current != null &&
                                    Keyboard.current[recenterKey].wasPressedThisFrame) ||
                                   (button != null && button.wasPressedThisFrame);
            if (recenterPressed)
            {
                hasHeadOffset = false;
                rigActiveTime = Time.unscaledTime;
                TryCalibrateHeadOffset();
            }

            if (!hasHeadOffset)
                TryCalibrateHeadOffset();

            Vector3 seatPosition = playerTarget.position;
            Quaternion seatRotation = playerTarget.rotation;

            if (!Mathf.Approximately(tiltWeight, 1f))
            {
                Quaternion heading = Quaternion.Euler(0f, seatRotation.eulerAngles.y, 0f);
                Quaternion tilt = Quaternion.Inverse(heading) * seatRotation;
                seatRotation = heading * Quaternion.Slerp(Quaternion.identity, tilt, tiltWeight);
            }

            // The headset eye sits well above the rig root (the Camera Offset is ~1.36 m), so the
            // rig is pushed down until the eye lands on the target instead of the rig origin.
            Vector3 headOffset = hasHeadOffset
                ? headLocalOffset
                : (viewCamera != null ? rigRoot.InverseTransformPoint(viewCamera.transform.position) : Vector3.zero);

            rigRoot.SetPositionAndRotation(seatPosition - seatRotation * headOffset, seatRotation);
        }

        ButtonControl FindRecenterButton()
        {
            if (recenterButton != null && recenterButton.device != null && recenterButton.device.added)
                return recenterButton;

            if (string.IsNullOrEmpty(recenterButtonName))
                return null;

            string ending = "/" + recenterButtonName;
            foreach (Joystick joystick in InputSystem.devices.OfType<Joystick>())
            {
                recenterButton = joystick.allControls
                    .OfType<ButtonControl>()
                    .FirstOrDefault(control => control.path.EndsWith(ending, StringComparison.Ordinal));
                if (recenterButton != null)
                    return recenterButton;
            }

            return null;
        }

        void TryCalibrateHeadOffset()
        {
            if (viewCamera == null)
                return;

            bool tracked = false;
            UnityEngine.XR.InputDevice head = InputDevices.GetDeviceAtXRNode(XRNode.Head);
            if (head.isValid)
                head.TryGetFeatureValue(UnityEngine.XR.CommonUsages.isTracked, out tracked);

            // Right after the rig turns on the tracked pose is not valid yet; retry for a moment.
            if (!tracked && Time.unscaledTime - rigActiveTime < calibrationTimeout)
                return;

            headLocalOffset = rigRoot.InverseTransformPoint(viewCamera.transform.position);
            hasHeadOffset = true;
            Debug.Log($"[VrCockpitRig] eye offset calibrated: {headLocalOffset}");
        }
    }
}
