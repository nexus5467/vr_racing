// 跨海斜拉桥的天空（skybox）：白天蓝天 + 程序化白云 / 宇宙行星环星河夜空
//
// 为什么做成 skybox 而不是几何天穹：
//   Desktop Camera 的 far clip 只有 3000 m，桥长 2600 m、主跨 800 m，
//   任何半径够大的天穹都会被裁掉；skybox 在无穷远单独绘制，不受 far clip，
//   地平线也天然是完美的。
//
// 为什么带 _Blend：
//   天空是全局的（RenderSettings.skybox），不能只对桥生效。
//   _Blend = 0 时本 shader 输出「石林雾色」的均匀色，视觉上与浓雾里的石林天空
//   等价；_Blend = 1 时才是完整桥天空。驱动脚本按行进距离把 0 推到 1，
//   配合雾密度同步下降，得到自然过渡，而不是硬切。
//
// 2026-12-15 v3：宇宙行星环 + 璀璨星河粉紫星云夜空（_RingAmount = 1 时生效）。
//   - 针尖级抗锯齿星点（高对比度星等分布，外围深空干净疏朗，带内细密如碎钻）
//   - 修长锐利的双主光弧（外弧内锐外柔 + 丝滑玫粉薄晕，内弧利落白青粉边）
//   - 下方清澈深钴蓝天隙 + 利落同心细冰环
//   - 柔密银河云絮 + 浓郁丝绒玫粉星云 + 干净地平线收口
Shader "VRRacing/BridgeSky"
{
    Properties
    {
        [HideInInspector] _Dive173 ("Underwater depth (-1 above)",Float) = -1
        [HideInInspector] _ShallowTop ("MidSea Starlit Top", Color) = (0.095, 0.195, 0.365, 1)
        [HideInInspector] _ShallowMid ("MidSea Mid Water (matches Fog)", Color) = (0.045, 0.105, 0.215, 1)
        [HideInInspector] _ShallowBottom ("MidSea Deep Floor", Color) = (0.018, 0.045, 0.105, 1)
        [HideInInspector] _DeepTop ("Abyss Top", Color) = (0.022, 0.048, 0.108, 1)
        [HideInInspector] _DeepMid ("Abyss Mid Water (matches Fog)", Color) = (0.012, 0.026, 0.062, 1)
        [HideInInspector] _DeepBottom ("Abyss Floor", Color) = (0.005, 0.010, 0.025, 1)
        [HideInInspector] _SunGlowColor ("Underwater Starlight Window Color", Color) = (0.48, 0.64, 0.92, 1)
        [HideInInspector] _CosmicRimTint ("Subtle Cosmic Violet Edge Tint", Color) = (0.45, 0.19, 0.38, 1)
        [HideInInspector] _SunGlowStrength ("Underwater Starlight Window Strength", Range(0, 2.5)) = 0.65
        [HideInInspector] _RayStrength ("Volumetric Light Curtain Strength", Range(0, 1.5)) = 0.24
        [HideInInspector] _StartMap ("Approach cubemap", Cube) = "black" {}
        [HideInInspector] _StartTint ("Approach color", Color) = (1,1,1,1)
        [HideInInspector] _StartGain ("Approach intensity", Float) = 0
        _Blend ("Blend  0 Fog Cold  1 Bridge Sky", Range(0, 1)) = 0

        [Header(Stone Forest Side)]
        _FogColor ("Fog (cold grey-cyan)", Color) = (0.660, 0.710, 0.720, 1)

        [Header(Day Sky)]
        _ZenithColor ("Zenith Blue", Color) = (0.290, 0.525, 0.784, 1)
        _HorizonColor ("Horizon (pale)", Color) = (0.784, 0.847, 0.910, 1)
        _HorizonWarm ("Horizon Warm Shift", Color) = (1.0, 0.86, 0.68, 1)
        _HorizonWarmAmount ("Horizon Warm Amount", Range(0, 1)) = 0.10

        [Header(Sun)]
        _SunDir ("Sun Direction (world)", Vector) = (0.642396, 0.766044, -0.022433, 0)
        _SunColor ("Sun Color", Color) = (1.0, 0.957, 0.878, 1)
        _SunRadiusDeg ("Sun Angular Radius (deg)", Range(0.2, 12)) = 1.5
        _SunEdge ("Sun Edge Softness (deg)", Range(0.01, 1.5)) = 0.10
        _SunGlow ("Sun Glow", Range(0, 3)) = 0.55
        _SunGlowRange ("Glow Range (deg)", Range(1, 40)) = 16
        _SunGlowPower ("Glow Falloff", Range(2, 800)) = 180
        _SunDiscBoost ("Sun Disc Boost", Range(1, 6)) = 2.2

        [Header(Clouds)]
        _CloudLight ("Cloud Lit Color", Color) = (1.0, 0.988, 0.972, 1)
        _CloudShadow ("Cloud Shadow Color", Color) = (0.690, 0.753, 0.827, 1)
        _CloudCover ("Cloud Cover", Range(0, 1)) = 0.47
        _CloudAmount ("Cloud Opacity", Range(0, 1)) = 1
        _CloudScale ("Cloud Scale", Float) = 0.9

        [Header(Milky Way Night)]
        _NightAmount ("Night Amount", Range(0, 1)) = 1
        _NightZenith ("Zenith", Color) = (0.007, 0.005, 0.020, 1)
        _NightMid ("Mid Sky", Color) = (0.018, 0.028, 0.085, 1)
        _NightHorizon ("Horizon Glow", Color) = (0.48, 0.34, 0.42, 1)
        _GalaxyCore ("Galaxy Core Glow", Color) = (0.96, 0.97, 1.0, 1)
        _GalaxyBlue ("Galaxy Blue", Color) = (0.24, 0.50, 0.96, 1)
        _GalaxyPink ("Galaxy Pink", Color) = (0.96, 0.10, 0.44, 1)
        _GalaxyDust ("Dust Lane", Color) = (0.005, 0.007, 0.022, 1)
        _GalaxyWidth ("Band Width", Range(0.05, 0.8)) = 0.30
        _GalaxyTiltX ("Band Tilt X", Range(-90, 90)) = 25
        _GalaxyTiltY ("Band Tilt Y", Range(-180, 180)) = 35
        _StarBrightness ("Star Brightness", Range(0, 4)) = 1.35

        [Header(Cosmic Ring Sky)]
        _RingAmount ("Cosmic Ring Mode", Range(0, 1)) = 1
        _RingAzimuth ("Ring Pole Azimuth (deg)", Range(0, 360)) = 228
        _RingPolarFromDown ("Ring Pole From Down (deg)", Range(5, 175)) = 52
        _RingInnerDeg ("Inner Rim Angle (deg)", Range(10, 120)) = 41
        _RingOuterDeg ("Outer Rim Angle (deg)", Range(20, 150)) = 67
        _RingRimIntensity ("Main Rim Brightness", Range(0, 4)) = 1.25
        _RingOuterPink ("Outer Pink Halo", Color) = (0.86, 0.14, 0.44, 1)
        _RingInnerBlue ("Inner Gap Blue", Color) = (0.04, 0.17, 0.42, 1)
        _RingCloudIntensity ("Star Cloud Brightness", Range(0, 4)) = 1.22
        _RingPinkIntensity ("Pink Nebula Intensity", Range(0, 4)) = 1.32
        _RingSparkle ("Hero Sparkle Intensity", Range(0, 4)) = 1.15

        [Header(Looping Meteors)]
        _MeteorAmount ("Meteor Intensity", Range(0, 3)) = 1.35
        _MeteorSpeed ("Meteor Speed", Range(0.2, 3)) = 1.0
        _MeteorLength ("Meteor Tail Length", Range(0.3, 2.5)) = 1.0
        _MeteorColorA ("Meteor Cyan", Color) = (0.42, 0.90, 1.0, 1)
        _MeteorColorB ("Meteor Rose Pink", Color) = (1.0, 0.42, 0.80, 1)
        _MeteorColorC ("Meteor Warm Gold", Color) = (1.0, 0.88, 0.58, 1)
        _MeteorTimeOffset ("Meteor Time Offset", Float) = 0

        [Header(PCVR Baked Sky Fast Path)]
        [Toggle(_USE_BAKED_SKY_CUBEMAP)] _UseBakedSky ("Use Baked Static Sky Texture", Float) = 0
        [NoScaleOffset] _BakedSkyTex ("Baked Static Cosmic Sky (HDR LatLong)", 2D) = "black" {}
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Background"
            "RenderType" = "Background"
            "PreviewType" = "Skybox"
            "RenderPipeline" = "UniversalPipeline"
        }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            // 单通道实例化立体渲染（OpenXR m_renderMode = SinglePassInstanced）
            // 缺这三个宏时右眼拿不到 per-eye 的 VP 矩阵，右眼天空会变成 clear color。
            #pragma multi_compile_instancing
            #pragma shader_feature_local _USE_BAKED_SKY_CUBEMAP

            #include "BridgeSkyCommon.hlsl"
            #include "Assets/_Game/Environment/OceanTunnel/Shaders/R173Submerged.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/EntityLighting.hlsl"
            TEXTURECUBE(_StartMap);
            SAMPLER(sampler_StartMap);
            half4 _StartMap_HDR, _StartTint;
            float _StartGain;

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 dir : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.dir = normalize(input.positionOS.xyz);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                UNITY_BRANCH if(_Dive173>=0.0)return Submerged173(normalize(i.dir),_Dive173);

                // 石林段 _Blend=0 时跳过全部星空/行星环/流星计算，避免浪费 VR 片元算力
                UNITY_BRANCH if (_StartGain > 0.0 && _Blend <= 0.001)
                {
                    half4 day = SAMPLE_TEXTURECUBE(_StartMap, sampler_StartMap, i.dir);
                    half3 c = DecodeHDREnvironment(day, _StartMap_HDR);
                    #if defined(UNITY_COLORSPACE_GAMMA)
                    const half multiplier=2.0h;
                    #else
                    const half multiplier=4.5947938h;
                    #endif
                    return half4(c * _StartTint.rgb * multiplier * _StartGain, 1);
                }
                if (_Blend <= 0.001)
                    return half4(_FogColor.rgb, 1.0);

                float3 d = normalize(i.dir);
                float  y = d.y;

                // PCVR 烘焙天空盒快路径：1 次经纬全景贴图采样 + 实时流星，节省 >95% 天空盒片元算力
                #if defined(_USE_BAKED_SKY_CUBEMAP)
                if (_NightAmount >= 0.999)
                {
                    float2 bUV = float2(
                        atan2(d.x, d.z) * 0.15915494 + 0.5,
                        asin(clamp(d.y, -1.0, 1.0)) * 0.31830989 + 0.5);
                    float3 bakedNight = SAMPLE_TEXTURE2D_LOD(_BakedSkyTex, sampler_BakedSkyTex, bUV, 0).rgb;
                    if (_MeteorAmount > 0.001)
                    {
                        float3 meteors = evalLoopingMeteors(d, saturate(y));
                        bakedNight += softFilmicShoulder(max(meteors, 0.0));
                    }
                    float3 colBaked = lerp(_FogColor.rgb, bakedNight, saturate(_Blend));
                    return half4(colBaked, 1.0);
                }
                #endif

                float3 bridgeSky = float3(0.0, 0.0, 0.0);

                // ---------- 白天天空底色 / 云 / 地平线暖带（仅非纯夜空时计算） ----------
                if (_NightAmount < 0.999)
                {
                    float t = saturate(y);
                    bridgeSky = lerp(_HorizonColor.rgb, _ZenithColor.rgb, pow(t, 0.55));

                    float3 sdir = normalize(_SunDir.xyz);
                    float  sd   = dot(d, sdir);

                    if (_CloudAmount > 0.001)
                    {
                        float2 cuv = d.xz / max(y, 0.02) * _CloudScale;
                        float  base = fbm4(cuv * 0.55 + float2(3.1, 1.7));
                        float  det  = fbm4(cuv * 2.30 - float2(9.4, 4.2));
                        float  n    = base * 0.70 + det * 0.30;

                        float cover = smoothstep(_CloudCover, _CloudCover + 0.20, n);
                        cover *= smoothstep(0.035, 0.22, y);

                        float3 dFlat = normalize(float3(d.x, 0.0, d.z) + 1e-5);
                        float3 sFlat = normalize(float3(sdir.x, 0.0, sdir.z) + 1e-5);
                        float  lit   = saturate(dot(dFlat, sFlat) * 0.5 + 0.5);
                        float  shade = (0.55 + 0.50 * saturate(det)) * (0.94 + 0.12 * lit);
                        float3 cloudCol = lerp(_CloudShadow.rgb, _CloudLight.rgb, saturate(shade));

                        bridgeSky = lerp(bridgeSky, cloudCol, cover * _CloudAmount);
                    }

                    float2 dh = d.xz; float2 sh = sdir.xz;
                    float hl = length(dh) * length(sh);
                    float az = hl > 1e-5 ? saturate(dot(dh, sh) / hl) : 0.0;
                    float horizonBand = pow(1.0 - saturate(y / 0.05), 3.5);
                    float warm = pow(az, 18.0) * horizonBand * _HorizonWarmAmount;
                    bridgeSky = lerp(bridgeSky, _HorizonWarm.rgb, warm);

                    float glowCos = cos(radians(_SunGlowRange));
                    float g = saturate((sd - glowCos) / max(1.0 - glowCos, 1e-5));
                    float halo = pow(g, 2.0) * 0.42 * _SunGlow;
                    float core = pow(g, 14.0) * 1.00 * _SunGlow;
                    bridgeSky = lerp(bridgeSky, float3(1.0, 0.877, 0.735), saturate(halo));
                    bridgeSky = lerp(bridgeSky, _SunColor.rgb, saturate(core));

                    float sunAng = acos(clamp(sd, -1.0, 1.0));
                    float sunRad = radians(_SunRadiusDeg);
                    float sunEdge = radians(_SunEdge);
                    float disc = 1.0 - smoothstep(sunRad - sunEdge, sunRad + sunEdge, sunAng);
                    bridgeSky = lerp(bridgeSky, _SunColor.rgb * _SunDiscBoost, disc);
                }

                // ---------- 夜空（行星环星河模式 / 旧银河模式）----------
                if (_NightAmount > 0.001)
                {
                    float3 night = float3(0.0, 0.0, 0.0);

                    if (_RingAmount > 0.999)
                    {
                        night = evalCosmicRingSky(d);
                    }
                    else
                    {
                        float vy = saturate(d.y);
                        float3 legacy = lerp(_NightHorizon.rgb, _NightMid.rgb, smoothstep(0.0, 0.30, vy));
                        legacy = lerp(legacy, _NightZenith.rgb, smoothstep(0.22, 0.85, vy));

                        float tx = radians(_GalaxyTiltX);
                        float ty = radians(_GalaxyTiltY);
                        float3 galN = normalize(float3(sin(ty) * cos(tx), sin(tx), cos(ty) * cos(tx)));
                        float3 galT = normalize(cross(galN, float3(0, 1, 0) + 1e-4));
                        float along = dot(d, galT);
                        float bandDist = abs(dot(d, galN));
                        float weave = (fbm4(float2(along * 2.0, along * 1.3) + 7.1) - 0.5) * 0.10;
                        float w = _GalaxyWidth * (1.0 + weave);
                        float band = exp(-pow(bandDist / w, 2.0));
                        float centerGlow = exp(-pow(along / 0.78, 2.0));
                        float neb = fbm4(float2(along * 3.2, bandDist * 8.0) + 4.7);
                        float neb2 = fbm4(float2(along * 6.5, bandDist * 14.0) - 2.3);
                        float pinkBlotch = smoothstep(0.49, 0.76, neb * 0.65 + neb2 * 0.35);
                        float3 gcol = lerp(_GalaxyBlue.rgb, _GalaxyPink.rgb, pinkBlotch);
                        float dustLane = smoothstep(0.52, 0.78, neb2);
                        gcol = lerp(gcol, _GalaxyDust.rgb, dustLane * 0.5);
                        float gBright = band * (0.25 + 0.75 * centerGlow) * (0.6 + 0.55 * neb);
                        legacy += gcol * gBright * 1.25;

                        night = _RingAmount > 0.001
                            ? lerp(legacy, evalCosmicRingSky(d), saturate(_RingAmount))
                            : legacy;
                    }

                    bridgeSky = lerp(bridgeSky, night, saturate(_NightAmount));
                }

                // ---------- 石林侧：浓雾 -> 一片均匀的冷灰青 ----------
                float3 fogSky = _FogColor.rgb;
                float3 col = lerp(fogSky, bridgeSky, saturate(_Blend));
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
