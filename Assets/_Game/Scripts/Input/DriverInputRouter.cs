using UnityEngine;

namespace VRRacing
{
    public class DriverInputRouter : MonoBehaviour
    {
        public enum SourceMode
        {
            Auto,
            Wheel,
            Keyboard
        }

        [SerializeField] G923DriverInput wheel;
        [SerializeField] KeyboardDriverInput keyboard;
        [SerializeField] SourceMode mode = SourceMode.Auto;

        public SourceMode Mode
        {
            get
            {
                var choice = Desktop.R198Devices.Source(mode);
                return choice == SourceMode.Wheel && Desktop.R198Devices.Complete &&
                       (wheel == null || !wheel.IsActive || !wheel.IsAvailable) ? SourceMode.Keyboard : choice;
            }
            set => mode = value;
        }

        public string ActiveSourceName { get; private set; } = "None";

        // NEW R14.43. Remember who supplied this actual steering sample,
        // including mixed keyboard/pedal and wheel operation.
        internal bool SteeringFromKeys { get; private set; }
        string lastActiveName;

        void Awake()
        {
            if (wheel == null)
                wheel = GetComponent<G923DriverInput>();
            if (keyboard == null)
                keyboard = GetComponent<KeyboardDriverInput>();
        }

        public DriverInput Read()
        {
            SteeringFromKeys = false;
            DriverInput result;
            string sourceName;

            // NEW R14.58. Continue polling for the first valid pedal packet after
            // reconnection. The menu always remains reachable from the keyboard.
            switch (Desktop.R198Devices.Source(mode))
            {
                case SourceMode.Wheel:
                    result = wheel != null && wheel.IsAvailable ? wheel.Read() : default;
                    if (Desktop.R198Devices.Complete && (wheel == null || !wheel.IsAvailable || !wheel.IsActive))
                    {
                        SteeringFromKeys = keyboard != null && keyboard.IsAvailable;
                        result = SteeringFromKeys ? keyboard.Read() : default;
                        sourceName = SteeringFromKeys ? "Keyboard (G923 inactive)" : "None";
                    }
                    else sourceName = wheel != null ? wheel.DisplayName : "None";
                    break;
                case SourceMode.Keyboard:
                    SteeringFromKeys = keyboard != null;
                    result = keyboard != null ? keyboard.Read() : default;
                    sourceName = keyboard != null ? keyboard.DisplayName : "None";
                    break;
                default:
                    result = ReadCombined(out sourceName);
                    break;
            }

            ActiveSourceName = sourceName;
            if (ActiveSourceName != lastActiveName)
            {
                lastActiveName = ActiveSourceName;
                Debug.Log($"[DriverInputRouter] active source: {ActiveSourceName}");
            }

            return result;
        }

        DriverInput ReadCombined(out string sourceName)
        {
            bool hasWheel = wheel != null && wheel.IsAvailable;
            bool hasKeyboard = keyboard != null && keyboard.IsAvailable;

            if (!hasWheel && !hasKeyboard)
            {
                sourceName = "None";
                return default;
            }

            // Keep polling a bound wheel even while inactive so its first report can activate it.
            DriverInput wheelInput = hasWheel ? wheel.Read() : default;
            DriverInput keyboardInput = hasKeyboard ? keyboard.Read() : default;

            // An inactive wheel contributes nothing: keyboard drives alone until the wheel's
            // first real state report arrives.
            if (!hasWheel || !wheel.IsActive)
            {
                sourceName = hasKeyboard ? "Keyboard (G923 inactive)" : "None";
                SteeringFromKeys = hasKeyboard;
                return keyboardInput;
            }

            if (hasKeyboard)
                sourceName = "Wheel + Keyboard";
            else
                sourceName = wheel.DisplayName;

            bool keyboardSteering = hasKeyboard && keyboard.SteerHeld;
            SteeringFromKeys = keyboardSteering;

            return new DriverInput
            {
                Throttle = Mathf.Max(wheelInput.Throttle, keyboardInput.Throttle),
                Brake = Mathf.Max(wheelInput.Brake, keyboardInput.Brake),
                Steer = keyboardSteering ? keyboardInput.Steer : wheelInput.Steer,
                Handbrake = wheelInput.Handbrake || keyboardInput.Handbrake,
                Boost = wheelInput.Boost || keyboardInput.Boost
            };
        }
    }
}
