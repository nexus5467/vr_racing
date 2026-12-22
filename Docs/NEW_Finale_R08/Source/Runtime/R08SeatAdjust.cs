using UnityEngine;
using UnityEngine.InputSystem;

namespace VRRacing.Finale
{
    // Move only the authored eye target. Recentring and tracked head motion stay in VrCockpitRig.
    public sealed class R08SeatAdjust : MonoBehaviour
    {
        Vector3 home;
        int rise, reach;

        void Awake() { home = transform.localPosition; }

        void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return;
            int y = (keyboard.pageUpKey.wasPressedThisFrame ? 1 : 0) - (keyboard.pageDownKey.wasPressedThisFrame ? 1 : 0);
            int z = (keyboard.homeKey.wasPressedThisFrame ? 1 : 0) - (keyboard.endKey.wasPressedThisFrame ? 1 : 0);
            if (keyboard.backspaceKey.wasPressedThisFrame)
                rise = reach = 0;
            else if (y != 0 || z != 0)
            {
                rise = Mathf.Clamp(rise + y, -5, 5);
                reach = Mathf.Clamp(reach + z, -7, 5);
            }
            else return;
            transform.localPosition = home + new Vector3(0f, rise * .01f, reach * .01f);
        }
    }
}
