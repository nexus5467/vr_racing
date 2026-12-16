using UnityEngine;

namespace VRRacing.BridgeExt
{
    /// <summary>
    /// 让 Bridge_Standalone 场景**单独 Play 时也能看**。
    ///
    /// 背景：桥的天空 `_Blend` 和海面 `_Alpha` 静态值都是 0 —— 这是给主场景
    /// `BridgeSceneStreamer` 沿行进距离推的「过渡起点态」，等价于石林雾色。
    /// 单独运行桥场景时没有 streamer，于是天空是一片均匀灰白、海面完全不画，
    /// 看起来像「什么都没渲染出来」。
    ///
    /// 本组件只在**找不到 BridgeSceneStreamer**（即单独运行桥场景）时才接管，
    /// 把两个参数拉满；主场景 Additive 加载桥场景时什么都不做，绝不和 streamer 抢。
    ///
    /// 删掉挂它的 GameObject `BridgeScenePreview` 即完全还原。
    /// </summary>
    [DisallowMultipleComponent]
    public class BridgeStandalonePreview : MonoBehaviour
    {
        [Tooltip("单独运行时天空 _Blend 的目标值（1 = 完整白天蓝天）")]
        [Range(0f, 1f)] public float skyBlend = 1f;

        [Tooltip("单独运行时海面 _Alpha 的目标值（1 = 完全不透明）")]
        [Range(0f, 1f)] public float seaAlpha = 1f;

        [Tooltip("天海交界的地平线色（sRGB，需与 BridgeSky 的地平线一致，否则接缝会有色差线）")]
        public Color horizonColor = new Color(0.784f, 0.847f, 0.910f);   // #C8D8E8

        [Tooltip("海面物体名")]
        public string seaObjectName = "Sea_Surface_Bridge";

        static readonly int ID_BLEND = Shader.PropertyToID("_Blend");
        static readonly int ID_ALPHA = Shader.PropertyToID("_Alpha");
        static readonly int ID_HORIZON = Shader.PropertyToID("_HorizonColor");

        Material _sky;
        Material _sea;
        bool _took;

        void Awake()
        {
            // 主场景在跑 → 氛围归 streamer 管，这里必须完全不碰
            if (FindObjectOfType<BridgeSceneStreamer>() != null)
            {
                enabled = false;
                return;
            }

            _sky = RenderSettings.skybox;
            if (_sky == null || !_sky.HasProperty(ID_BLEND))
            {
                Debug.LogWarning("[BridgeStandalonePreview] 天空盒不是 BridgeSky，跳过。");
                enabled = false;
                return;
            }

            var sea = GameObject.Find(seaObjectName);
            if (sea != null)
            {
                var r = sea.GetComponent<Renderer>();
                if (r != null) _sea = r.sharedMaterial;
            }

            _sky.SetFloat(ID_BLEND, skyBlend);
            if (_sea != null && _sea.HasProperty(ID_ALPHA))
            {
                _sea.SetFloat(ID_ALPHA, seaAlpha);
                if (_sea.HasProperty(ID_HORIZON)) _sea.SetColor(ID_HORIZON, SrgbToLinear(horizonColor));
            }

            _took = true;
            Debug.Log($"[BridgeStandalonePreview] 单独运行桥场景：天空 _Blend={skyBlend} / 海面 _Alpha={seaAlpha}" +
                      (_sea == null ? "（未找到海面材质）" : ""));
        }

        void OnDestroy()
        {
            if (!_took) return;
            // 交还给「待机态」，避免材质资产上残留满值
            if (_sky != null) _sky.SetFloat(ID_BLEND, 0f);
            if (_sea != null) _sea.SetFloat(ID_ALPHA, 0f);
        }

        static Color SrgbToLinear(Color c) =>
            new Color(F(c.r), F(c.g), F(c.b), c.a);

        static float F(float x) =>
            x <= 0.04045f ? x / 12.92f : Mathf.Pow((x + 0.055f) / 1.055f, 2.4f);
    }
}
