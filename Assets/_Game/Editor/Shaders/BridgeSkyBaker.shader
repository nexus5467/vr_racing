// 仅供 Editor 离线烘焙 BridgeSky 静态全景 HDR 贴图（4096x2048 EXR）使用。
// 放在 Assets/_Game/Editor/Shaders/ 下，不进入运行时 Player 构建，不影响运行期 Skybox 渲染。
Shader "Hidden/VRRacing/BridgeSkyBaker"
{
    Properties
    {
        _Blend ("Blend", Range(0, 1)) = 1
        _FogColor ("Fog", Color) = (0.660, 0.710, 0.720, 1)
        _ZenithColor ("Zenith Blue", Color) = (0.290, 0.525, 0.784, 1)
        _HorizonColor ("Horizon", Color) = (0.784, 0.847, 0.910, 1)
        _HorizonWarm ("Horizon Warm Shift", Color) = (1.0, 0.86, 0.68, 1)
        _HorizonWarmAmount ("Horizon Warm Amount", Range(0, 1)) = 0.10
        _SunDir ("Sun Direction", Vector) = (0.642396, 0.766044, -0.022433, 0)
        _SunColor ("Sun Color", Color) = (1.0, 0.957, 0.878, 1)
        _SunRadiusDeg ("Sun Angular Radius", Range(0.2, 12)) = 1.5
        _SunEdge ("Sun Edge Softness", Range(0.01, 1.5)) = 0.10
        _SunGlow ("Sun Glow", Range(0, 3)) = 0.55
        _SunGlowRange ("Glow Range", Range(1, 40)) = 16
        _SunGlowPower ("Glow Falloff", Range(2, 800)) = 180
        _SunDiscBoost ("Sun Disc Boost", Range(1, 6)) = 2.2
        _CloudLight ("Cloud Lit Color", Color) = (1.0, 0.988, 0.972, 1)
        _CloudShadow ("Cloud Shadow Color", Color) = (0.690, 0.753, 0.827, 1)
        _CloudCover ("Cloud Cover", Range(0, 1)) = 0.47
        _CloudAmount ("Cloud Opacity", Range(0, 1)) = 1
        _CloudScale ("Cloud Scale", Float) = 0.9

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

        _RingAmount ("Cosmic Ring Mode", Range(0, 1)) = 1
        _RingAzimuth ("Ring Pole Azimuth", Range(0, 360)) = 228
        _RingPolarFromDown ("Ring Pole From Down", Range(5, 175)) = 52
        _RingInnerDeg ("Inner Rim Angle", Range(10, 120)) = 41
        _RingOuterDeg ("Outer Rim Angle", Range(20, 150)) = 67
        _RingRimIntensity ("Main Rim Brightness", Range(0, 4)) = 1.25
        _RingOuterPink ("Outer Pink Halo", Color) = (0.86, 0.14, 0.44, 1)
        _RingInnerBlue ("Inner Gap Blue", Color) = (0.04, 0.17, 0.42, 1)
        _RingCloudIntensity ("Star Cloud Brightness", Range(0, 4)) = 1.22
        _RingPinkIntensity ("Pink Nebula Intensity", Range(0, 4)) = 1.32
        _RingSparkle ("Hero Sparkle Intensity", Range(0, 4)) = 1.15

        _MeteorAmount ("Meteor Intensity", Range(0, 3)) = 0
        _MeteorSpeed ("Meteor Speed", Range(0.2, 3)) = 1.0
        _MeteorLength ("Meteor Tail Length", Range(0.3, 2.5)) = 1.0
        _MeteorColorA ("Meteor Cyan", Color) = (0.42, 0.90, 1.0, 1)
        _MeteorColorB ("Meteor Rose Pink", Color) = (1.0, 0.42, 0.80, 1)
        _MeteorColorC ("Meteor Warm Gold", Color) = (1.0, 0.88, 0.58, 1)
        _MeteorTimeOffset ("Meteor Time Offset", Float) = 0
        _UseBakedSky ("Use Baked Sky", Float) = 0
        [NoScaleOffset] _BakedSkyTex ("Baked Static Sky", 2D) = "black" {}
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off
        ZTest Always

        Pass
        {
            Name "BakeEquirect"
            HLSLPROGRAM
            #pragma editor_sync_compilation
            #pragma vertex vertBake
            #pragma fragment fragBake

            #include "../../Environment/NewTrack/BridgeExt/Shaders/BridgeSkyCommon.hlsl"

            struct BakeAttributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
            };

            struct BakeVaryings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
            };

            BakeVaryings vertBake(BakeAttributes input)
            {
                BakeVaryings o;
                // 直接将 Graphics.Blit 的 0..1 平面四边形映射到裁剪空间 -1..+1，不依赖任何相机/正交矩阵状态
                o.positionCS = float4(input.uv.x * 2.0 - 1.0, input.uv.y * 2.0 - 1.0, 0.0, 1.0);
                o.uv = input.uv;
                return o;
            }

            half4 fragBake(BakeVaryings i) : SV_Target
            {
                // 与 BridgeSky.shader 采样端 (atan2(d.x,d.z)/(2*PI)+0.5, asin(d.y)/PI+0.5) 严格互逆
                float lon = (i.uv.x - 0.5) * 6.283185307;
                float lat = (i.uv.y - 0.5) * 3.141592654;
                float cosLat = cos(lat);
                float3 d = normalize(float3(sin(lon) * cosLat, sin(lat), cos(lon) * cosLat));

                float3 col = evalCosmicRingSky(d);
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
