using UnityEngine;

namespace VRRacing
{
    public enum SteeringRange
    {
        Degrees360 = 360,
        Degrees540 = 540,
        Degrees720 = 720,
        Degrees900 = 900
    }

    public enum TiltTransferLevel
    {
        Soft = 0,
        Standard = 1,
        Strong = 2
    }

    public enum MirrorMode
    {
        Off = 0,
        Mono = 1,
        Stereo = 2
    }

    public enum MirrorClarity
    {
        Low = 0,
        Medium = 1,
        High = 2
    }

    [CreateAssetMenu(fileName = "RacingSettings", menuName = "VR Racing/Racing Settings")]
    public class RacingSettings : ScriptableObject
    {
        [Header("Physics")]
        [SerializeField] float substepSpeedThreshold = 30f;
        [SerializeField] int lowSpeedSubsteps = 24;
        [SerializeField] int highSpeedSubsteps = 6;
        [SerializeField] float fixedTimestep = 0.008333334f;

        [Header("Steering")]
        [Tooltip("Total rotation lock. The wheel is set to this range and the in-car wheel turns half of it at full lock.")]
        [SerializeField] SteeringRange steeringRange = SteeringRange.Degrees360;

        [Header("VR")]
        [SerializeField] bool vrEnabled = true;
        [Tooltip("Soft = 0 (position only), Standard = 0.5, Strong = 1 (full body tilt).")]
        [SerializeField] TiltTransferLevel tiltTransfer = TiltTransferLevel.Standard;

        [Header("Rear view mirror")]
        [SerializeField] MirrorMode mirrorMode = MirrorMode.Stereo;
        [SerializeField] MirrorClarity mirrorClarity = MirrorClarity.Medium;
        [Tooltip("Mirror is treated as center gaze inside this angle; outside it updates at a reduced rate.")]
        [SerializeField] float mirrorCenterAngle = 12f;
        [Tooltip("Seconds between updates while the mirror is only in peripheral vision.")]
        [SerializeField] float mirrorPeripheralInterval = 0.05f;
        [SerializeField] float mirrorIpd = 0.064f;

        [Header("Force feedback")]
        [SerializeField] bool ffbEnabled = true;
        [SerializeField, Range(0f, 1f)] float ffbGain = 0.7f;

        public float SubstepSpeedThreshold => substepSpeedThreshold;
        public int LowSpeedSubsteps => lowSpeedSubsteps;
        public int HighSpeedSubsteps => highSpeedSubsteps;
        public float FixedTimestep => fixedTimestep;
        public SteeringRange SteeringRange => (SteeringRange)SteeringRangeDegrees;
        public float VisualSteerWheelAngle => SteeringRangeDegrees * 0.5f;
        public bool VrEnabled => vrEnabled;
        public TiltTransferLevel TiltTransfer => tiltTransfer;
        public MirrorMode MirrorMode => mirrorMode;
        public MirrorClarity MirrorClarity => mirrorClarity;
        public float MirrorCenterAngle => mirrorCenterAngle;
        public float MirrorPeripheralInterval => mirrorPeripheralInterval;
        public float MirrorIpd => mirrorIpd;
        public bool FfbEnabled => ffbEnabled;
        public float FfbGain => ffbGain;

        public int SteeringRangeDegrees => Desktop.R198Devices.RangeOr((int)steeringRange);
    }
}
