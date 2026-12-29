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
        [Tooltip("Low-pass on the seat offset inside the car. Filters suspension bounce and road vibration that read as head shake in a headset.")]
        [SerializeField] float seatSmoothTime = .075f;
        Rigidbody seatBody;
        Vector3 seatLocal;
        bool hasSeatLocal;

        PG.CarController car;
        ButtonControl recenterButton;
        bool recenterButtonDirty = true;
        Vector3 headLocalOffset;
        float headYawOffsetDeg;
        bool hasHeadOffset;
        bool lastTracked, stickPressed, provisional;
        float trackingGap;
        static bool pendingEntry;
        static Vector3 entryPosition;
        static float entryYaw;
        public bool EyeReady => hasHeadOffset && !provisional;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ClearEntry(){pendingEntry=false;}

        public static void CarrySeatedPose(Vector3 trackedCentre,Quaternion trackingToHall,Vector3 carHeading)
        {
            // Keep physical leaning and head turns across the asynchronous scene load.
            entryPosition=trackedCentre;
            entryYaw=Mathf.DeltaAngle(trackingToHall.eulerAngles.y,Quaternion.LookRotation(carHeading).eulerAngles.y);
            pendingEntry=true;
        }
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
            set
            {
                playerTarget = value;
                seatBody = value != null ? value.GetComponentInParent<Rigidbody>() : null;
                hasSeatLocal = false;
                EnsurePlayerRigidbodyInterpolated();
            }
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
            if (playerTarget != null)
                seatBody = playerTarget.GetComponentInParent<Rigidbody>();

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
            recenterButtonDirty = true;
            InputSystem.onDeviceChange += OnDeviceChange;
            Application.onBeforeRender += OnBeforeRender;
        }

        void OnDisable()
        {
            InputSystem.onDeviceChange -= OnDeviceChange;
            Application.onBeforeRender -= OnBeforeRender;
        }

        void OnDeviceChange(UnityEngine.InputSystem.InputDevice device, InputDeviceChange change)
        {
            recenterButton = null;
            recenterButtonDirty = true;
        }

        void Start()
        {
            EnsurePlayerRigidbodyInterpolated();
        }

        void EnsurePlayerRigidbodyInterpolated()
        {
            Rigidbody targetRb = null;
            if (playerTarget != null)
                targetRb = playerTarget.GetComponentInParent<Rigidbody>();
            if (targetRb == null && car != null)
                targetRb = car.RB;
            if (targetRb != null && targetRb.interpolation != RigidbodyInterpolation.Interpolate)
                targetRb.interpolation = RigidbodyInterpolation.Interpolate;
        }

        void OnBeforeRender()
        {
            if (rigRoot == null || playerTarget == null || !rigRoot.gameObject.activeInHierarchy)
                return;

            ApplyRigTransform();
        }

        void LateUpdate()
        {
            if (rigRoot == null || playerTarget == null)
                return;

            bool rigActive = rigRoot.gameObject.activeInHierarchy;
            if (rigActive && !wasRigActive)
            {
                hasHeadOffset = lastTracked = provisional = false;
                trackingGap=0;
                rigActiveTime = Time.unscaledTime;
                EnsurePlayerRigidbodyInterpolated();
            }
            wasRigActive = rigActive;

            if (!rigActive)
                return;

            ButtonControl button = FindRecenterButton();
            bool recenterPressed = (Keyboard.current != null &&
                                    Keyboard.current[recenterKey].wasPressedThisFrame) ||
                                   (button != null && button.wasPressedThisFrame);
            bool stick=InputDevices.GetDeviceAtXRNode(XRNode.RightHand)
                .TryGetFeatureValue(UnityEngine.XR.CommonUsages.primary2DAxisClick,out bool click)&&click;
            recenterPressed|=stick&&!stickPressed;
            stickPressed=stick;
            bool tracked=Desktop.R149Visitor.ReadHead(out Vector3 raw,out _);
            if(recenterPressed){
                pendingEntry=false;hasHeadOffset=false;rigActiveTime=Time.unscaledTime;
            }
            if(tracked&&!lastTracked&&hasHeadOffset)hasHeadOffset=false;
            if(!hasHeadOffset)TryCalibrateHeadOffset(tracked,raw);
            if(tracked){trackingGap=0;lastTracked=true;}
            else if((trackingGap+=Mathf.Min(Time.unscaledDeltaTime,.07f))>.12f)lastTracked=false;

            ApplyRigTransform();
        }

        void ApplyRigTransform()
        {
            Vector3 seatPosition = playerTarget.position;
            if (seatBody != null && seatSmoothTime > .0001f)
            {
                Vector3 rawLocal = seatBody.transform.InverseTransformPoint(playerTarget.position);
                if (!hasSeatLocal) { seatLocal = rawLocal; hasSeatLocal = true; }
                else
                {
                    float k = 1f - Mathf.Exp(-Mathf.Min(.05f, Time.deltaTime) / seatSmoothTime);
                    seatLocal = Vector3.Lerp(seatLocal, rawLocal, k);
                }
                seatPosition = seatBody.transform.TransformPoint(seatLocal);
            }
            Quaternion seatRotation = playerTarget.rotation;

            // Soften chassis tilt on the floating routes only. The physical
            // eye offset and tracked rotation remain entirely under XR control.
            float transfer = Mathf.Lerp(tiltWeight, Mathf.Min(.14f, tiltWeight), Desktop.R161Flight.Comfort);
            if (!Mathf.Approximately(transfer, 1f))
            {
                Vector3 flatForward = seatRotation * Vector3.forward;
                flatForward.y = 0f;
                Quaternion heading = flatForward.sqrMagnitude > 1e-4f
                    ? Quaternion.LookRotation(flatForward.normalized, Vector3.up)
                    : Quaternion.Euler(0f, seatRotation.eulerAngles.y, 0f);
                Quaternion tilt = Quaternion.Inverse(heading) * seatRotation;
                seatRotation = heading * Quaternion.Slerp(Quaternion.identity, tilt, transfer);
            }

            Quaternion yawCorrection = hasHeadOffset
                ? Quaternion.Euler(0f, -headYawOffsetDeg, 0f)
                : Quaternion.identity;
            Quaternion rigRotation = seatRotation * yawCorrection;

            // The headset eye sits well above the rig root (the Camera Offset is ~1.36 m), so the
            // rig is pushed down until the eye lands on the target instead of the rig origin.
            Vector3 headOffset = hasHeadOffset
                ? headLocalOffset
                : (viewCamera != null ? rigRoot.InverseTransformPoint(viewCamera.transform.position) : Vector3.zero);

            rigRoot.SetPositionAndRotation(seatPosition - rigRotation * headOffset, rigRotation);
        }

        ButtonControl FindRecenterButton()
        {
            if (recenterButton != null && recenterButton.device != null && recenterButton.device.added)
                return recenterButton;

            if (!recenterButtonDirty)
                return null;

            recenterButtonDirty = false;
            recenterButton = null;

            if (string.IsNullOrEmpty(recenterButtonName))
                return null;

            string ending = "/" + recenterButtonName;
            var devices = InputSystem.devices;
            for (int d = 0; d < devices.Count; d++)
            {
                if (!(devices[d] is Joystick joystick))
                    continue;

                var controls = joystick.allControls;
                for (int c = 0; c < controls.Count; c++)
                {
                    if (controls[c] is ButtonControl btn &&
                        btn.path.EndsWith(ending, StringComparison.Ordinal))
                    {
                        recenterButton = btn;
                        return recenterButton;
                    }
                }
            }

            return null;
        }

        void TryCalibrateHeadOffset(bool tracked,Vector3 raw)
        {
            if(viewCamera==null)return;
            if(!tracked && Time.unscaledTime-rigActiveTime<calibrationTimeout)return;
            provisional=!tracked;
            headLocalOffset = rigRoot.InverseTransformPoint(viewCamera.transform.position);
            Vector3 localForward = rigRoot.InverseTransformDirection(viewCamera.transform.forward);
            localForward.y = 0f;
            headYawOffsetDeg = localForward.sqrMagnitude > 1e-4f
                ? Mathf.Atan2(localForward.x, localForward.z) * Mathf.Rad2Deg
                : 0f;
            if(tracked&&pendingEntry){
                var shift=raw-entryPosition;
                if(shift.sqrMagnitude<.36f){
                    headLocalOffset-=shift;
                    headYawOffsetDeg=entryYaw;
                }
                pendingEntry=false;
            }
            hasHeadOffset = true;
            Debug.Log($"[VrCockpitRig] eye offset calibrated: pos={headLocalOffset}, yaw={headYawOffsetDeg:0.0}deg");
        }
    }
}
