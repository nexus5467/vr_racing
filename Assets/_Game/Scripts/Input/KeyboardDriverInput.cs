using UnityEngine;
using UnityEngine.InputSystem;

namespace VRRacing
{
    public class KeyboardDriverInput : MonoBehaviour, IDriverInputSource
    {
        [SerializeField] float steerRate = 5.5f;
        [SerializeField] float returnRate = 9.0f;
        [SerializeField] float reverseSwitchRate = 16.0f;

        float steer;

        public string DisplayName => "Keyboard";
        public bool IsAvailable => Keyboard.current != null;
        public bool SteerHeld { get; private set; }

        public bool DriftHeld { get; private set; }
        public float TurnRequest { get; private set; }

        void OnDisable()
        {
            steer = TurnRequest = 0f;
            SteerHeld = DriftHeld = false;
        }

        public DriverInput Read()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null)
            {
                steer = 0f;
                SteerHeld = DriftHeld = false;
                TurnRequest = 0f;
                return default;
            }

            bool steerLeft = keyboard[Desktop.R196Settings.Binding(2)].isPressed || keyboard.leftArrowKey.isPressed;
            bool steerRight = keyboard[Desktop.R196Settings.Binding(3)].isPressed || keyboard.rightArrowKey.isPressed;
            SteerHeld = steerLeft || steerRight;

            float target = 0f;
            if (steerLeft)
                target -= 1f;
            if (steerRight)
                target += 1f;

            TurnRequest = target;
            DriftHeld = keyboard[Desktop.R196Settings.Binding(4)].isPressed;
            float rate = steerRate;
            if (Mathf.Approximately(target, 0f))
                rate = returnRate;
            else if (target * steer < -0.01f)
                rate = reverseSwitchRate; // 左右反切瞬间过零，绝不残留反方向滞后

            rate *= Desktop.R196Settings.SteerRate(Mathf.Approximately(target, 0f));
            steer = Mathf.MoveTowards(steer, target, rate * Time.deltaTime);

            bool throttle = keyboard[Desktop.R196Settings.Binding(0)].isPressed || keyboard.upArrowKey.isPressed;
            bool brake = keyboard[Desktop.R196Settings.Binding(1)].isPressed || keyboard.downArrowKey.isPressed;

            return new DriverInput
            {
                Throttle = throttle ? 1f : 0f,
                Brake = brake ? 1f : 0f,
                Steer = steer,
                Handbrake = DriftHeld,
                Boost = keyboard[Desktop.R196Settings.Binding(5)].isPressed
            };
        }
    }
}
