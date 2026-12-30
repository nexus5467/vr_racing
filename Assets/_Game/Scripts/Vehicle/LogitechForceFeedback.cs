using UnityEngine;
using UnityEngine.InputSystem;

namespace VRRacing
{
    /// <summary>
    /// Drives the G923 through the Logitech Steering Wheel SDK: spring centering, damper,
    /// a self-aligning constant force and the rev LEDs. Only ever added to the player car.
    /// </summary>
    [RequireComponent(typeof(PG.CarController))]
    public class LogitechForceFeedback : MonoBehaviour
    {
        [SerializeField] RacingSettings settings;
        [SerializeField] UvcpDriverAdapter adapter;
        [SerializeField] G923DriverInput wheel;
        [SerializeField] int deviceIndex;

        [Header("Normalization")]
        [Tooltip("Speed used as 100% for force scaling, in m/s.")]
        [SerializeField] float maxSpeed = 55f;

        [Header("Spring (centering)")]
        [SerializeField, Range(0f, 1f)] float springAtRest = 0.25f;
        [SerializeField, Range(0f, 1f)] float springAtSpeed = 0.75f;

        [Header("Damper")]
        [SerializeField, Range(0f, 1f)] float damperAtRest = 0.05f;
        [SerializeField, Range(0f, 1f)] float damperAtSpeed = 0.45f;

        [Header("Self-aligning constant force")]
        [SerializeField, Range(0f, 1f)] float steerResistance = 0.45f;
        [SerializeField, Range(0f, 1f)] float slideResistance = 0.35f;
        [SerializeField] bool invertConstantForce;

        [Header("Rev LEDs")]
        [SerializeField] bool shiftLeds = true;
        [SerializeField] float firstLedRpm = 4500f;
        [SerializeField] float redLineRpm = 6500f;

        static int activeCount;
        static bool sdkInitialized;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            activeCount = 0;
            sdkInitialized = false;
        }

        PG.CarController car;
        bool ready;
        int requestedRange198;
        bool effectsPlaying;
        bool warnedMissing;
        bool warnedUpdate;
        bool loggedEffects;
        bool loggedPlaying;
        float nextReadyCheck;
        float readyRetryDelay = 1f;
        float nextEffectWarn;
        float effectsStartTime;

        public RacingSettings Settings
        {
            get => settings;
            set => settings = value;
        }

        void Awake()
        {
            car = GetComponent<PG.CarController>();
            if (adapter == null)
                adapter = GetComponent<UvcpDriverAdapter>();
            if (wheel == null)
                wheel = GetComponent<G923DriverInput>();
        }

        void OnEnable()
        {
            activeCount++;
            warnedMissing = false;
            warnedUpdate = false;
            loggedEffects = false;
            loggedPlaying = false;
            readyRetryDelay = 1f;
            nextReadyCheck = 0f;
            InputSystem.onDeviceChange += OnDeviceChange;

            if (activeCount == 1)
                sdkInitialized = InitializeSdk();

            Desktop.R197Wheel.Sdk(sdkInitialized);
            if (sdkInitialized && !Desktop.R196Settings.ReleaseWheel)
                Acquire();
        }

        void OnDeviceChange(InputDevice device, InputDeviceChange change)
        {
            if (change == InputDeviceChange.Added || change == InputDeviceChange.Reconnected)
            {
                readyRetryDelay = 1f;
                nextReadyCheck = 0f;
            }
        }

        // The driver needs a window handle to associate force effects with the foreground
        // application; LogiUpdate reports failure without one. Fall back to the plain init when
        // no handle is available (batch mode).
        static bool InitializeSdk()
        {
            try
            {
                System.IntPtr hwnd = System.Diagnostics.Process.GetCurrentProcess().MainWindowHandle;
                bool initialized = LogitechGSDK.LogiSteeringInitializeWithWindow(false, hwnd);
                Debug.Log($"[LogitechFFB] LogiSteeringInitializeWithWindow(hwnd=0x{hwnd.ToInt64():X}) -> {initialized}");

                if (initialized)
                    return true;

                initialized = LogitechGSDK.LogiSteeringInitialize(false);
                Debug.Log($"[LogitechFFB] LogiSteeringInitialize -> {initialized}");
                return initialized;
            }
            catch (System.Exception exception)
            {
                Debug.LogError($"[LogitechFFB] SDK failed to load: {exception.Message}");
                return false;
            }
        }

        // LogiIsConnected only reports a state once LogiUpdate has polled the driver, and the
        // wheel can enumerate after the scene loads, so the check is repeated while not ready.
        void Acquire()
        {
            bool updated = LogitechGSDK.LogiUpdate();
            ready = LogitechGSDK.LogiIsConnected(deviceIndex) && LogitechGSDK.LogiHasForceFeedback(deviceIndex);

            if (!ready)
            {
                if (!warnedMissing)
                {
                    warnedMissing = true;
                    Debug.LogWarning($"[LogitechFFB] Logitech wheel with force feedback not connected yet (LogiUpdate={updated}); retrying.");
                }

                return;
            }

            var properties = new LogitechGSDK.LogiControllerPropertiesData();
            bool hasProperties = LogitechGSDK.LogiGetCurrentControllerProperties(deviceIndex, ref properties);
            bool propertiesValid = hasProperties &&
                                   properties.wheelRange >= 90 && properties.wheelRange <= 1080 &&
                                   properties.overallGain >= 0 && properties.overallGain <= 150;

            if (propertiesValid)
            {
                bool changed = false;

                if (!properties.forceEnable)
                {
                    properties.forceEnable = true;
                    changed = true;
                }

                if (properties.overallGain <= 0)
                {
                    properties.overallGain = 100;
                    changed = true;
                }

                if (properties.springGain <= 0)
                {
                    properties.springGain = 100;
                    changed = true;
                }

                if (properties.damperGain <= 0)
                {
                    properties.damperGain = 100;
                    changed = true;
                }

                // LogiSetOperatingRange is ignored while the wheel does not let games change
                // its settings, which is the default state on some installs.
                if (!properties.allowGameSettings)
                {
                    properties.allowGameSettings = true;
                    changed = true;
                }

                if (changed)
                {
                    LogitechGSDK.LogiSetPreferredControllerProperties(properties);
                    Debug.Log("[LogitechFFB] applied game defaults to wheel properties.");
                }
            }

            // The game owns the steering range: the wheel is set to it so the HID axis spans
            // the configured lock and the in-car wheel turns half the range at full lock.
            int targetRange = Mathf.RoundToInt(wheel != null ? wheel.SteeringRangeDegrees : 360f);
            requestedRange198 = targetRange;
            bool rangeSet = LogitechGSDK.LogiSetOperatingRange(deviceIndex, targetRange);
            int currentRange = 0;
            bool hasRange = LogitechGSDK.LogiGetOperatingRange(deviceIndex, ref currentRange);
            Desktop.R197Wheel.Range(hasRange ? currentRange == targetRange : rangeSet);

            Debug.Log($"[LogitechFFB] ready: {ProductName(deviceIndex)} | update={updated}" +
                      $" | range={(hasRange ? currentRange.ToString() : "?")} (game {targetRange}, set={rangeSet})" +
                      $" | force={(propertiesValid ? properties.forceEnable.ToString() : "?")}" +
                      $" gain={(propertiesValid ? properties.overallGain.ToString() : "?")}" +
                      $" spring={(propertiesValid ? properties.springGain.ToString() : "?")}" +
                      $" damper={(propertiesValid ? properties.damperGain.ToString() : "?")}" +
                      $" allowGameSettings={(propertiesValid ? properties.allowGameSettings.ToString() : "?")}");
        }

        void OnDisable()
        {
            InputSystem.onDeviceChange -= OnDeviceChange;

            if (ready)
            {
                StopEffects();
                ready = false;
            }

            activeCount = Mathf.Max(0, activeCount - 1);

            if (activeCount == 0 && sdkInitialized)
            {
                LogitechGSDK.LogiSteeringShutdown();
                sdkInitialized = false;
            }
        }

        void OnApplicationQuit()
        {
            if (ready)
            {
                StopEffects();
                ready = false;
            }

            if (sdkInitialized)
            {
                LogitechGSDK.LogiSteeringShutdown();
                sdkInitialized = false;
                activeCount = 0;
            }
        }

        void Update()
        {
            if (!sdkInitialized)
                return;

            // NEW R14.56. Effects outlive the physics clock. Stop all three
            // exactly once; the next normal update rebuilds them from live input.
            if (Desktop.R196Settings.ReleaseWheel)
            {
                if (ready && effectsPlaying)
                    StopEffects();
                return;
            }

            // NEW R14.58. Reacquire only after leaving the paused calibration UI.
            if (ready && wheel != null && requestedRange198 != Mathf.RoundToInt(wheel.SteeringRangeDegrees))
            {
                if (effectsPlaying) StopEffects();
                ready = false;
                nextReadyCheck = 0f;
            }
            if (!ready)
            {
                if (Time.unscaledTime < nextReadyCheck)
                    return;

                Acquire();
                if (!ready)
                {
                    nextReadyCheck = Time.unscaledTime + readyRetryDelay;
                    readyRetryDelay = Mathf.Min(readyRetryDelay * 2f, 30f);
                }
                return;
            }

            if (car == null)
                return;

            bool enabled = settings == null || settings.FfbEnabled;
            if (!enabled)
            {
                if (effectsPlaying)
                    StopEffects();
                return;
            }

            bool updated = LogitechGSDK.LogiUpdate();
            if (!updated && !warnedUpdate)
            {
                warnedUpdate = true;
                Debug.LogWarning("[LogitechFFB] LogiUpdate returned false; force feedback may not be delivered.");
            }

            // TrueForce owns the torque while its session is open; keep the rev LEDs here.
            if (TrueForceHaptics.IsDrivingForces)
            {
                if (effectsPlaying)
                    StopEffects();

                if (shiftLeds)
                    LogitechGSDK.LogiPlayLeds(deviceIndex, car.EngineRPM, firstLedRpm, redLineRpm);

                return;
            }

            float gain = settings != null ? settings.FfbGain : 0.7f;
            float speed = Mathf.Abs(car.CurrentSpeed);
            float speed01 = Mathf.Clamp01(speed / Mathf.Max(1f, maxSpeed));

            int spring = Mathf.RoundToInt(Mathf.Lerp(springAtRest, springAtSpeed, speed01) * gain * 100f);
            int damper = Mathf.RoundToInt(Mathf.Lerp(damperAtRest, damperAtSpeed, speed01) * gain * 100f);

            float steer = adapter != null ? adapter.LastInput.Steer : 0f;
            float lateral = car.RB != null ? Vector3.Dot(car.RB.velocity, car.transform.right) : 0f;
            float slide = Mathf.Clamp(lateral / 6f, -1f, 1f) * slideResistance * speed01;
            float constant = (-steer * steerResistance * (0.15f + 0.85f * speed01) + slide) * gain;
            // NEW R14.43. Match the front contact loss in the legacy path.
            // Preserve spring, damper, torque polarity and configured limits.
            constant = Mathf.Clamp(constant, -1f, 1f) * Desktop.R169Effects.SteeringLoad(car);
            if (invertConstantForce)
                constant = -constant;

            int constantPercent = Mathf.RoundToInt(constant * 100f);
            bool springOk = LogitechGSDK.LogiPlaySpringForce(deviceIndex, 0, 100, spring);
            bool damperOk = LogitechGSDK.LogiPlayDamperForce(deviceIndex, damper);
            bool constantOk = LogitechGSDK.LogiPlayConstantForce(deviceIndex, constantPercent);
            effectsPlaying = true;

            if (!loggedEffects)
            {
                loggedEffects = true;
                effectsStartTime = Time.unscaledTime;
                Debug.Log($"[LogitechFFB] effect calls spring={springOk}({spring}) damper={damperOk}({damper}) constant={constantOk}({constantPercent})");
            }
            else if ((!springOk || !damperOk || !constantOk) && Time.unscaledTime >= nextEffectWarn)
            {
                nextEffectWarn = Time.unscaledTime + 5f;
                Debug.LogWarning($"[LogitechFFB] effect rejected: spring={springOk} damper={damperOk} constant={constantOk}");
            }

            if (!loggedPlaying && Time.unscaledTime >= effectsStartTime + 0.5f)
            {
                loggedPlaying = true;
                Debug.Log($"[LogitechFFB] isPlaying" +
                          $" spring={LogitechGSDK.LogiIsPlaying(deviceIndex, LogitechGSDK.LOGI_FORCE_SPRING)}" +
                          $" damper={LogitechGSDK.LogiIsPlaying(deviceIndex, LogitechGSDK.LOGI_FORCE_DAMPER)}" +
                          $" constant={LogitechGSDK.LogiIsPlaying(deviceIndex, LogitechGSDK.LOGI_FORCE_CONSTANT)}");
            }

            if (shiftLeds)
                LogitechGSDK.LogiPlayLeds(deviceIndex, car.EngineRPM, firstLedRpm, redLineRpm);
        }

        void StopEffects()
        {
            LogitechGSDK.LogiStopConstantForce(deviceIndex);
            LogitechGSDK.LogiStopDamperForce(deviceIndex);
            LogitechGSDK.LogiStopSpringForce(deviceIndex);
            effectsPlaying = false;
        }

        static string ProductName(int index)
        {
            var name = new System.Text.StringBuilder(128);
            return LogitechGSDK.LogiGetFriendlyProductName(index, name, name.Capacity)
                ? name.ToString()
                : "Logitech wheel";
        }
    }
}
