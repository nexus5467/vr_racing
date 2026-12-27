// 跨海斜拉桥的海面（扁平化 / 油画 2 风格 + 2026-12-15 v2 宇宙星河镜面夜海）
//
// 四条硬约束：
// 1) far clip = 3000 m，远处淡出到与天空地平线一致的颜色，隐藏裁剪线。
// 2) 横向拉丝波纹（沿世界 Z），无圆形波纹；夜海采用连续平滑噪声 + fwidth 抗摩尔纹过滤，
//    绝不出现中远景摩尔干涉纹或 100 m 分段硬接缝。
// 3) 无 planar reflection 额外相机开销，解析式镜像采样宇宙行星环与星云色彩。
// 4) 完整保留 SPSI 单通道实例化立体渲染宏。
Shader "VRRacing/BridgeSea"
{
    Properties
    {
        [Header(Base)]
        _DeepColor ("Deep Water", Color) = (0.020, 0.045, 0.140, 1)
        _NearColor ("Near / Grazing", Color) = (0.035, 0.080, 0.230, 1)
        _HorizonColor ("Horizon (Day)", Color) = (0.0392, 0.1647, 0.6588, 1)
        _Alpha ("Alpha (fade-in)", Range(0, 1)) = 0

        [Header(Horizon Cut)]
        _FadeStart ("Fade Start (m)", Float) = 1500
        _FadeEnd ("Fade End (m)", Float) = 2900

        [Header(Brush Strokes)]
        _StrokeStrength ("Stroke Strength", Range(0, 0.4)) = 0.085
        _StrokePitch ("Stroke Pitch (m)", Range(1, 60)) = 11
        _StrokeSharp ("Stroke Sharpness", Range(0.5, 6)) = 1.8
        _StrokeWobble ("Stroke Wobble", Range(0, 3)) = 1.0
        _StrokeSeg ("Stroke Segment Length (m)", Float) = 100
        _StrokeFadeNear ("Stroke Fade Start (m)", Float) = 600
        _StrokeFadeFar ("Stroke Fade End (m)", Float) = 2100

        [Header(Sun Reflection)]
        _SunDir ("Sun Direction (world)", Vector) = (-0.815, 0.0958, -0.570, 0)
        _SunColor ("Sun Color", Color) = (1.0, 0.2706, 0.0, 1)
        _SunStreak ("Sun Streak Strength", Range(0, 3)) = 0.95
        _SunStreakAngle ("Streak Half Angle (deg)", Range(0.5, 30)) = 6
        _SunStreakMinWidth ("Streak Min Width (m)", Float) = 12
        _SunStreakLength ("Streak Length (m)", Float) = 2600

        [Header(Bridge Reflection)]
        _BridgeRefl ("Bridge Reflection", Range(0, 0.6)) = 0.075

        [Header(Cosmic Galaxy Night Sea)]
        _NightAmount ("Night Galaxy Sea", Range(0, 1)) = 1
        _NightDeepColor ("Night Deep Sea", Color) = (0.005, 0.009, 0.030, 1)
        _NightNearColor ("Night Mid Sea", Color) = (0.012, 0.018, 0.054, 1)
        _NightHorizonColor ("Night Horizon Color", Color) = (0.024, 0.028, 0.068, 1)
        _GalaxyReflStrength ("Galaxy Reflection Strength", Range(0, 2.5)) = 0.78
        _RingReflPink ("Reflected Pink Nebula", Color) = (0.86, 0.13, 0.44, 1)
        _RingReflCyan ("Reflected Cyan Silver", Color) = (0.28, 0.54, 0.96, 1)
        _RingReflWhite ("Reflected Rim Glow", Color) = (0.94, 0.93, 1.0, 1)
        _WaterSparkle ("Wave Starlight Shimmer", Range(0, 2)) = 0.42
        _RingAzimuth ("Ring Pole Azimuth (deg)", Range(0, 360)) = 228
        _RingPolarFromDown ("Ring Pole From Down (deg)", Range(5, 175)) = 52
        _RingInnerDeg ("Inner Rim Angle (deg)", Range(10, 120)) = 41
        _RingOuterDeg ("Outer Rim Angle (deg)", Range(20, 150)) = 67
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent+10"
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "BridgeSeaForward"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            // 单通道实例化立体渲染（OpenXR m_renderMode = SinglePassInstanced）
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _DeepColor;
                half4 _NearColor;
                half4 _HorizonColor;
                half4 _SunColor;
                float4 _SunDir;
                float _Alpha;
                float _FadeStart;
                float _FadeEnd;
                float _StrokeStrength;
                float _StrokePitch;
                float _StrokeSharp;
                float _StrokeWobble;
                float _StrokeSeg;
                float _StrokeFadeNear;
                float _StrokeFadeFar;
                float _SunStreak;
                float _SunStreakAngle;
                float _SunStreakMinWidth;
                float _SunStreakLength;
                float _BridgeRefl;

                float _NightAmount;
                half4 _NightDeepColor;
                half4 _NightNearColor;
                half4 _NightHorizonColor;
                float _GalaxyReflStrength;
                half4 _RingReflPink;
                half4 _RingReflCyan;
                half4 _RingReflWhite;
                float _WaterSparkle;
                float _RingAzimuth;
                float _RingPolarFromDown;
                float _RingInnerDeg;
                float _RingOuterDeg;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                return o;
            }

            float hash21(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p.yx + 34.23);
                return frac(p.x * p.y);
            }

            float vnoise2(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = hash21(i);
                float b = hash21(i + float2(1.0, 0.0));
                float c = hash21(i + float2(0.0, 1.0));
                float d = hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            float fbm3(float2 p)
            {
                float s = 0.0, a = 0.5;
                [unroll] for (int i = 0; i < 3; i++)
                {
                    s += a * vnoise2(p);
                    p = p * 2.08 + float2(11.3, 7.9);
                    a *= 0.5;
                }
                return s;
            }

            // 近似解析采样宇宙行星环天空（用于海面柔和镜像倒影，极轻量）
            float3 sampleCosmicRingReflection(float3 rDir, float swellOffset)
            {
                float az = radians(_RingAzimuth);
                float pol = radians(_RingPolarFromDown);
                float3 P = normalize(float3(sin(az) * sin(pol), -cos(pol), cos(az) * sin(pol)));
                float3 e1 = normalize(cross(float3(0.0, 1.0, 0.0), P) + 1e-5);

                float theta = acos(clamp(dot(rDir, P), -1.0, 1.0));
                float rIn = radians(_RingInnerDeg);
                float rOut = radians(_RingOuterDeg);
                float bandT = (theta - rIn) / max(rOut - rIn, 0.05);
                float along = dot(rDir, e1);
                float upY = saturate(rDir.y);

                // 深邃暗夜星空倒影底
                float3 refl = float3(0.005, 0.008, 0.026);

                // 1) 内环区倒影（偏左深钴蓝 + 柔和冰白环光）
                float innerMask = smoothstep(0.08, -0.05, bandT);
                if (innerMask > 0.001)
                {
                    float u = max(-bandT, 0.0);
                    float bands = 0.30 + 0.35 * pow(0.5 + 0.5 * cos(u * 28.0), 2.5)
                                + 0.50 * exp(-pow((u - 0.08) / 0.05, 2.0));
                    float3 innerCol = lerp(float3(0.024, 0.095, 0.25), float3(0.42, 0.68, 0.94), saturate(bands * 0.62));
                    refl = lerp(refl, innerCol, innerMask * 0.86);
                }

                // 2) 星河主带倒影（银白冰蓝 + 丝绒玫粉星云）
                float inBand = smoothstep(-0.08, 0.10, bandT) * smoothstep(1.08, 0.90, bandT);
                if (inBand > 0.001)
                {
                    float2 cloudUV = float2(along * 2.4, bandT * 3.2 + swellOffset * 0.12);
                    float n1 = fbm3(cloudUV);
                    float n2 = fbm3(cloudUV * 2.1 + float2(5.7, 3.1));

                    float silverMask = smoothstep(0.86, 0.08, bandT) * (0.42 + 0.72 * n1);
                    refl += lerp(_RingReflCyan.rgb, _RingReflWhite.rgb, 0.45 * n2) * silverMask * inBand * 0.54;

                    float pinkZone = smoothstep(0.20, 0.56, bandT) * smoothstep(1.04, 0.66, bandT);
                    float pinkBias = smoothstep(-0.35, 0.42, along + (0.35 - upY) * 0.55);
                    float pinkMask = smoothstep(0.32, 0.72, n1 * 0.62 + n2 * 0.38) * pinkZone * (0.24 + 0.86 * pinkBias);
                    refl += _RingReflPink.rgb * pinkMask * inBand * 0.82;
                }

                // 3) 双主光弧水面丝绒反光带（自然柔化扩散）
                float inRim = exp(-pow(bandT / 0.062, 2.0));
                float dOut = bandT - 1.0;
                float outRim = exp(-pow(dOut / 0.068, 2.0));
                float outPinkHalo = smoothstep(-0.04, 0.06, dOut) * exp(-pow(saturate(dOut) / 0.28, 1.35));

                refl += lerp(_RingReflCyan.rgb, _RingReflWhite.rgb, 0.70) * inRim * 0.62;
                refl += _RingReflWhite.rgb * outRim * 0.78;
                refl += _RingReflPink.rgb * outPinkHalo * 0.58;

                // 4) 外围暗玫紫微晕
                float outerSpace = smoothstep(1.08, 1.48, bandT);
                refl += float3(0.085, 0.014, 0.060) * outerSpace * 0.48;

                return refl;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                float3 p   = i.positionWS;
                float3 cam = _WorldSpaceCameraPos;

                // R14.34. ZWrite is off and the pass uses SrcAlpha. A fully
                // transparent surface contributes nothing. Compute derivatives
                // before the eye-dependent tunnel aperture rejects fragments.
                UNITY_BRANCH if(_Alpha<=0.0)return half4(0,0,0,0);
                // 计算每个屏幕像素在世界海面上的覆盖足迹（米），按波长精确滤除高频摩尔纹
                float footX = length(float2(ddx(p.x), ddy(p.x)));
                float footZ = length(float2(ddx(p.z), ddy(p.z)));
                float foot  = max(footX, footZ);

                // ★ 海底玻璃隧道穿水口像素级精确挖空（OCEAN-v4 22m 宽全景玻璃管在 y=+2m 处严格无水渗入！）
                {
                    float2 crossXZ = float2(-4780.556, -432.364);
                    float2 fwdXZ   = float2(-0.996219, -0.086878);
                    float2 rightXZ = float2(-0.086878,  0.996219);
                    float2 relXZ   = p.xz - crossXZ;
                    float uLon     = dot(relXZ, fwdXZ);
                    float vLat     = abs(dot(relXZ, rightXZ));
                    if (uLon > -26.0 && uLon < 118.0 && vLat < 13.5)
                    {
                        float hAboveRoad = 0.0940 * uLon; // 隧道坡度 -9.40%，u=0 时路面刚好在 y=+2.0m
                        float halfCut = 0.0;
                        if (hAboveRoad <= 0.0)
                        {
                            // 路面与路板刚接触海面段：完整挖空 22m 路宽 + 玻璃外沿
                            halfCut = 11.75;
                        }
                        else if (hAboveRoad < 10.75)
                        {
                            // 精确解析玻璃拱顶椭圆截面宽度，海面严丝合缝贴合玻璃外壁、内部 100% 干燥无水！
                            float nh = hAboveRoad / 10.75;
                            halfCut = 11.75 * sqrt(saturate(1.0 - nh * nh));
                        }
                        if (vLat < halfCut)
                            discard;
                    }
                }

                float2 d2   = p.xz - cam.xz;
                float  dist = max(length(d2), 1.0);
                float  far  = saturate((dist - _FadeStart) / max(_FadeEnd - _FadeStart, 1.0));

                // ---------- 白天海面分支（保留原逻辑，_NightAmount=0 时 100% 还原）----------
                float3 dayCol = lerp(_DeepColor.rgb, _NearColor.rgb, saturate(dist / 1100.0));
                if (_NightAmount < 0.999)
                {
                    float segId  = floor(p.x / max(_StrokeSeg, 1.0));
                    float segJit = frac(sin(segId * 12.9898 + 4.1) * 43758.5453);
                    float zz = p.z
                             + segJit * _StrokePitch * 1.0
                             + sin(p.x * 0.0231 + segId) * 1.6 * _StrokeWobble
                             + sin(p.x * 0.0057) * 2.4 * _StrokeWobble;
                    float phase = zz / max(_StrokePitch, 0.5);
                    float ring  = frac(phase);
                    float stroke = ring - 0.38;
                    stroke = sign(stroke) * pow(abs(stroke), _StrokeSharp);
                    float strokeFade = 1.0 - saturate((dist - _StrokeFadeNear) / max(_StrokeFadeFar - _StrokeFadeNear, 1.0));

                    dayCol *= 1.0 + stroke * _StrokeStrength * strokeFade;

                    float2 sh = normalize(_SunDir.xz);
                    float  along = dot(d2, sh);
                    float2 perpV = d2 - sh * along;
                    float  perp  = length(perpV);
                    float  halfW = dist * tan(radians(_SunStreakAngle)) + _SunStreakMinWidth;
                    float  band  = 1.0 - smoothstep(halfW * 0.78, halfW * 1.04, perp);
                    band *= saturate(along / max(dist * 0.55, 60.0));
                    band *= 1.0 - smoothstep(_SunStreakLength * 0.92, _SunStreakLength, dist);
                    band *= 0.90 + 0.10 * (0.5 + 0.5 * sin(ring * 6.2831 + 0.9));

                    dayCol = lerp(dayCol, _HorizonColor.rgb, far);
                    dayCol = lerp(dayCol, _SunColor.rgb * 1.02, saturate(band * _SunStreak));
                }

                // ---------- 宇宙星河镜面夜海分支（100% 连续无接缝 + fwidth 彻底消摩尔纹）----------
                float3 nightCol = dayCol;
                if (_NightAmount > 0.001)
                {
                    float3 viewDir = normalize(p - cam);

                    // 3 层连续平滑横向涌浪（沿 X 拉伸、沿 Z 起伏，完全连续无 100m 断缝）
                    float tAnim = _Time.y * 0.28;

                    // 大涌浪（波长 ~65 m）：远近皆平滑，负责柔和摆动星河倒影
                    float attenLarge = smoothstep(32.0, 8.0, foot);
                    float swellLarge = 0.0;
                    UNITY_BRANCH if(attenLarge>0.0)swellLarge = (vnoise2(float2(p.x * 0.0055, p.z * 0.018 + tAnim * 0.40)) - 0.5) * 2.0;

                    // 中涌浪（波长 ~24 m）：近中景丝绒波光，远景自动淡出绝不起摩尔纹
                    float attenMid = smoothstep(11.0, 2.5, foot);
                    float swellMid = 0.0;
                    UNITY_BRANCH if(attenMid>0.0)swellMid = (vnoise2(float2(p.x * 0.015 - tAnim * 0.15, p.z * 0.048 - tAnim * 0.65)) - 0.5) * 2.0;

                    // 细波纹（波长 ~9 m）：仅近景细腻水纹，中远景彻底过滤
                    float attenFine = smoothstep(4.2, 0.9, foot);
                    float swellFine = 0.0;
                    UNITY_BRANCH if(attenFine>0.0)swellFine = (vnoise2(float2(p.x * 0.038 + tAnim * 0.25, p.z * 0.115 + tAnim * 1.05)) - 0.5) * 2.0;

                    float waveSlope = swellLarge * 0.022 * attenLarge
                                    + swellMid   * 0.018 * attenMid
                                    + swellFine  * 0.012 * attenFine;

                    // 镜像反射向量：水波沿垂直方向轻轻拉长星河倒影，丝滑梦幻
                    float3 reflDir = normalize(float3(viewDir.x, max(-viewDir.y + waveSlope, 0.006), viewDir.z));
                    float3 skyRefl = sampleCosmicRingReflection(reflDir, swellLarge * attenLarge);

                    // 深邃黑曜石午夜蓝海底色 + 极柔和的丝绒波明暗
                    float3 seaBase = lerp(_NightDeepColor.rgb, _NightNearColor.rgb, saturate(dist / 1400.0));
                    float velvetShade = 1.0 + (swellLarge * 0.10 * attenLarge + swellMid * 0.12 * attenMid);
                    seaBase *= velvetShade;

                    // 物理菲涅尔：近处深邃幽暗，中远镜面映出绚丽星河与粉紫巨环
                    float ndotv = saturate(-viewDir.y);
                    float fresnel = lerp(0.14, 0.86, pow(1.0 - ndotv, 2.6));

                    // 柔和丝绒波光调制（无锯齿、无摩尔纹）
                    float reflWaveMod = 0.88 + 0.18 * swellMid * attenMid + 0.12 * swellFine * attenFine;
                    nightCol = seaBase + skyRefl * fresnel * _GalaxyReflStrength * reflWaveMod;

                    // 细腻的近中景星光碎波（按 fwidth 衰减，远景自然融成平滑银河倒影）
                    UNITY_BRANCH if (_WaterSparkle > 0.001 && attenMid > 0.0)
                    {
                        float reflLum = dot(skyRefl, float3(0.30, 0.50, 0.20));
                        float nSp1 = vnoise2(float2(p.x * 0.026 + tAnim * 0.20, p.z * 0.145 - tAnim * 0.80));
                        float nSp2 = vnoise2(float2(p.x * 0.055 - tAnim * 0.30, p.z * 0.260 + tAnim * 1.15));
                        float glint = pow(saturate(nSp1 * nSp2 * 1.35), 4.2) * attenMid;

                        float3 glintCol = lerp(_RingReflCyan.rgb, _RingReflWhite.rgb, 0.55);
                        glintCol = lerp(glintCol, _RingReflPink.rgb, saturate((skyRefl.r - skyRefl.g) * 1.8));
                        nightCol += glintCol * glint * (0.20 + 2.2 * reflLum) * _WaterSparkle;
                    }

                    // 远处无缝融进夜空地平线（随方位柔和融入星河地平线色调，彻底藏住远裁面）
                    // Skip the second ring evaluation inside the horizon
                    // fade radius, where its contribution is exactly zero.
                    UNITY_BRANCH if(far>0.0)
                    {
                        float3 horizDir = normalize(float3(viewDir.x, 0.012, viewDir.z));
                        float3 horizSkyHint = sampleCosmicRingReflection(horizDir, 0.0);
                        float3 nightHoriz = lerp(_NightHorizonColor.rgb, _NightHorizonColor.rgb + horizSkyHint * 0.28, 0.65);
                        nightCol = lerp(nightCol, nightHoriz, far);
                    }

                    // 温和肩部压缩
                    nightCol = nightCol / (1.0 + nightCol * 0.26) * 1.12;
                }

                float3 col = lerp(dayCol, nightCol, saturate(_NightAmount));
                return half4(col, _Alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
