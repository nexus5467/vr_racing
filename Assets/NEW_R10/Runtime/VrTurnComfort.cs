using UnityEngine;
using UnityEngine.InputSystem;

namespace VRRacing.Desktop
{
    // Dynamic stereo-safe peripheral vignette for VR turning, drifting, and hard braking.
    // Reuses R149Comfort's fullscreen stereo triangle (zero post-processing overhead).
    [DefaultExecutionOrder(1720)]
    public sealed class VrTurnComfort : MonoBehaviour
    {
        const string PrefKey = "VRRacing.VR.ComfortVignette";
        static readonly string[] ModeNames = { "OFF", "STANDARD", "STRONG" };

        public static VrTurnComfort Current { get; private set; }
        public int Mode => mode;

        XrViewDirector view;
        R160Quality detail;
        PlayerVehicleSwitcher switcher;
        R149Comfort overlay;
        Camera boundEye;
        Rigidbody carRb;
        PG.CarController carRef;

        int mode = 1; // 0 = Off, 1 = Standard, 2 = Strong
        float currentStrength;
        float lastForwardSpeed;
        bool hasLastSpeed;

        public void Bind(XrViewDirector director, R160Quality owner)
        {
            Current = this;
            view = director;
            detail = owner;
            switcher = FindObjectOfType<PlayerVehicleSwitcher>();
            mode = Mathf.Clamp(PlayerPrefs.GetInt(PrefKey, 1), 0, 2);
        }

        public void SetMode(int next)
        {
            mode = Mathf.Clamp(next, 0, 2);
            PlayerPrefs.SetInt(PrefKey, mode);
            PlayerPrefs.Save();
            if (detail) detail.Notify("VR COMFORT   /   " + ModeNames[mode]);
        }

        void Update()
        {
            if (!view) return;

            var k = Keyboard.current;
            if (k != null && k.f3Key.wasPressedThisFrame && Time.timeScale > 0)
            {
                mode = (mode + 1) % 3;
                PlayerPrefs.SetInt(PrefKey, mode);
                PlayerPrefs.Save();
                if (detail) detail.Notify("VR COMFORT   /   " + ModeNames[mode]);
            }

            bool activeVr = view.XrActive && view.ActiveCamera && mode > 0;
            if (!activeVr)
            {
                SetVignette(0f);
                hasLastSpeed = false;
                return;
            }

            EnsureOverlay(view.ActiveCamera);
            if (!overlay) return;

            if (!switcher) switcher = FindObjectOfType<PlayerVehicleSwitcher>();
            var activeCar = switcher ? switcher.CurrentCar : null;
            if (activeCar != carRef)
            {
                carRef = activeCar;
                carRb = activeCar ? activeCar.RB : null;
                if (!carRb && activeCar) carRb = activeCar.GetComponent<Rigidbody>();
                hasLastSpeed = false;
            }

            float dt = Mathf.Clamp(Time.unscaledDeltaTime, 0.001f, 0.05f);
            float target = 0f;

            if (carRb && Time.timeScale > 0f)
            {
                Transform t = carRb.transform;
                Vector3 vel = carRb.velocity;
                float speed = vel.magnitude;

                // Only engage once the car is actually moving (> ~3.5 km/h).
                if (speed > 1.0f)
                {
                    float yawRate = Mathf.Abs(carRb.angularVelocity.y);
                    float lateralSpeed = Mathf.Abs(Vector3.Dot(vel, t.right));
                    float forwardSpeed = Vector3.Dot(vel, t.forward);

                    float brakeDecel = 0f;
                    if (hasLastSpeed)
                        brakeDecel = Mathf.Max(0f, (lastForwardSpeed - forwardSpeed) / dt);
                    lastForwardSpeed = forwardSpeed;
                    hasLastSpeed = true;

                    bool strong = mode == 2;
                    float yawMin = strong ? 0.14f : 0.22f;
                    float yawMax = strong ? 0.85f : 1.15f;
                    float latMin = strong ? 1.5f : 2.2f;
                    float latMax = strong ? 8.5f : 11.5f;
                    float maxCap = strong ? 0.96f : 0.78f;

                    float yawFactor = Mathf.InverseLerp(yawMin, yawMax, yawRate);
                    float driftFactor = Mathf.InverseLerp(latMin, latMax, lateralSpeed);
                    float brakeFactor = Mathf.InverseLerp(12f, 28f, brakeDecel) * 0.45f;

                    float combined = Mathf.Max(yawFactor, driftFactor, brakeFactor);
                    // Smooth ease-in so gentle lane adjustments stay unobtrusive.
                    combined = combined * combined * (3f - 2f * combined);
                    target = combined * maxCap;
                }
                else
                {
                    hasLastSpeed = false;
                }
            }

            // Fast attack to catch drift/turn onset immediately; smooth release to avoid jarring snap-open.
            float rate = target > currentStrength ? 10.5f : 2.6f;
            currentStrength = Mathf.MoveTowards(currentStrength, target, rate * dt);
            if (currentStrength < 0.003f) currentStrength = 0f;
            overlay.Vignette(currentStrength);
        }

        void EnsureOverlay(Camera eye)
        {
            if (overlay && boundEye == eye) return;
            if (overlay) Destroy(overlay.gameObject);
            boundEye = eye;
            overlay = eye ? R149Comfort.Create(eye) : null;
            currentStrength = 0f;
        }

        void SetVignette(float value)
        {
            currentStrength = value;
            if (overlay) overlay.Vignette(value);
        }

        void OnDestroy()
        {
            if (Current == this) Current = null;
            if (overlay) Destroy(overlay.gameObject);
            overlay = null;
            boundEye = null;
        }
    }
}
