using System;
using UnityEngine;

namespace VRRacing
{
    public struct TelemetrySample
    {
        public float SpeedKmh;
        public float Rpm;
        public int Gear;
        public float SteerAngle;
        public float Throttle;
        public float Brake;
        public float MaxSlip;
        public bool Grounded;
        public bool Boost;
    }

    [RequireComponent(typeof(PG.CarController))]
    public class VehicleTelemetry : MonoBehaviour
    {
        PG.CarController car;
        PG.Wheel steeringWheel;
        TelemetrySample sample;

        public event Action<TelemetrySample> Sampled;

        public TelemetrySample Sample => sample;
        public float SpeedKmh => sample.SpeedKmh;
        public float Rpm => sample.Rpm;
        public int Gear => sample.Gear;
        public float MaxSlip => sample.MaxSlip;

        public string GearLabel
        {
            get
            {
                if (sample.Gear < 0)
                    return "R";
                if (sample.Gear == 0)
                    return "N";
                return sample.Gear.ToString();
            }
        }

        void Awake()
        {
            car = GetComponent<PG.CarController>();

            foreach (PG.Wheel wheel in car.Wheels)
            {
                if (wheel != null && wheel.IsSteeringWheel)
                {
                    steeringWheel = wheel;
                    break;
                }
            }
        }

        void FixedUpdate()
        {
            float slip = 0f;
            for (int i = 0; i < car.Wheels.Length; i++)
            {
                PG.Wheel wheel = car.Wheels[i];
                if (wheel != null)
                    slip = Mathf.Max(slip, wheel.CurrentMaxSlip);
            }

            sample = new TelemetrySample
            {
                SpeedKmh = car.CurrentSpeed * 3.6f,
                Rpm = car.EngineRPM,
                Gear = car.CurrentGear,
                SteerAngle = steeringWheel != null ? steeringWheel.WheelCollider.steerAngle : 0f,
                Throttle = car.CurrentAcceleration,
                Brake = car.CurrentBrake,
                MaxSlip = slip,
                Grounded = car.VehicleIsGrounded,
                Boost = car.InBoost
            };

            Sampled?.Invoke(sample);
        }
    }
}
