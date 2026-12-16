using System;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace VRRacing
{
    /// <summary>
    /// Cycles the drivable UVCP vehicles with the wheel's L3 button (keyboard fallback).
    /// The XR rig stays unparented and tracks a mount inside the car; the HUD and mirror
    /// hang from their own mounts, and all three are rebound to the new car.
    /// </summary>
    public class PlayerVehicleSwitcher : MonoBehaviour
    {
        [SerializeField] RacingSettings settings;
        [SerializeField] GameObject[] carPrefabs;
        [SerializeField] PG.CarController initialCar;
        [SerializeField] int initialIndex;

        [Header("Rebinding")]
        [SerializeField] DesktopChaseCamera chaseCamera;
        [SerializeField] DesktopCockpitCamera cockpitCamera;
        [SerializeField] VrCockpitRig cockpitRig;
        [SerializeField] RacingHud hud;
        [SerializeField] RearViewMirror mirror;

        [Header("Input")]
        [Tooltip("Wheel button that cycles cars. G923 L3 is button12 (PS4/PC layout).")]
        [SerializeField] string switchButtonName = "button12";
        [Tooltip("Keyboard fallback with the same effect.")]
        [SerializeField] Key switchKey = Key.C;

        PG.CarController currentCar;
        ButtonControl switchButton;
        int currentIndex;

        public PG.CarController CurrentCar => currentCar;

        void Start()
        {
            currentCar = initialCar != null ? initialCar : FindPlayerCar();
            currentIndex = Mathf.Clamp(initialIndex, 0, Mathf.Max(0, (carPrefabs != null ? carPrefabs.Length : 1) - 1));

            if (cockpitRig == null)
                cockpitRig = FindObjectOfType<VrCockpitRig>();

            Bind(currentCar);

            if (currentCar != null && currentCar.GetComponent<TrueForceHaptics>() == null)
                currentCar.gameObject.AddComponent<TrueForceHaptics>().Settings = settings;
        }

        void Update()
        {
            ButtonControl button = FindSwitchButton();
            bool pressed = (Keyboard.current != null && Keyboard.current[switchKey].wasPressedThisFrame) ||
                           (button != null && button.wasPressedThisFrame);

            if (pressed)
                SwitchToNext();
        }

        public void SwitchToNext()
        {
            if (carPrefabs == null || carPrefabs.Length == 0)
                return;

            currentIndex = (currentIndex + 1) % carPrefabs.Length;
            GameObject prefab = carPrefabs[currentIndex];
            if (prefab == null)
                return;

            Vector3 position = currentCar != null ? currentCar.transform.position : transform.position;
            Quaternion rotation = currentCar != null ? currentCar.transform.rotation : transform.rotation;

            GameObject carObject = Instantiate(prefab, position + Vector3.up * 0.05f, rotation);
            carObject.name = "Player Car";
            carObject.SetActive(false);

            var wheelInput = carObject.AddComponent<G923DriverInput>();
            wheelInput.Settings = settings;

            carObject.AddComponent<KeyboardDriverInput>();
            carObject.AddComponent<DriverInputRouter>();

            var adapter = carObject.AddComponent<UvcpDriverAdapter>();
            adapter.Settings = settings;

            carObject.AddComponent<VehicleTelemetry>();

            var tuner = carObject.AddComponent<VehicleSubstepTuner>();
            tuner.Settings = settings;

            var ffb = carObject.AddComponent<LogitechForceFeedback>();
            ffb.Settings = settings;

            carObject.AddComponent<TrueForceHaptics>().Settings = settings;

            carObject.SetActive(true);

            var newCar = carObject.GetComponent<PG.CarController>();
            if (newCar == null)
            {
                Debug.LogError($"[PlayerVehicleSwitcher] {prefab.name} has no CarController");
                Destroy(carObject);
                return;
            }

            PG.CarController oldCar = currentCar;
            currentCar = newCar;
            newCar.StartEngine();
            Bind(newCar);

            if (oldCar != null)
            {
                var oldSfx = oldCar.VehicleSFX;
                if (oldSfx != null)
                    oldSfx.RemoveStudioListiner();

                Destroy(oldCar.gameObject);
            }

            Debug.Log($"[PlayerVehicleSwitcher] switched to {prefab.name} ({currentIndex + 1}/{carPrefabs.Length})");
        }

        void Bind(PG.CarController car)
        {
            if (car == null)
                return;

            Transform seat = car.FirstPersonCameraPos != null
                ? car.FirstPersonCameraPos
                : car.transform;

            Transform playerTarget = CockpitMounts.Find(seat, CockpitMounts.PlayerTargetName);
            Transform hudMount = CockpitMounts.Find(seat, CockpitMounts.HudMountName);
            Transform mirrorMount = CockpitMounts.Find(seat, CockpitMounts.MirrorMountName);

            if (cockpitRig != null)
                cockpitRig.PlayerTarget = playerTarget;

            if (hud != null && hudMount != null)
                Attach(hud.transform, hudMount);

            if (hud != null)
                hud.Rebind();

            if (mirror != null)
            {
                if (mirrorMount != null)
                    Attach(mirror.transform, mirrorMount);
                mirror.SetHiddenRoot(car.transform);
            }

            if (chaseCamera != null)
                chaseCamera.Target = car.transform;

            if (cockpitCamera != null && playerTarget != null)
                cockpitCamera.Target = playerTarget;
        }

        static void Attach(Transform child, Transform mount)
        {
            child.SetParent(mount, false);
            child.localPosition = Vector3.zero;
            child.localRotation = Quaternion.identity;
        }

        PG.CarController FindPlayerCar()
        {
            PG.CarController[] cars = FindObjectsOfType<PG.CarController>();
            foreach (PG.CarController car in cars)
            {
                if (car.GetComponent<UvcpDriverAdapter>() != null)
                    return car;
            }

            return cars.Length > 0 ? cars[0] : null;
        }

        ButtonControl FindSwitchButton()
        {
            if (switchButton != null && switchButton.device != null && switchButton.device.added)
                return switchButton;

            if (string.IsNullOrEmpty(switchButtonName))
                return null;

            string ending = "/" + switchButtonName;
            foreach (Joystick joystick in InputSystem.devices.OfType<Joystick>())
            {
                switchButton = joystick.allControls
                    .OfType<ButtonControl>()
                    .FirstOrDefault(control => control.path.EndsWith(ending, StringComparison.Ordinal));
                if (switchButton != null)
                    return switchButton;
            }

            return null;
        }
    }
}
