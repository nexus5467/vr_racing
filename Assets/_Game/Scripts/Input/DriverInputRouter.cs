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
        [SerializeField] XrDriverInput xr;
        [SerializeField] SourceMode mode = SourceMode.Auto;

        public SourceMode Mode
        {
            get => mode;
            set => mode = value;
        }

        public string ActiveSourceName { get; private set; } = "None";

        string lastActiveName;

        void Awake()
        {
            if (wheel == null)
                wheel = GetComponent<G923DriverInput>();
            if (keyboard == null)
                keyboard = GetComponent<KeyboardDriverInput>();
            if (xr == null)
                xr = GetComponent<XrDriverInput>();
        }

        public DriverInput Read()
        {
            DriverInput result;
            string sourceName;

            switch (mode)
            {
                case SourceMode.Wheel:
                    result = wheel != null ? wheel.Read() : default;
                    sourceName = wheel != null ? wheel.DisplayName : "None";
                    break;
                case SourceMode.Keyboard:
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

            if (xr == null)
                xr = GetComponent<XrDriverInput>();
            DriverInput xrInput = default;
            bool xrDriving = false;
            if (xr != null && xr.IsAvailable)
            {
                xrInput = xr.Read();
                xrDriving = xr.Active;
            }

            if (!hasWheel && !hasKeyboard && !xrDriving)
            {
                sourceName = "None";
                return default;
            }

            // Keep polling a bound wheel even while inactive so its first report can activate it.
            DriverInput wheelInput = hasWheel ? wheel.Read() : default;
            DriverInput keyboardInput = hasKeyboard ? keyboard.Read() : default;

            DriverInput result;
            // An inactive wheel contributes nothing: keyboard drives alone until the wheel's
            // first real state report arrives.
            if (!hasWheel || !wheel.IsActive)
            {
                sourceName = hasKeyboard ? "Keyboard (G923 inactive)" : "None";
                result = keyboardInput;
            }
            else
            {
                sourceName = hasKeyboard ? "Wheel + Keyboard" : wheel.DisplayName;
                bool keyboardSteering = hasKeyboard && keyboard.SteerHeld;
                result = new DriverInput
                {
                    Throttle = Mathf.Max(wheelInput.Throttle, keyboardInput.Throttle),
                    Brake = Mathf.Max(wheelInput.Brake, keyboardInput.Brake),
                    Steer = keyboardSteering ? keyboardInput.Steer : wheelInput.Steer,
                    Handbrake = wheelInput.Handbrake || keyboardInput.Handbrake,
                    Boost = wheelInput.Boost || keyboardInput.Boost
                };
            }

            // A headset controller takes over steering once its stick or triggers are used;
            // a real wheel keeps priority over the motion controllers.
            if (xrDriving && !(hasWheel && wheel.IsActive))
            {
                result.Steer = xrInput.Steer;
                result.Throttle = Mathf.Max(result.Throttle, xrInput.Throttle);
                result.Brake = Mathf.Max(result.Brake, xrInput.Brake);
                result.Handbrake = result.Handbrake || xrInput.Handbrake;
                sourceName = "VR controller";
            }

            return result;
        }
    }
}
