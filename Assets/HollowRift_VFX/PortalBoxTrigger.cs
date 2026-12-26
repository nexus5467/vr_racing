using UnityEngine;

/// <summary>
/// 传送门触发盒：用"门框"式的包围盒代替纯球形距离判定。
/// 纯距离判定只有 3.5 m 半径，在 22 m 宽的路面上贴边行驶会漏触发，
/// 于是改成以门为原点、按门的朝向定义的盒子：横向 <see cref="halfWidth"/>、
/// 前后 <see cref="halfDepth"/>、竖直 <see cref="halfHeight"/>。
/// 盒内一旦有玩家车就调用 HollowRiftTeleportVR.TriggerTeleport()。
/// </summary>
[DisallowMultipleComponent]
public class PortalBoxTrigger : MonoBehaviour
{
    [Tooltip("留空则自动取同一物体上的 HollowRiftTeleportVR")]
    public HollowRiftTeleportVR rift;

    [Tooltip("留空则自动寻找名为 Player Car 的对象")]
    public Transform playerTransform;

    [Header("触发盒（以门自身朝向为准，单位米）")]
    [Tooltip("横向半宽，覆盖整条路面")]
    public float halfWidth = 13f;
    [Tooltip("门面前后各多少米内算进入")]
    public float halfDepth = 3.5f;
    [Tooltip("竖直半高，以门中心为原点")]
    public float halfHeight = 8f;

    [Tooltip("相对门原点的偏移（一般不用改）")]
    public Vector3 centerOffset = Vector3.zero;

    [Tooltip("冷却，防止同一帧/连续帧重复触发")]
    public float cooldown = 2f;

    private float _lastFire = -999f;
    private Transform _previousPlayer;
    private Vector3 _previousPoint;

    private void Awake()
    {
        if (rift == null) rift = GetComponent<HollowRiftTeleportVR>();
    }

    private void OnEnable()
    {
        VRRacing.PlayerVehicleSwitcher.PlayerVehicleChanged += OnPlayerVehicleChanged;
    }

    private void OnDisable()
    {
        _previousPlayer = null;
        VRRacing.PlayerVehicleSwitcher.PlayerVehicleChanged -= OnPlayerVehicleChanged;
    }

    private void OnPlayerVehicleChanged(PG.CarController car)
    {
        if (car != null) playerTransform = car.transform;
    }

    private void Update()
    {
        if (rift == null) return;

        if (playerTransform == null)
        {
            var car = GameObject.Find("Player Car");
            if (car == null) return;
            playerTransform = car.transform;
        }

        // 用点乘而不是 InverseTransformPoint：门在传送时会缩放，缩放会污染局部坐标
        Vector3 center = transform.position + transform.rotation * centerOffset;
        Vector3 d = playerTransform.position - center;
        float lx = Mathf.Abs(Vector3.Dot(d, transform.right));
        float ly = Mathf.Abs(Vector3.Dot(d, transform.up));
        float lz = Mathf.Abs(Vector3.Dot(d, transform.forward));

        bool inside = lx <= halfWidth && ly <= halfHeight && lz <= halfDepth;
        if (rift.preserveRoadSpeed || rift.CityGate)
        {
            // A skipped render frame can carry the whole vehicle past the 7 m trigger.
            // Intersect the segment with the gate plane. Ignore switches and respawns.
            Vector3 point = new Vector3(Vector3.Dot(d, transform.right),
                Vector3.Dot(d, transform.up), Vector3.Dot(d, transform.forward));
            if (!inside && _previousPlayer == playerTransform && point.z * _previousPoint.z < 0f &&
                (point - _previousPoint).magnitude <= 2f + 150f * Time.deltaTime)
            {
                float t = _previousPoint.z / (_previousPoint.z - point.z);
                Vector3 crossing = Vector3.Lerp(_previousPoint, point, t);
                inside = Mathf.Abs(crossing.x) <= halfWidth && Mathf.Abs(crossing.y) <= halfHeight;
            }
            _previousPoint = point;
            _previousPlayer = playerTransform;
        }
        if (!inside) return;
        if (Time.time - _lastFire < cooldown) return;

        _lastFire = Time.time;
        rift.TriggerTeleport();
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.matrix = Matrix4x4.TRS(transform.position + transform.rotation * centerOffset,
            transform.rotation, Vector3.one);
        Gizmos.color = new Color(0.2f, 0.9f, 1f, 0.35f);
        Gizmos.DrawWireCube(Vector3.zero, new Vector3(halfWidth * 2f, halfHeight * 2f, halfDepth * 2f));
    }
}
