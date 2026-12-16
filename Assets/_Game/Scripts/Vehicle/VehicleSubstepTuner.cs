using UnityEngine;

namespace VRRacing
{
    [RequireComponent(typeof(PG.CarController))]
    public class VehicleSubstepTuner : MonoBehaviour
    {
        [SerializeField] RacingSettings settings;

        [Header("WheelCollider.ConfigureVehicleSubsteps")]
        [SerializeField] float speedThreshold = 30f;
        [SerializeField] int substepsBelowThreshold = 24;
        [SerializeField] int substepsAboveThreshold = 6;

        PG.CarController car;

        public float SpeedThreshold => speedThreshold;
        public int SubstepsBelowThreshold => substepsBelowThreshold;
        public int SubstepsAboveThreshold => substepsAboveThreshold;
        public RacingSettings Settings
        {
            get => settings;
            set => settings = value;
        }

        void Awake()
        {
            car = GetComponent<PG.CarController>();

            if (settings != null)
            {
                speedThreshold = settings.SubstepSpeedThreshold;
                substepsBelowThreshold = settings.LowSpeedSubsteps;
                substepsAboveThreshold = settings.HighSpeedSubsteps;
                Time.fixedDeltaTime = settings.FixedTimestep;
            }
        }

        void Start()
        {
            Apply();
        }

        public void Apply()
        {
            if (car == null)
                car = GetComponent<PG.CarController>();

            foreach (PG.Wheel wheel in car.Wheels)
            {
                if (wheel != null && wheel.WheelCollider != null)
                {
                    wheel.WheelCollider.ConfigureVehicleSubsteps(
                        speedThreshold, substepsBelowThreshold, substepsAboveThreshold);
                }
            }
        }
    }
}
