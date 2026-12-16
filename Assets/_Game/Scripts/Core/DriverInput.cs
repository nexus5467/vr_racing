using UnityEngine;

namespace VRRacing
{
    public struct DriverInput
    {
        public float Throttle;
        public float Brake;
        public float Steer;
        public bool Handbrake;
        public bool Boost;
    }

    public interface IDriverInputSource
    {
        string DisplayName { get; }
        bool IsAvailable { get; }
        DriverInput Read();
    }
}
