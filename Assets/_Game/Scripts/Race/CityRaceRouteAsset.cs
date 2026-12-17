using UnityEngine;

namespace VRRacing
{
    /// <summary>
    /// 离线烘焙的城市段 AI 路径资产（通常保存为 Assets/_Game/Resources/CityRaceRoute.asset）。
    /// 存在时 CityRaceManager 直接 0.1ms 读取，无需启动时遍历 788 个 AirWall 与做 200 次射线检测，
    /// 从而允许将 788 个空气墙安全合并为单一静态碰撞网格。
    /// </summary>
    [CreateAssetMenu(fileName = "CityRaceRoute", menuName = "VR Racing/City Race Route")]
    public class CityRaceRouteAsset : ScriptableObject
    {
        public Vector3[] Points;
        public float[] SpeedLimits;
    }
}
