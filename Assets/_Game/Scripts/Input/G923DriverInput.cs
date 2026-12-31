using System;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace VRRacing
{
    public class G923DriverInput : MonoBehaviour, IDriverInputSource
    {
        [Header("Device")]
        [SerializeField] string productFilter = "G923";
        [SerializeField] bool acceptAnyJoystick;
        [SerializeField] float rescanInterval = 1f;

        [Header("Axes")]
        [SerializeField] string steerAxis = "stick/x";
        [SerializeField] string throttleAxis = "z";
        [SerializeField] string brakeAxis = "rz";
        [SerializeField] bool invertSteer;

        [Header("Steering")]
        [SerializeField] RacingSettings settings;

        [Header("Deadzones")]
        [SerializeField, Range(0f, 0.5f)] float pedalDeadzone = 0.02f;

        [Header("Pedal axis")]
        [Tooltip("G923 pedals report +1 at rest and move toward -1 when pressed. Until a pedal axis reports a value it is held at zero.")]
        [SerializeField] float pedalRestValue = 1f;

        [Header("Buttons")]
        [Tooltip("Optional control name on the wheel, e.g. buttonSouth. Empty disables.")]
        [SerializeField] string handbrakeButton = "";
        [SerializeField] string boostButton = "";

        Joystick wheel;
        AxisControl steerControl;
        AxisControl throttleControl;
        AxisControl brakeControl;
        ButtonControl handbrakeControl;
        ButtonControl boostControl;

        float nextScan;
        float nextDump;
        bool loggedMissing;
        bool deviceScanDirty = true;
        static readonly bool DumpAxes = Environment.GetCommandLineArgs().Contains("-wheeldebug");

        bool active, mapped197;

        float steerRaw;
        float steerInput;
        float throttleRaw;
        float brakeRaw;
        float throttleInput;
        float brakeInput;

        public RacingSettings Settings
        {
            get => settings;
            set => settings = value;
        }

        public float SteerRawValue => steerRaw;
        public float SteerInputValue => steerInput;
        public float ThrottleRawValue => throttleRaw;
        public float BrakeRawValue => brakeRaw;
        public float ThrottleInputValue => throttleInput;
        public float BrakeInputValue => brakeInput;
        public float PedalRestValue => pedalRestValue;

        // NEW R14.58. Show the actual two neutral values on the diagnosis HUD.
        bool Calibrated => mapped197 && Desktop.R198Devices.Calibrated;
        public float ThrottleRestValue => Calibrated ? Desktop.R198Devices.Saved.gasRest : pedalRestValue;
        public float BrakeRestValue => Calibrated ? Desktop.R198Devices.Saved.brakeRest : pedalRestValue;

        public bool IsActive => active && !Desktop.R198Devices.KeysOnly;

        // The game owns the steering range: the wheel is set to this range, so the axis spans
        // exactly this many degrees and needs no further scaling.
        public float SteeringRangeDegrees => settings != null ? settings.SteeringRangeDegrees : Desktop.R198Devices.RangeOr(360);
        public bool WheelBound => wheel != null && wheel.added;
        public string BoundProduct => wheel != null ? wheel.description.product : "none";
        public string SteerPath => steerControl != null ? steerControl.path : "-";
        public string ThrottlePath => throttleControl != null ? throttleControl.path : "-";
        public string BrakePath => brakeControl != null ? brakeControl.path : "-";

        public string DisplayName => wheel != null ? wheel.description.product : "G923 (offline)";
        public bool IsAvailable
        {
            get
            {
                // The router checks availability before polling. Refresh a late
                // USB connection here as well, including a wheel replaced mid-run.
                EnsureBound();
                return wheel != null && wheel.added && wheel.enabled;
            }
        }

        public void Rescan()
        {
            ClearBinding();
            deviceScanDirty = true;
            nextScan = 0f;
            EnsureBound();
        }

        public DriverInput Read()
        {
            EnsureBound();

            if (wheel == null)
                return default;

            if (DumpAxes && Time.unscaledTime >= nextDump)
            {
                nextDump = Time.unscaledTime + 1f;
                DumpAllAxes();
            }

            steerRaw = steerControl.ReadValue();
            throttleRaw = throttleControl.ReadValue();
            brakeRaw = brakeControl.ReadValue();

            // RC1. Never inherit an open throttle, lock or brake from a hot plug.
            var profile = Desktop.R198Devices.Saved;
            bool signal = Mathf.Abs(throttleRaw) > .001f && Mathf.Abs(brakeRaw) > .001f;
            if (!active && signal && (!mapped197 ||
                (Mathf.Abs(Calibrated ? profile.Steer(steerRaw) : steerRaw) < .18f &&
                 (Calibrated ? profile.Gas(throttleRaw) : ToPedal(throttleRaw, pedalRestValue)) <= .08f &&
                 (Calibrated ? profile.Brake(brakeRaw) : ToPedal(brakeRaw, pedalRestValue)) <= .08f)))
            {
                active = true;
                Debug.Log($"[G923DriverInput] activated: throttle={throttleRaw:0.000}, " +
                          $"brake={brakeRaw:0.000}, rest={pedalRestValue:0.000}");
            }

            if (mapped197) Desktop.R197Wheel.Pedals(wheel, active);
            if (!active || Desktop.R195Session.Consumes || Time.timeScale <= 0f)
                return default;

            float steerTravel = Calibrated ? profile.Steer(steerRaw) : steerRaw;
            if (invertSteer)
                steerTravel = -steerTravel;

            steerInput = Desktop.R196Settings.Wheel(Mathf.Clamp(steerTravel, -1f, 1f));

            throttleInput = Calibrated ? ApplyDeadzone(profile.Gas(throttleRaw), pedalDeadzone) : ToPedal(throttleRaw, pedalRestValue);
            brakeInput = Calibrated ? ApplyDeadzone(profile.Brake(brakeRaw), pedalDeadzone) : ToPedal(brakeRaw, pedalRestValue);

            return new DriverInput
            {
                Throttle = throttleInput,
                Brake = brakeInput,
                Steer = steerInput,
                Handbrake = mapped197 ? Desktop.R197Wheel.Drive(wheel, 8) || Desktop.R197Wheel.Drive(wheel, 10) : handbrakeControl != null && handbrakeControl.isPressed,
                Boost = mapped197 ? Desktop.R197Wheel.Drive(wheel, 9) : boostControl != null && boostControl.isPressed
            };
        }

        void OnEnable()
        {
            nextScan = 0f;
            loggedMissing = false;
            deviceScanDirty = true;
            InputSystem.onDeviceChange += OnDeviceChange;
            EnsureBound();
        }

        void OnDisable()
        {
            InputSystem.onDeviceChange -= OnDeviceChange;
            ClearBinding();
        }

        void OnDeviceChange(InputDevice device, InputDeviceChange change)
        {
            if (wheel != null && (!wheel.added || wheel == device && (change == InputDeviceChange.Disabled ||
                change == InputDeviceChange.Disconnected || change == InputDeviceChange.Removed ||
                change == InputDeviceChange.SoftReset || change == InputDeviceChange.HardReset)))
                ClearBinding();

            deviceScanDirty = true;
            nextScan = 0f;
        }

        void ClearBinding()
        {
            steerRaw = throttleRaw = brakeRaw = steerInput = throttleInput = brakeInput = 0f;
            mapped197 = false;
            wheel = null;
            steerControl = null;
            throttleControl = null;
            brakeControl = null;
            handbrakeControl = null;
            boostControl = null;
            active = false;
        }

        float ToPedal(float raw, float rest)
        {
            float span = Mathf.Max(1f - rest, 1f + rest);
            if (span < 0.0001f)
                return 0f;

            float travel = Mathf.Abs(raw - rest) / span;
            return ApplyDeadzone(Mathf.Clamp01(travel), pedalDeadzone);
        }

        static float ApplyDeadzone(float value, float deadzone)
        {
            float magnitude = Mathf.Abs(value);
            if (magnitude <= deadzone)
                return 0f;

            return Mathf.Sign(value) * (magnitude - deadzone) / (1f - deadzone);
        }

        void EnsureBound()
        {
            if (wheel != null)
            {
                if (wheel.added && wheel.enabled)
                    return;

                ClearBinding();
                deviceScanDirty = true;
            }

            if (!deviceScanDirty && Time.unscaledTime < nextScan)
                return;

            deviceScanDirty = false;
            nextScan = Time.unscaledTime + Mathf.Max(rescanInterval, 5f);

            var devices = InputSystem.devices;
            for (int i = 0; i < devices.Count; i++)
            {
                if (!(devices[i] is Joystick joystick) || !joystick.enabled)
                    continue;

                bool matchesProduct = string.IsNullOrEmpty(productFilter) ||
                                      (joystick.description.product != null &&
                                       joystick.description.product.IndexOf(productFilter, StringComparison.OrdinalIgnoreCase) >= 0);

                if (!matchesProduct && productFilter == "G923") matchesProduct = Desktop.R197Wheel.IsG923(joystick);
                if (!matchesProduct && !acceptAnyJoystick)
                    continue;

                AxisControl steer = FindAxis(joystick, steerAxis) ?? FindAny(joystick, "stick/x", "x");
                AxisControl throttle = FindAxis(joystick, throttleAxis) ?? FindAny(joystick, "z", "rz");
                AxisControl brake = FindAxis(joystick, brakeAxis) ?? FindAny(joystick, "rz", "z");

                if (steer == null || throttle == null || brake == null || throttle == brake)
                    continue;

                wheel = joystick;
                mapped197 = Desktop.R197Wheel.IsG923(joystick);
                steerControl = steer;
                throttleControl = throttle;
                brakeControl = brake;
                handbrakeControl = FindButton(joystick, handbrakeButton);
                boostControl = FindButton(joystick, boostButton);
                loggedMissing = false;
                active = false;

                Debug.Log($"[G923DriverInput] bound '{joystick.description.product}' " +
                          $"({joystick.description.interfaceName}): {steer.path}, {throttle.path}, {brake.path} | " +
                          $"steering range={SteeringRangeDegrees:0} | " +
                          $"pedal rest={pedalRestValue:0.000}");

                return;
            }

            if (!loggedMissing)
            {
                loggedMissing = true;
                Debug.Log("[G923DriverInput] no matching wheel found, waiting for rescan.");
            }
        }

        void DumpAllAxes()
        {
            var builder = new System.Text.StringBuilder(512);
            builder.Append("[G923Dump] ");

            foreach (AxisControl axis in wheel.allControls.OfType<AxisControl>())
                builder.Append(axis.path).Append('=').Append(axis.ReadValue().ToString("0.000")).Append("  ");

            Debug.Log(builder.ToString());
        }

        static AxisControl FindAxis(Joystick joystick, string suffix)
        {
            if (string.IsNullOrEmpty(suffix))
                return null;

            string ending = "/" + suffix;
            var controls = joystick.allControls;
            for (int i = 0; i < controls.Count; i++)
            {
                if (controls[i] is AxisControl axis && axis.path.EndsWith(ending, StringComparison.Ordinal))
                    return axis;
            }
            return null;
        }

        static AxisControl FindAny(Joystick joystick, params string[] suffixes)
        {
            foreach (string suffix in suffixes)
            {
                AxisControl axis = FindAxis(joystick, suffix);
                if (axis != null)
                    return axis;
            }

            return null;
        }

        static ButtonControl FindButton(Joystick joystick, string name)
        {
            if (string.IsNullOrEmpty(name))
                return null;

            string ending = "/" + name;
            var controls = joystick.allControls;
            for (int i = 0; i < controls.Count; i++)
            {
                if (controls[i] is ButtonControl button && button.path.EndsWith(ending, StringComparison.Ordinal))
                    return button;
            }
            return null;
        }
    }
}
