using UnityEngine;

namespace VRRacing
{
    /// <summary>
    /// Names of the cockpit mount points authored inside each car prefab.
    /// </summary>
    public static class CockpitMounts
    {
        public const string PlayerTargetName = "Player Target";
        public const string HudMountName = "HUD Mount";
        public const string MirrorMountName = "Mirror Mount";

        public static Transform Find(Transform seat, string name)
        {
            if (seat == null)
                return null;

            Transform mount = seat.Find(name);
            if (mount != null)
                return mount;

            foreach (Transform child in seat.GetComponentsInChildren<Transform>(true))
            {
                if (child.name == name)
                    return child;
            }

            Debug.LogWarning($"[CockpitMounts] '{name}' not found under {seat.name}");
            return null;
        }
    }
}
