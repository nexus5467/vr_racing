using UnityEngine;

namespace VRRacing
{
    /// <summary>
    /// Draws a scene-view marker for a mount point authored inside the car, so the driver eye,
    /// HUD and mirror positions are visible without entering play mode.
    /// </summary>
    public class MountPointGizmo : MonoBehaviour
    {
        [SerializeField] Color color = new Color(0.2f, 0.9f, 1f);
        [SerializeField] float radius = 0.06f;
        [SerializeField] float forwardLength = 0.35f;

        void OnDrawGizmos()
        {
            Gizmos.color = color;
            Gizmos.DrawWireSphere(transform.position, radius);
            Gizmos.DrawLine(transform.position, transform.position + transform.forward * forwardLength);
            Gizmos.DrawLine(transform.position, transform.position + transform.up * radius * 2f);
            Gizmos.DrawLine(transform.position, transform.position + transform.right * radius * 2f);
        }
    }
}
