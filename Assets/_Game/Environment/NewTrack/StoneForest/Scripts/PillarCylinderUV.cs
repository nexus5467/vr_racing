using UnityEngine;

/// <summary>
/// 给石柱写入柱面投影所需的轴心与半径（VRRacing/StonePBR 的 _PillarCenter / _PillarAngle）。
///
/// 为什么需要它：石柱 FBX 的几何是烘焙在世界坐标里的，所有柱子节点都在原点、transform 完全相同，
/// 着色器拿不到"这根柱子的轴在哪"。三平面投影因此在棱柱的斜折面上会混进一路近退化的拉伸投影，
/// 产生 45° 方向的竖直亮线（见 Docs/Handoff_20261127_v2/HANDOFF.md §12.6l）。
/// 柱面投影绕轴连续，能彻底消掉这条线，但必须先知道轴心。
///
/// 由 install_pillar_cyl.cs 批量挂到 StoneForest_Pillars 的 380 个子节点上。
/// </summary>
[ExecuteAlways]
[DisallowMultipleComponent]
public class PillarCylinderUV : MonoBehaviour
{
    [Tooltip("贴图接缝所在的方位角（度）。0 = -X 方向；安装脚本按「背对赛道」逐根写入。")]
    public float seamAngleDeg = 0f;

    static readonly int CenterId = Shader.PropertyToID("_PillarCenter");
    static readonly int AngleId = Shader.PropertyToID("_PillarAngle");

    MaterialPropertyBlock _mpb;
    MeshRenderer _renderer;

    void OnEnable() { Apply(); }

#if UNITY_EDITOR
    void OnValidate() { Apply(); }
#endif

    /// <summary>按当前网格包围盒重新计算轴心并写入 MaterialPropertyBlock。</summary>
    public void Apply()
    {
        if (_renderer == null) _renderer = GetComponent<MeshRenderer>();
        var mf = GetComponent<MeshFilter>();
        if (_renderer == null || mf == null || mf.sharedMesh == null) return;

        Bounds b = mf.sharedMesh.bounds;
        Vector3 c = transform.TransformPoint(b.center);
        Vector3 s = transform.lossyScale;

        // 用水平两向半轴的平均值近似棱柱的外接半径：弧长 u = 角度 × 半径，
        // 这样不同粗细的柱子纹理密度才一致。
        float radius = 0.5f * (b.size.x * Mathf.Abs(s.x) + b.size.z * Mathf.Abs(s.z)) * 0.5f;
        if (radius < 0.05f) return;

        if (_mpb == null) _mpb = new MaterialPropertyBlock();
        _renderer.GetPropertyBlock(_mpb);
        _mpb.SetVector(CenterId, new Vector4(c.x, c.y, c.z, radius));
        _mpb.SetFloat(AngleId, seamAngleDeg * Mathf.Deg2Rad);
        _renderer.SetPropertyBlock(_mpb);
    }
}
