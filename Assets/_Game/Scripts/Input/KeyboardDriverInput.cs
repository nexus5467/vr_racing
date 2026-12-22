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

            bool steerLeft = keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed;
            bool steerRight = keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed;
            SteerHeld = steerLeft || steerRight;

            float target = 0f;
            if (steerLeft)
                target -= 1f;
            if (steerRight)
                target += 1f;

            TurnRequest = target;
            DriftHeld = keyboard.spaceKey.isPressed;
            float rate = steerRate;
            if (Mathf.Approximately(target, 0f))
                rate = returnRate;
            else if (target * steer < -0.01f)
                rate = reverseSwitchRate; // 左右反切瞬间过零，绝不残留反方向滞后

            steer = Mathf.MoveTowards(steer, target, rate * Time.deltaTime);

            bool throttle = keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed;
            bool brake = keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed;

            return new DriverInput
            {
                Throttle = throttle ? 1f : 0f,
                Brake = brake ? 1f : 0f,
                Steer = steer,
                Handbrake = DriftHeld,
                Boost = keyboard.leftShiftKey.isPressed
            };
        }
    }
}
