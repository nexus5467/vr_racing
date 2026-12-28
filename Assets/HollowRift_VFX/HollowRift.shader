Shader "Custom/URP/HollowRift"
{
    Properties
    {
        [Header(Clean Purple Core and Outer Ink)]
        _CoreDarkColor ("Core Base Deep Purple", Color) = (0.14, 0.045, 0.30, 1)
        _EdgeDarkColor ("Outer Boiling Ink Black", Color) = (0.025, 0.008, 0.065, 1)
        _NebulaColorA ("Nebula Soft Violet", Color) = (0.34, 0.11, 0.58, 1)
        _NebulaColorB ("Nebula Subtle Magenta", Color) = (0.58, 0.14, 0.62, 1)

        [Header(Refined Broken Iridescent Rim)]
        [HDR] _CyanRimColor ("Ice Cyan-Blue Rim (HDR)", Color) = (0.12, 0.88, 1.35, 1)
        [HDR] _VioletRimColor ("Electric Lavender Rim (HDR)", Color) = (0.65, 0.30, 1.45, 1)
        [HDR] _PinkRimColor ("Accent Magenta Rim (HDR)", Color) = (1.35, 0.16, 0.95, 1)
        _RimWidth ("Rim Hairline Width", Range(0.0015, 0.008)) = 0.0032
        _ChromaticOffset ("Subtle Fringe Dispersion", Range(0.0, 0.008)) = 0.0024
        _RimBreakup ("Dark Gap Breakup", Range(0.0, 1.0)) = 0.72
        _RimFlowSpeed ("Rim Clockwise Flow Speed", Range(0.0, 3.0)) = 0.85
        _RimBrightness ("Rim Brightness", Range(0.3, 2.5)) = 1.15
        _OuterAuraIntensity ("Soft Outer Crescent Aura", Range(0.0, 1.5)) = 0.55

        [Header(Frantic Boiling Silhouette)]
        _Speed ("Boil and Erupt Speed", Range(0.0, 4.0)) = 1.85
        _BoilAmplitude ("Boil Amplitude", Range(0.5, 2.0)) = 1.25
        _SpinSpeed ("Clockwise Spin Speed", Range(-2.0, 2.0)) = 0.55
        _Smoothness ("Liquid Merge Blend", Range(0.004, 0.04)) = 0.014
        _CoreRadius ("Core Radius", Range(0.15, 0.35)) = 0.215

        [Header(Comic Halftone Patches)]
        _HalftoneDensity ("Halftone Density", Range(30.0, 120.0)) = 75.0
        _HalftoneIntensity ("Halftone Intensity", Range(0.0, 2.5)) = 0.0

        [Header(Stars and Calibrated Flake Palette)]
        _ParallaxStrength ("Parallax Depth", Range(0.0, 1.0)) = 0.35
        [HDR] _StarIntensity ("Star Brightness", Range(0.5, 4.0)) = 1.75
        _FlakeVioletColor ("Flake Amethyst Violet", Color) = (0.58, 0.28, 1.0, 1)
        _FlakeBlueColor ("Flake Electric Cobalt", Color) = (0.20, 0.48, 1.0, 1)
        _FlakeCyanColor ("Flake Ice Sky-Blue", Color) = (0.36, 0.84, 1.0, 1)
        _FlakeOrchidColor ("Flake Soft Orchid Pink", Color) = (0.90, 0.42, 0.96, 1)
        [HDR] _FlakeSparkColor ("Flake Ice Spark (HDR)", Color) = (0.90, 1.08, 1.35, 1)
        _OrbIntensity ("Flake Brightness", Range(0.5, 3.0)) = 1.22
        _OrbSize ("Flake Size", Range(0.4, 2.0)) = 1.0

        [Toggle] _EnableBillboard ("Always Face Camera", Float) = 1
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
        }

        HLSLINCLUDE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 parallaxOffset : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _CoreDarkColor;
                float4 _EdgeDarkColor;
                float4 _NebulaColorA;
                float4 _NebulaColorB;
                float4 _CyanRimColor;
                float4 _VioletRimColor;
                float4 _PinkRimColor;
                float _RimWidth;
                float _ChromaticOffset;
                float _RimBreakup;
                float _RimFlowSpeed;
                float _RimBrightness;
                float _OuterAuraIntensity;
                float _Speed;
                float _BoilAmplitude;
                float _SpinSpeed;
                float _Smoothness;
                float _CoreRadius;
                float _HalftoneDensity;
                float _HalftoneIntensity;
                float _ParallaxStrength;
                float _StarIntensity;
                float4 _FlakeVioletColor;
                float4 _FlakeBlueColor;
                float4 _FlakeCyanColor;
                float4 _FlakeOrchidColor;
                float4 _FlakeSparkColor;
                float _OrbIntensity;
                float _OrbSize;
                float _EnableBillboard;
                float4 _R189Window;
            CBUFFER_END
            TEXTURE2D(_R189Field);
            SAMPLER(sampler_R189Field);

            float hash11(float p)
            {
                p = frac(p * 0.1031);
                p *= p + 33.33;
                p *= p + p;
                return frac(p);
            }

            float2 hash22(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973));
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.xx + p3.yz) * p3.zy);
            }

            float2 RotateCW(float2 uv, float angle)
            {
                float s = sin(angle);
                float c = cos(angle);
                return float2(uv.x * c - uv.y * s, uv.x * s + uv.y * c);
            }

            float noise2D(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = dot(hash22(i + float2(0, 0)), float2(0.5, 0.5));
                float b = dot(hash22(i + float2(1, 0)), float2(0.5, 0.5));
                float c = dot(hash22(i + float2(0, 1)), float2(0.5, 0.5));
                float d = dot(hash22(i + float2(1, 1)), float2(0.5, 0.5));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float fbm(float2 p)
            {
                float v = 0.0;
                float a = 0.5;
                float2x2 rot = float2x2(0.8, 0.6, -0.6, 0.8);
                for (int i = 0; i < 4; i++)
                {
                    v += a * noise2D(p);
                    p = mul(rot, p) * 2.05;
                    a *= 0.5;
                }
                return v;
            }

            float smin(float a, float b, float k)
            {
                float h = clamp(0.5 + 0.5 * (b - a) / k, 0.0, 1.0);
                return lerp(b, a, h) - k * h * (1.0 - h);
            }

            // 三层剧烈沸腾轮廓 SDF（保持不变）
            float RiftSDF(float2 p, float t)
            {
                float amp = _BoilAmplitude;
                float angle = atan2(p.y, p.x);

                float wobble = (0.014 * sin(angle * 5.0 + t * 2.6)
                              + 0.011 * cos(angle * 9.0 - t * 3.4)
                              + 0.008 * sin(angle * 15.0 + t * 4.2)) * amp;
                float d = length(p) - (_CoreRadius + wobble);

                for (int i = 0; i < 16; i++)
                {
                    float fi = (float)i;
                    float s1 = hash11(fi * 17.31 + 1.3);
                    float s2 = hash11(fi * 43.17 + 7.9);
                    float dir = (((uint)i & 1u) == 0u) ? 1.0 : -1.0;

                    float ang = s1 * 6.283185 + dir * t * (0.35 + s2 * 0.65);
                    float surge = sin(t * (2.2 + s1 * 2.4) + fi * 2.9);
                    float radialOsc = _CoreRadius * (0.82 + 0.28 * amp * surge);
                    float2 center = float2(cos(ang), sin(ang)) * radialOsc;

                    float radius = (0.020 + 0.026 * (0.5 + 0.5 * sin(t * (2.8 + s2 * 2.5) + fi * 4.3))) * lerp(1.0, amp, 0.55);
                    float blob = length(p - center) - radius;
                    d = smin(d, blob, _Smoothness * 1.15);
                }

                for (int b = 0; b < 24; b++)
                {
                    float fb = (float)b;
                    float sA = hash11(fb * 23.17 + 4.7);
                    float sB = hash11(fb * 57.83 + 2.3);

                    float popSpeed = 0.65 + sA * 0.85;
                    float life = frac(t * popSpeed + sB);
                    float cycle = floor(t * popSpeed + sB);

                    float spawnAng = hash11(fb * 31.1 + cycle * 17.9) * 6.283185;
                    float sizeRand = hash11(fb * 19.7 + cycle * 41.3);
                    float drift = ((((uint)b & 1u) == 0u) ? 1.0 : -1.0) * life * (0.28 + sA * 0.32);
                    float ang = spawnAng + drift;

                    float dist = lerp(_CoreRadius * 0.86, _CoreRadius * (1.10 + 0.14 * amp), pow(life, 0.55));
                    float2 center = float2(cos(ang), sin(ang)) * dist;

                    float popEnv = pow(sin(life * 3.1415926), 0.52);
                    float radius = (0.013 + 0.024 * sizeRand) * popEnv * lerp(1.0, amp, 0.45);

                    float foam = length(p - center) - radius;
                    d = smin(d, foam, _Smoothness * 0.85);
                }

                for (int j = 0; j < 24; j++)
                {
                    float fj = (float)j;
                    float seedA = hash11(fj * 29.71 + 3.1);
                    float seedB = hash11(fj * 61.13 + 5.7);

                    float lifeSpeed = 0.48 + seedA * 0.58;
                    float life = frac(t * lifeSpeed + seedB);
                    float cycleIndex = floor(t * lifeSpeed + seedB);

                    float spawnAng = hash11(fj * 13.7 + cycleIndex * 19.3) * 6.283185;
                    float sizeRand = hash11(fj * 37.3 + cycleIndex * 23.1);
                    float drift = ((((uint)j & 1u) == 0u) ? 1.0 : -1.0) * life * (0.32 + seedA * 0.42);
                    float ang = spawnAng + drift;

                    float maxReach = (0.115 + 0.038 * seedB) * min(amp, 1.35);
                    float dist = lerp(_CoreRadius * 0.78, _CoreRadius + maxReach, pow(life, 0.72));
                    float2 center = float2(cos(ang), sin(ang)) * dist;

                    float sizeEnv = sin(life * 3.1415926);
                    float radius = (0.009 + 0.019 * sizeRand) * pow(sizeEnv, 0.6);

                    float droplet = length(p - center) - radius;
                    d = smin(d, droplet, _Smoothness * 0.72);
                }

                return d;
            }

            float3 StarLayer(float2 uv, float scale, float t, float densityThreshold)
            {
                float2 gv = frac(uv * scale) - 0.5;
                float2 id = floor(uv * scale);
                float2 rnd = hash22(id);

                if (rnd.x < densityThreshold) return 0.0;

                float2 starPos = (rnd - 0.5) * 0.72;
                float dist = length(gv - starPos);
                float twinkle = 0.45 + 0.55 * sin(t * (2.5 + rnd.y * 4.5) + rnd.x * 60.0);

                float outerR = lerp(0.018, 0.055, twinkle);
                float core = smoothstep(outerR, 0.004, dist) * twinkle;
                float halo = exp(-dist * 24.0) * 0.22 * twinkle;

                float3 starCol = float3(1.0, 0.98, 1.0);
                if (rnd.y < 0.34) starCol = float3(0.45, 0.92, 1.0);
                else if (rnd.y < 0.68) starCol = float3(1.0, 0.45, 0.92);

                return starCol * (core + halo);
            }

            // 原版冷调蓝紫五色离心亮片（抗过曝加权混合，保留高饱和通透感）
            float4 CentrifugalFlakes(float2 p)
            {
                float3 colSum = 0.0;
                float wSum = 0.0;
                float alphaAccum = 0.0;

                for (int k = 0; k < 64; k++)
                {
                    float fk = (float)k;
                    float seed1 = hash11(fk * 29.3 + 9.1);
                    float seed2 = hash11(fk * 53.1 + 3.7);

                    float lifeSpeed = 0.24 + seed1 * 0.24;
                    float life = frac(_Time.y * lifeSpeed + seed2);
                    float cycle = floor(_Time.y * lifeSpeed + seed2);

                    float spawnSeed = hash11(fk * 17.9 + cycle * 31.7);
                    float sizeSeed = hash11(fk * 41.3 + cycle * 13.1);
                    float colorSeed = hash11(fk * 67.1 + cycle * 23.9);
                    float hueVar = hash11(fk * 83.7 + cycle * 11.3);
                    float spawnAng = spawnSeed * 6.283185;

                    float ang = spawnAng - life * (2.1 + seed1 * 1.4) * _SpinSpeed;
                    float rStart = _CoreRadius * (0.45 + 0.25 * seed2);
                    float rEnd = _CoreRadius * (1.08 + 0.20 * sizeSeed);
                    float r = lerp(rStart, rEnd, pow(life, 0.82));

                    float2 pos = float2(cos(ang), sin(ang)) * r;
                    float dist = length(p - pos);

                    float popIn = smoothstep(0.0, 0.14, life);
                    float shrinkOut = smoothstep(1.0, 0.18, life);

                    // 冰白微光点体积略小更精致，避免变成白色大圆饼
                    bool isSpark = (colorSeed >= 0.90);
                    float sparkScale = isSpark ? 0.62 : 1.0;
                    float orbRadius = (0.010 + 0.017 * sizeSeed) * _OrbSize * sparkScale * popIn * pow(shrinkOut, 0.65);

                    if (orbRadius < 0.001) continue;

                    // 锐利平涂圆片带极轻微边缘柔化，且保留层次透明度
                    float circleMask = smoothstep(orbRadius * 1.15, orbRadius * 0.42, dist);
                    if (circleMask <= 0.001) continue;

                    float depthOpacity = isSpark ? 1.0 : lerp(0.76, 0.96, sizeSeed);
                    float flakeAlpha = circleMask * depthOpacity;

                    // 按原版比例分配冷调色盘：亮紫 32% / 钴蓝 26% / 冰天蓝 18% / 柔兰花粉 14% / 冰白高光 10%
                    float3 flakeCol;
                    if (colorSeed < 0.32)
                    {
                        flakeCol = lerp(_FlakeVioletColor.rgb, _FlakeBlueColor.rgb, hueVar * 0.25);
                    }
                    else if (colorSeed < 0.58)
                    {
                        flakeCol = lerp(_FlakeBlueColor.rgb, _FlakeCyanColor.rgb, hueVar * 0.28);
                    }
                    else if (colorSeed < 0.76)
                    {
                        flakeCol = lerp(_FlakeCyanColor.rgb, _FlakeBlueColor.rgb, hueVar * 0.22);
                    }
                    else if (colorSeed < 0.90)
                    {
                        flakeCol = lerp(_FlakeOrchidColor.rgb, _FlakeVioletColor.rgb, hueVar * 0.28);
                    }
                    else
                    {
                        flakeCol = _FlakeSparkColor.rgb;
                    }

                    // 越靠近外圈暗泡环带，微微偏向冰天蓝电离感，与外圈描边自然呼应
                    float outerTint = smoothstep(0.45, 0.95, life);
                    if (!isSpark && colorSeed < 0.76)
                    {
                        flakeCol = lerp(flakeCol, _FlakeCyanColor.rgb, outerTint * 0.22);
                    }

                    // 圆片中心极轻微提亮，保留动漫赛璐璐饱满质感
                    float centerPop = smoothstep(orbRadius * 0.85, 0.0, dist);
                    flakeCol *= (0.94 + 0.14 * centerPop);

                    // 加权混合：重叠时平滑融色不爆白，冰白星点权重更高以保持清脆点缀
                    float weight = flakeAlpha * (isSpark ? 1.85 : 1.0);
                    colSum += flakeCol * weight;
                    wSum += weight;
                    alphaAccum = 1.0 - (1.0 - alphaAccum) * (1.0 - flakeAlpha);
                }

                float3 avgCol = colSum / max(wSum, 0.0001);
                return float4(avgCol, saturate(alphaAccum));
            }

            Varyings vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                float3 worldOrigin = TransformObjectToWorld(float3(0, 0, 0));

                if (_EnableBillboard > 0.5)
                {
                    float3 scale = float3(
                        length(unity_ObjectToWorld._m00_m10_m20),
                        length(unity_ObjectToWorld._m01_m11_m21),
                        length(unity_ObjectToWorld._m02_m12_m22)
                    );
                    float3 camRight = UNITY_MATRIX_V[0].xyz;
                    float3 camUp = UNITY_MATRIX_V[1].xyz;
                    float3 worldPos = worldOrigin + camRight * input.positionOS.x * scale.x + camUp * input.positionOS.y * scale.y;
                    output.positionCS = TransformWorldToHClip(worldPos);
                }
                else
                {
                    output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                }

                float3 viewDirWS = normalize(worldOrigin - GetCameraPositionWS());
                float yaw = atan2(viewDirWS.x, viewDirWS.z);
                float pitch = viewDirWS.y;
                output.parallaxOffset = float2(yaw * 0.25, pitch * 0.35) * _ParallaxStrength;

                output.uv = input.uv;
                return output;
            }

            half4 FieldValue(Varyings input)
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 p = input.uv - 0.5;
                float r = length(p);
                float angle = atan2(p.y, p.x);
                float t = _Time.y * _Speed;
                float spinAngle = _Time.y * _SpinSpeed;
                float flowT = _Time.y * _RimFlowSpeed;

                // The smooth union can only lower this upper bound. Deep
                // inside the disc even the ink band is identically zero.
                float upper = r - _CoreRadius + 0.033 * abs(_BoilAmplitude);
                float d = upper;
                [branch] if (upper > -0.043) d = RiftSDF(p, t);
                float insideMask = smoothstep(0.0020, -0.0020, d);

                // 1. 干净均匀的深紫罗兰中心星空 + 最外沿墨黑沸腾泡
                float2 pUV = RotateCW(p + input.parallaxOffset, spinAngle * 0.35);
                float n1 = fbm(pUV * 3.2);
                float n2 = fbm(RotateCW(p + input.parallaxOffset, spinAngle * 0.55) * 5.2 + n1 * 0.6);

                float centerSoftGlow = smoothstep(_CoreRadius * 1.10, 0.0, r);
                float3 nebula = lerp(_CoreDarkColor.rgb, _NebulaColorA.rgb, saturate(0.32 + n1 * 0.42 + centerSoftGlow * 0.28));
                nebula = lerp(nebula, _NebulaColorB.rgb, smoothstep(0.35, 0.85, n2) * 0.28);

                float outerInkBand = smoothstep(-0.042, -0.004, d);
                float3 interior = lerp(nebula, _EdgeDarkColor.rgb, outerInkBand * 0.80);

                // 视差星空
                float2 starUV1 = RotateCW(p + input.parallaxOffset * 0.5, spinAngle * 0.65);
                float2 starUV2 = RotateCW(p + input.parallaxOffset * 1.1, spinAngle * 1.0);
                float2 starUV3 = RotateCW(p + input.parallaxOffset * 1.8, spinAngle * 1.35);

                float3 stars = 0.0;
                stars += StarLayer(starUV1, 16.0, t, 0.58);
                stars += StarLayer(starUV2, 26.0, t, 0.52) * 0.85;
                stars += StarLayer(starUV3, 38.0, t, 0.48) * 0.55;
                interior += stars * _StarIntensity * (1.0 - outerInkBand * 0.45);

                // 原版校准色盘离心亮片（抗过曝融合，色彩饱满不发白）
                float centerClear = smoothstep(_CoreRadius * 0.28, _CoreRadius * 0.52, r);
                float4 flakeData = 0;
                [branch] if (centerClear > 0 && d < 0.002)
                    flakeData = CentrifugalFlakes(p);
                float flakeMask = flakeData.a * centerClear;
                float3 flakeLit = flakeData.rgb * _OrbIntensity;
                interior = lerp(interior, flakeLit, flakeMask * 0.90) + flakeLit * flakeMask * 0.16;

                // All six rim / aura / halftone terms vanish here.
                half4 result = half4(interior, smoothstep(0.495, 0.465, max(abs(p.x),abs(p.y))));
                [branch] if (d > -0.003)
                {
                    // 2. 精修主体描边
                    float2 chromaDir = float2(cos(flowT * 0.45), sin(flowT * 0.45)) * _ChromaticOffset;
                    float dCyan = RiftSDF(p - chromaDir, t);
                    float dPink = RiftSDF(p + chromaDir, t);

                    float2 flowUV = RotateCW(p, flowT * 0.42);
                    float rimNoise = fbm(flowUV * 6.8 + float2(flowT * 0.22, -flowT * 0.16));
                    float fineBreak = fbm(RotateCW(p, -flowT * 0.25) * 11.5);

                    float protrusion = smoothstep(_CoreRadius * 0.88, _CoreRadius * 1.25, r);

                    float sweepMain = 0.5 + 0.5 * sin(angle + flowT * 0.95 + rimNoise * 2.6);
                    float sweepSub  = 0.5 + 0.5 * sin(angle * 2.0 + flowT * 1.35 - 1.2 + fineBreak * 1.8);
                    float energyWave = saturate(sweepMain * 0.68 + sweepSub * 0.42);

                    float breakSignal = energyWave * 0.55 + rimNoise * 0.42 + protrusion * 0.28 - (1.0 - fineBreak) * 0.18;
                    float rimGate = smoothstep(0.46, 0.84, breakSignal);
                    float rimVisibility = lerp(1.0, rimGate, _RimBreakup);

                    float colorFlow = sin(angle * 1.5 + flowT * 0.7 + rimNoise * 3.2);
                    float cyanMix = smoothstep(-0.35, 0.55, colorFlow);
                    float pinkAccent = smoothstep(0.62, 0.95, sin(angle * 2.0 - flowT * 0.85 + fineBreak * 2.8));

                    float3 coolBaseCol = lerp(_VioletRimColor.rgb, _CyanRimColor.rgb, cyanMix);
                    float3 activeRimCol = lerp(coolBaseCol, _PinkRimColor.rgb, pinkAccent * 0.68);

                    float dynamicWidth = _RimWidth * lerp(0.55, 1.22, rimVisibility * (0.5 + 0.5 * protrusion));
                    float mainLine = smoothstep(dynamicWidth, dynamicWidth * 0.10, abs(d)) * smoothstep(-0.0022, 0.0008, d) * rimVisibility;

                    float peakMask = smoothstep(0.76, 0.97, energyWave * (0.65 + 0.55 * protrusion)) * mainLine;
                    float3 peakWhite = float3(0.88, 0.96, 1.15) * peakMask * 0.55;

                    float outsideOnly = smoothstep(-0.001, 0.0025, d);
                    float cyanFringe = smoothstep(_RimWidth * 1.05, 0.0, abs(dCyan)) * outsideOnly * rimVisibility * (0.45 + 0.55 * cyanMix);
                    float pinkFringe = smoothstep(_RimWidth * 1.05, 0.0, abs(dPink)) * outsideOnly * rimVisibility * (0.25 + 0.75 * pinkAccent);

                    float3 rimFinal = activeRimCol * mainLine * 0.95 + peakWhite;
                    rimFinal += _CyanRimColor.rgb * cyanFringe * 0.55;
                    rimFinal += _PinkRimColor.rgb * pinkFringe * 0.45;
                    rimFinal *= _RimBrightness;

                    float auraSweep = 0.5 + 0.5 * sin(angle + flowT * 0.58 + 1.57 + rimNoise * 1.8);
                    float auraGate = smoothstep(0.32, 0.88, auraSweep * 0.75 + protrusion * 0.35);
                    float outerAuraDist = exp(-max(d, 0.0) * 28.0) * smoothstep(-0.002, 0.005, d);
                    float outerAuraMask = outerAuraDist * auraGate * _OuterAuraIntensity;

                    float3 auraCol = lerp(_VioletRimColor.rgb * 0.85, _CyanRimColor.rgb * 0.9, cyanMix);
                    auraCol = lerp(auraCol, _PinkRimColor.rgb * 0.85, pinkAccent * 0.55);

                    // 3. 漫画网点（默认关闭）
                    float halftoneAlpha = 0.0;
                    float3 halftoneCol = 0.0;
                    if (_HalftoneIntensity > 0.001)
                    {
                        float2 rotUV = float2(p.x * 0.707 - p.y * 0.707, p.x * 0.707 + p.y * 0.707);
                        float2 dotGrid = frac(rotUV * _HalftoneDensity) - 0.5;
                        float patchNoise = smoothstep(0.38, 0.72, fbm(p * 6.5 + float2(1.7, -2.3)));
                        float halftoneBand = smoothstep(0.065, 0.004, d) * smoothstep(-0.003, 0.008, d);
                        float dotRadius = 0.36 * halftoneBand * patchNoise;
                        float halftoneDot = smoothstep(dotRadius + 0.06, dotRadius - 0.04, length(dotGrid));
                        halftoneCol = lerp(_VioletRimColor.rgb * 0.65, _CyanRimColor.rgb * 0.65, cyanMix);
                        halftoneAlpha = halftoneDot * halftoneBand * patchNoise * _HalftoneIntensity;
                    }

                    // 4. 最终合成
                    float3 finalCol = interior * insideMask;
                    finalCol += halftoneCol * halftoneAlpha * (1.0 - insideMask * 0.7);
                    finalCol += auraCol * outerAuraMask * (1.0 - insideMask);
                    finalCol += rimFinal;

                    float rimAlpha = saturate(mainLine + cyanFringe * 0.6 + pinkFringe * 0.5);
                    float finalAlpha = saturate(insideMask + rimAlpha + halftoneAlpha * 0.8 + outerAuraMask * 0.68);

                    float quadFade = smoothstep(0.495, 0.465, max(abs(p.x), abs(p.y)));
                    finalAlpha *= quadFade;
                    result = half4(finalCol, finalAlpha);
                }
                return result;
            }

            // Evaluate the original field once in its own coordinates. Hardware
            // stereo, the comfort cover and the distance view retain the direct path.
            Varyings fieldVertex(uint id : SV_VertexID)
            {
                Varyings output = (Varyings)0;
                output.positionCS = GetFullScreenTriangleVertexPosition(id);
                float2 uv = GetFullScreenTriangleTexCoord(id);
                output.uv = uv;
                output.parallaxOffset = _R189Window.xy * _ParallaxStrength;
                return output;
            }

            half4 fieldFragment(Varyings input) : SV_Target
            {
                return FieldValue(input);
            }

            half4 frag(Varyings input) : SV_Target
            {
                [branch] if (_R189Window.w > .5)
                {
                    float2 uv = input.uv;
                    return SAMPLE_TEXTURE2D_LOD(_R189Field, sampler_R189Field, uv, 0);
                }
                return FieldValue(input);
            }
        ENDHLSL

        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            ENDHLSL
        }

        Pass
        {
            Name "R189Field"
            Tags { "LightMode" = "R189Field" }
            Blend Off
            ZWrite Off
            ZTest Always
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex fieldVertex
            #pragma fragment fieldFragment
            ENDHLSL
        }
    }
}
