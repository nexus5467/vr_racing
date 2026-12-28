Shader "Custom/URP/HollowTeleportVR"
{
    Properties
    {
        _Progress ("Transition Progress", Range(0, 1)) = 0.0
        _ComfortPass ("Seated transition", Float) = 0
        _Blackout ("Blackout Fade", Range(0, 1)) = 0.0

        [Header(Matched Rift Starry Purple Interior)]
        _CoreDarkColor ("Core Base Deep Purple", Color) = (0.14, 0.045, 0.30, 1)
        _EdgeDarkColor ("Outer Ink Rim", Color) = (0.025, 0.008, 0.065, 1)
        _NebulaColorA ("Nebula Soft Violet", Color) = (0.38, 0.12, 0.65, 1)
        _NebulaColorB ("Nebula Subtle Magenta", Color) = (0.65, 0.15, 0.68, 1)
        [HDR] _StarIntensity ("Star Brightness", Range(0.5, 4.0)) = 2.0

        [Header(Neon Rim and Inward Rush)]
        [HDR] _CyanRim ("Neon Cyan Rim (HDR)", Color) = (0.18, 1.45, 2.2, 1)
        [HDR] _PinkRim ("Neon Pink Rim (HDR)", Color) = (2.0, 0.25, 1.55, 1)
        [HDR] _VioletRim ("Neon Violet Rim (HDR)", Color) = (0.72, 0.30, 2.0, 1)
        [HDR] _RushGlow ("Inward Blue-Violet Glow", Color) = (0.35, 0.65, 1.45, 1)
        _Intensity ("Effect Intensity", Range(0.5, 2.0)) = 1.05
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Overlay+100"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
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
                float4 screenPos : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            CBUFFER_START(UnityPerMaterial)
                float _Progress;
                float _Blackout;
                float _ComfortPass;
                float4 _CoreDarkColor;
                float4 _EdgeDarkColor;
                float4 _NebulaColorA;
                float4 _NebulaColorB;
                float _StarIntensity;
                float4 _CyanRim;
                float4 _PinkRim;
                float4 _VioletRim;
                float4 _RushGlow;
                float _Intensity;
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

            float hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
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

            float sdOrientedBox(float2 p, float2 center, float2 halfSize, float angle)
            {
                float2 q = RotateCW(p - center, angle);
                float2 d = abs(q) - halfSize;
                return length(max(d, 0.0)) + min(max(d.x, d.y), 0.0);
            }

            float sdTriangle(float2 p, float2 p0, float2 p1, float2 p2)
            {
                float2 e0 = p1 - p0, e1 = p2 - p1, e2 = p0 - p2;
                float2 v0 = p - p0,  v1 = p - p1,  v2 = p - p2;
                float2 pq0 = v0 - e0 * clamp(dot(v0, e0) / dot(e0, e0), 0.0, 1.0);
                float2 pq1 = v1 - e1 * clamp(dot(v1, e1) / dot(e1, e1), 0.0, 1.0);
                float2 pq2 = v2 - e2 * clamp(dot(v2, e2) / dot(e2, e2), 0.0, 1.0);
                float s = sign(e0.x * e2.y - e0.y * e2.x);
                float2 d = min(min(
                    float2(dot(pq0, pq0), s * (v0.x * e0.y - v0.y * e0.x)),
                    float2(dot(pq1, pq1), s * (v1.x * e1.y - v1.y * e1.x))),
                    float2(dot(pq2, pq2), s * (v2.x * e2.y - v2.y * e2.x)));
                return -sqrt(d.x) * sign(d.y);
            }

            float3 StarLayer(float2 uv, float scale, float t, float densityThreshold)
            {
                float2 gv = frac(uv * scale) - 0.5;
                float2 id = floor(uv * scale);
                float2 rnd = hash22(id);

                if (rnd.x < densityThreshold) return 0.0;

                float2 starPos = (rnd - 0.5) * 0.72;
                float dist = length(gv - starPos);
                float twinkle = 0.45 + 0.55 * sin(t * (4.5 + rnd.y * 6.5) + rnd.x * 60.0);

                float outerR = lerp(0.020, 0.062, twinkle);
                float core = smoothstep(outerR, 0.004, dist) * twinkle;
                float halo = exp(-dist * 22.0) * 0.28 * twinkle;

                float3 starCol = float3(1.0, 0.98, 1.0);
                if (rnd.y < 0.34) starCol = float3(0.45, 0.92, 1.0);
                else if (rnd.y < 0.68) starCol = float3(1.0, 0.45, 0.92);

                return starCol * (core + halo);
            }

            Varyings vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                // The overlay is a unit quad. Cover each eye at the same
                // clip-space extent, including asymmetric and very wide FOV.
                if (_ComfortPass > .5)
                    output.positionCS = float4(input.positionOS.xy*2.01, UNITY_NEAR_CLIP_VALUE, 1.0);
                output.screenPos = ComputeScreenPos(output.positionCS);
                return output;
            }

            // =========================================================
            // 1. 铺满屏幕四边与四角、向中心翻涌合拢的云团 SDF
            // =========================================================
            float ProliferatingCloudsSDF(float2 p, float aspect, float t)
            {
                float2 halfSize = float2(aspect * 0.5, 0.5);
                float ang = atan2(p.y, p.x);

                float2 innerBox = halfSize * lerp(1.08, 0.0, pow(t, 1.25));
                float2 q = abs(p) - innerBox;
                float boxDist = length(max(q, 0.0)) + min(max(q.x, q.y), 0.0);
                float wallWobble = 0.065 * sin(ang * 7.0 + t * 8.0)
                                 + 0.045 * cos(ang * 13.0 - t * 10.0);
                float d = -boxDist + wallWobble * smoothstep(0.0, 0.2, t);

                // Inside the saturated ink field, additional unions
                // cannot change the cloud body, glow, coverage or rim.
                [branch] if (d > -0.046)
                {
                    for (int i = 0; i < 16; i++)
                    {
                        float fi = (float)i;
                        float s1 = hash11(fi * 17.31 + 1.7);
                        float s2 = hash11(fi * 43.17 + 5.3);
                        float s3 = hash11(fi * 71.93 + 2.9);

                        float bAng = (fi / 16.0) * 6.283185 + (s1 - 0.5) * 0.30;
                        float2 dir = float2(cos(bAng) * max(aspect * 0.62, 0.85), sin(bAng) * 0.62);
                        float distScale = lerp(1.18 + 0.18 * s2, 0.12 + 0.16 * s2, pow(t, 1.15));
                        float2 c1 = dir * distScale;
                        float2 c2 = c1 + float2(cos(bAng + 1.1), sin(bAng + 1.1)) * (0.11 + 0.05 * s3);

                        float grow = smoothstep(0.0, 0.18, t);
                        float r1 = lerp(0.08, 0.28 + 0.14 * s3, pow(t, 0.85)) * grow;
                        float r2 = r1 * (0.68 + 0.18 * s1);

                        float cloud = smin(length(p - c1) - r1, length(p - c2) - r2, 0.04);
                        d = smin(d, cloud, 0.035);
                    }
                }

                [branch] if (d > -0.046)
                {
                    for (int j = 0; j < 12; j++)
                    {
                        float fj = (float)j;
                        float sA = hash11(fj * 29.7 + 3.1);
                        float sB = hash11(fj * 59.1 + 8.7);
                        float sC = hash11(fj * 83.3 + 4.9);

                        float bAng = (fj / 12.0) * 6.283185 + sA * 0.55 - t * 0.35;
                        float startDelay = sB * 0.25;
                        float localT = saturate((t - startDelay) / (1.0 - startDelay));
                        if (localT <= 0.001) continue;

                        float2 dir = float2(cos(bAng) * max(aspect * 0.55, 0.75), sin(bAng) * 0.55);
                        float2 center = dir * lerp(0.95 + 0.20 * sC, 0.04 + 0.10 * sC, pow(localT, 1.3));
                        float radius = lerp(0.02, 0.14 + 0.10 * sA, pow(localT, 0.75));

                        float bubble = length(p - center) - radius;
                        d = smin(d, bubble, 0.022);
                    }
                }

                if (t > 0.62)
                {
                    float closeT = saturate((t - 0.62) / 0.38);
                    float centerSeal = length(p) - lerp(0.0, max(aspect, 1.0) * 0.85, pow(closeT, 1.4));
                    d = smin(d, centerSeal, 0.045);
                }

                return d;
            }

            // =========================================================
            // 2. 向中心拉扯形变的亮片（粉 / 冰青 / 亮白）
            // =========================================================
            float3 StretchedSuctionFlakes(float2 p, float t)
            {
                float3 accum = 0.0;

                for (int k = 0; k < 28; k++)
                {
                    float fk = (float)k;
                    float s1 = hash11(fk * 23.17 + 4.3);
                    float s2 = hash11(fk * 53.71 + 1.9);
                    float s3 = hash11(fk * 89.31 + 7.1);

                    float ang = s1 * 6.283185 + t * 0.25;
                    float2 dir = float2(cos(ang), sin(ang));
                    float2 perp = float2(-dir.y, dir.x);

                    float life = frac(t * (1.1 + 0.5 * s2) + s3);
                    float radPos = lerp(0.95 + 0.20 * s1, 0.03, pow(life, 1.3));
                    float2 center = dir * radPos;

                    float stretch = lerp(1.4, 2.9, pow(life, 0.85));
                    float2 rel = p - center;
                    float rProj = dot(rel, dir) / stretch;
                    float tProj = dot(rel, perp);
                    float d = length(float2(rProj, tProj));

                    float sizeEnv = sin(life * 3.1415926);
                    float flakeR = (0.012 + 0.018 * s2) * pow(sizeEnv, 0.55);
                    if (flakeR < 0.001) continue;

                    float disc = smoothstep(flakeR + 0.0025, flakeR - 0.002, d);
                    if (disc <= 0.001) continue;

                    float3 col;
                    if (s3 < 0.42)      col = float3(1.55, 0.30, 1.50);
                    else if (s3 < 0.76) col = float3(0.28, 1.35, 1.95);
                    else                col = float3(1.45, 1.48, 1.70);

                    accum = max(accum, col * disc);
                }

                return accum;
            }

            // =========================================================
            // 3. 高密度街头彩墨拼贴（多层叠印 + 笔刷毛边 + 暗角网点 + 涂鸦污渍）
            // =========================================================
            float3 PopCollageFrame(float2 uv, float t)
            {
                float jitter = floor(t * 4.0);
                float2 q = uv + (hash22(float2(jitter, 3.7)) - 0.5) * 0.012;

                // 多尺度彩墨肌理与竖向刮痕
                float ink1 = fbm(q * 6.5 + float2(1.2, 3.4));
                float ink2 = fbm(q * 18.0 + ink1 * 1.6);
                float edgeRough = (fbm(q * 42.0) - 0.5) * 0.014; // 用于打毛色块边缘，告别矢量刀切感
                float vertBrush = fbm(float2(q.x * 58.0, q.y * 4.2));
                float vertScratch = smoothstep(0.68, 0.86, fbm(float2(q.x * 110.0, q.y * 6.0 + 2.1)));
                float sprayGrain = hash21(floor(q * 380.0) + jitter);

                // Linear 空间高饱和原版色盘
                float3 cDeepTeal   = float3(0.005, 0.025, 0.038);
                float3 cCobaltBlue = float3(0.012, 0.085, 0.760);
                float3 cElecCyan   = float3(0.015, 0.480, 1.380);
                float3 cDeepViolet = float3(0.175, 0.012, 0.820);
                float3 cHotMagenta = float3(1.180, 0.016, 0.800);
                float3 cCrimsonRed = float3(0.960, 0.028, 0.022);
                float3 cGoldYellow = float3(1.380, 0.640, 0.018);
                float3 cPeachGold  = float3(1.480, 0.480, 0.140);

                // --- 第 1 层：铺满全屏的 14 层交错拼贴底纹（彻底告别光滑渐变底） ---
                float3 col = cDeepTeal;

                for (int b = 0; b < 14; b++)
                {
                    float fb = (float)b;
                    float r1 = hash11(fb * 19.3 + 1.1);
                    float r2 = hash11(fb * 41.7 + 5.7);
                    float r3 = hash11(fb * 73.1 + 2.9);
                    float r4 = hash11(fb * 97.3 + 8.3);

                    float2 bPos = float2(0.10 + r1 * 0.80, 0.10 + r2 * 0.80);
                    float2 bSize = float2(0.04 + r3 * 0.11, 0.12 + r4 * 0.24);
                    float bAng = (r3 - 0.5) * 1.45;

                    float dBg = sdOrientedBox(q, bPos, bSize, bAng) + edgeRough;
                    float mBg = smoothstep(0.008, -0.004, dBg);
                    if (mBg > 0.001)
                    {
                        float3 bgCol;
                        if (r4 < 0.28)      bgCol = cCobaltBlue * 0.55;
                        else if (r4 < 0.52) bgCol = cDeepViolet * 0.50;
                        else if (r4 < 0.74) bgCol = cElecCyan * 0.35;
                        else if (r4 < 0.90) bgCol = cCrimsonRed * 0.42;
                        else                bgCol = cHotMagenta * 0.40;

                        // 块内加粗糙涂抹斑驳和竖向笔触
                        bgCol *= lerp(0.55, 1.35, vertBrush * 0.6 + ink2 * 0.4);
                        col = lerp(col, bgCol, mBg * 0.68);
                    }
                }

                // 左侧浓郁竖向暗红滴流 + 边缘大颗暗色网点（还原原图左边缘细节）
                float leftRedZone = smoothstep(0.36, 0.05, q.x);
                float redDrips = smoothstep(0.36, 0.76, fbm(float2(q.x * 42.0, q.y * 2.0)));
                col = lerp(col, cCrimsonRed * 0.52, leftRedZone * redDrips * 0.82);

                float2 leftDotUV = RotateCW(q, 0.32);
                float bigDot = smoothstep(0.34, 0.20, length(frac(leftDotUV * 48.0) - 0.5));
                float leftDotPatch = smoothstep(0.32, 0.08, q.x) * smoothstep(0.25, 0.75, q.y);
                col = lerp(col, col * 0.25, bigDot * leftDotPatch * 0.75);

                // 中央蓝紫高饱和彩墨聚合底
                float2 centerP = (q - float2(0.49, 0.52)) * float2(1.20, 0.95);
                float portalInk = smoothstep(0.54, 0.14, length(centerP) + (ink1 - 0.5) * 0.12);
                float3 baseInk = lerp(cCobaltBlue, cDeepViolet, smoothstep(0.32, 0.75, ink1));
                col = lerp(col, baseInk * lerp(0.7, 1.3, ink2), portalInk * 0.55);

                // --- 第 2 层：原图核心结构块（带毛边磨损、内部拉丝与半透明叠印） ---
                // 2.1 中偏右：荧光电光蓝青竖向大条（带底部竖向滴流拉丝）
                float dCyanPanel = sdOrientedBox(q, float2(0.555, 0.48), float2(0.064, 0.35), -0.02) + edgeRough * 0.8;
                float mCyanPanel = smoothstep(0.006, -0.003, dCyanPanel);
                float3 cyanFill = lerp(cElecCyan * 0.72, cElecCyan * 1.25, smoothstep(0.22, 0.82, ink1 + (1.0 - q.y) * 0.25));
                cyanFill = lerp(cyanFill, cCobaltBlue * 1.1, vertScratch * 0.45);
                col = lerp(col, cyanFill, mCyanPanel * 0.86);

                // 2.2 右侧深电光紫竖条 + 街头黄点涂鸦与残缺纹理
                float dRightViolet = sdOrientedBox(q, float2(0.642, 0.40), float2(0.032, 0.26), 0.02) + edgeRough * 0.8;
                float mRightViolet = smoothstep(0.005, -0.003, dRightViolet);
                float graffitiSpeck = step(0.83, fbm(q * 38.0 + 4.1));
                float3 rightVioletFill = lerp(cDeepViolet * lerp(0.65, 1.3, vertBrush), cGoldYellow * 0.95, graffitiSpeck * 0.88);
                col = lerp(col, rightVioletFill, mRightViolet * 0.90);

                // 2.3 中上方：高饱和洋红斜贴纸块
                float dTopMag = sdOrientedBox(q, float2(0.49, 0.67), float2(0.050, 0.095), 0.42) + edgeRough * 0.7;
                float mTopMag = smoothstep(0.005, -0.003, dTopMag);
                col = lerp(col, cHotMagenta * lerp(0.8, 1.25, ink2), mTopMag * 0.85);

                // 2.4 左下方：浓烈朱红斜长刷痕条（强竖向干刷纹理）
                float dRedStrip = sdOrientedBox(q, float2(0.365, 0.27), float2(0.048, 0.20), -0.14) + edgeRough;
                float mRedStrip = smoothstep(0.006, -0.003, dRedStrip);
                float3 redFill = lerp(cCrimsonRed * 0.58, cCrimsonRed * 1.38, vertBrush);
                redFill = lerp(redFill, cGoldYellow * 0.65, vertScratch * 0.25);
                col = lerp(col, redFill, mRedStrip * 0.90);

                // 2.5 中下方：浓郁洋红/紫斑驳彩墨方框
                float dBotMag = sdOrientedBox(q, float2(0.47, 0.37), float2(0.044, 0.125), -0.15) + edgeRough * 0.7;
                float mBotMag = smoothstep(0.005, -0.003, dBotMag);
                float mottle = fbm(q * 28.0 + 2.3);
                float3 botMagFill = lerp(cDeepViolet * 0.75, cHotMagenta * 1.35, smoothstep(0.25, 0.75, mottle));
                col = lerp(col, botMagFill, mBotMag * 0.88);

                // 2.6 中偏左：锐利金黄三角形尖角（内部带一点红紫喷漆叠印，不再是死黄块）
                float dTriLeft = sdTriangle(q, float2(0.37, 0.76), float2(0.45, 0.64), float2(0.39, 0.53)) + edgeRough * 0.5;
                float mTriLeft = smoothstep(0.004, -0.002, dTriLeft);
                float3 yellowFill1 = lerp(cGoldYellow * 0.85, cGoldYellow * 1.18, ink2);
                yellowFill1 = lerp(yellowFill1, cHotMagenta * 0.75, smoothstep(0.55, 0.82, ink1) * 0.45);
                col = lerp(col, yellowFill1, mTriLeft * 0.90);

                // 2.7 中偏右下方：暖橙金细长斜切尖角
                float dTriRight = sdTriangle(q, float2(0.53, 0.52), float2(0.56, 0.53), float2(0.485, 0.25)) + edgeRough * 0.4;
                float mTriRight = smoothstep(0.004, -0.002, dTriRight);
                float3 yellowFill2 = lerp(cPeachGold * 0.88, cGoldYellow * 1.22, smoothstep(0.25, 0.55, q.y));
                col = lerp(col, yellowFill2, mTriRight * 0.92);

                // 2.8 零星黑墨涂鸦印记（还原原图中上部和右侧的黑色涂鸦小块）
                float dInkMark1 = sdOrientedBox(q, float2(0.445, 0.87), float2(0.014, 0.038), -0.62) + edgeRough;
                float mInkMark1 = smoothstep(0.004, -0.002, dInkMark1);
                col = lerp(col, float3(0.01, 0.01, 0.03), mInkMark1 * 0.85);

                // --- 第 3 层：9 条大小不一的斜贴丝网网点胶带（穿插压在色块上方，强力融合画面） ---
                float2 tapePos[9] = {
                    float2(0.44, 0.55), float2(0.58, 0.69), float2(0.48, 0.74),
                    float2(0.36, 0.44), float2(0.45, 0.60), float2(0.41, 0.47),
                    float2(0.54, 0.76), float2(0.33, 0.68), float2(0.67, 0.64)
                };
                float2 tapeSize[9] = {
                    float2(0.044, 0.014), float2(0.052, 0.016), float2(0.038, 0.013),
                    float2(0.042, 0.015), float2(0.034, 0.012), float2(0.036, 0.016),
                    float2(0.045, 0.014), float2(0.048, 0.018), float2(0.046, 0.015)
                };
                float tapeAng[9] = { -0.58, 0.65, -0.82, 0.35, 0.45, -0.25, 0.72, -0.40, 0.52 };

                for (int i = 0; i < 9; i++)
                {
                    float dTape = sdOrientedBox(q, tapePos[i], tapeSize[i], tapeAng[i]) + edgeRough * 0.4;
                    float mTape = smoothstep(0.003, -0.002, dTape);
                    if (mTape > 0.001)
                    {
                        float2 tUV = RotateCW(q - tapePos[i], tapeAng[i]);
                        float2 dotGrid = frac(tUV * 155.0) - 0.5;
                        float dotMask = smoothstep(0.34, 0.16, length(dotGrid));
                        float3 tapeCol = ((uint)i % 3u == 0u) ? float3(0.88, 0.96, 1.18) : (((uint)i % 3u == 1u) ? float3(0.22, 0.85, 1.28) : float3(0.75, 0.32, 1.15));
                        col = lerp(col, tapeCol, dotMask * mTape * 0.75);
                    }
                }

                // --- 第 4 层：全局统一叠印（底部暗红横条 + 顶层轻微彩墨洗色 + 喷漆颗粒 + 强烈圆形暗角） ---
                float botRedBar = smoothstep(0.028, 0.0, abs(q.y - 0.16)) * smoothstep(0.10, 0.28, q.x) * smoothstep(0.78, 0.62, q.x);
                col = lerp(col, cCrimsonRed * 0.48, botRedBar * 0.72);

                // 顶层极淡的竖向刮痕与喷漆颗粒，把所有色块压进同一张画布
                col = lerp(col, col * 0.78 + cCobaltBlue * 0.12, vertScratch * 0.22);
                col *= lerp(0.84, 1.16, sprayGrain);

                // 还原原图右侧和左下角极深的暗墨青暗角
                float2 vigP = (q - float2(0.47, 0.52)) * float2(1.40, 1.02);
                float vig = smoothstep(0.78, 0.24, length(vigP));
                col = lerp(cDeepTeal * 0.65, col, lerp(0.12, 1.0, vig));

                return col;
            }

            half4 FieldValue(Varyings input)
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float prog = saturate(_Progress);
                if (prog <= 0.0001)
                {
                    return half4(0.0, 0.0, 0.0, saturate(_Blackout));
                }

                // Avoid the accelerating spin and flash on a seated display.
                // Once black, the existing post-teleport blackout controls release.
                if (_ComfortPass > .5)
                {
                    float fade = smoothstep(.015, .54, prog);
                    float ink = .012 * (1.0 - smoothstep(.18,.54,prog));
                    return half4(ink*.42, ink*.73, ink, max(fade,saturate(_Blackout)));
                }

                [branch] if (prog >= 0.96) return half4(0,0,0,1);
                float2 uv = input.screenPos.xy / max(input.screenPos.w, 0.0001);
                float aspect = _R189Window.w > .5 ? _R189Window.z : _ScreenParams.x / max(_ScreenParams.y, 1.0);
                float2 p = uv - 0.5;
                p.x *= aspect;

                float r = length(p);
                float ang = atan2(p.y, p.x);

                float3 finalCol = 0.0;
                float finalAlpha = 0.0;

                // =========================================================
                // 阶段 1 (0.00 -> 0.74)：璀璨星空紫云团铺满全屏边缘向内吞噬 + 浅蓝紫光流 + 拉扯亮片
                // =========================================================
                if (prog < 0.74)
                {
                    float t = saturate(prog / 0.74);
                    float fadeIn = smoothstep(0.0, 0.10, t);

                    float flow1 = sin(ang * 16.0 + r * 12.0 + t * 18.0) * 0.5 + 0.5;
                    float flow2 = sin(ang * 29.0 + r * 16.0 + t * 24.0 + 1.5) * 0.5 + 0.5;
                    float streak = pow(flow1 * 0.6 + flow2 * 0.4, 2.6);
                    float rushMask = streak * smoothstep(0.05, 0.35, r) * 0.42;
                    float3 rushCol = lerp(_RushGlow.rgb, _VioletRim.rgb * 0.6, flow2) * rushMask;

                    finalCol += rushCol * fadeIn;
                    finalAlpha = max(finalAlpha, saturate(rushMask * 0.65 * fadeIn));

                    float d = ProliferatingCloudsSDF(p, aspect, t);
                    float insideMask = smoothstep(0.004, -0.004, d);

                    float spin = _Time.y * 0.35 + t * 0.6;
                    float2 nUV1 = RotateCW(p, spin * 0.4);
                    float2 nUV2 = RotateCW(p, spin * 0.7);
                    float n1 = fbm(nUV1 * 3.0);
                    float n2 = fbm(nUV2 * 5.0 + n1 * 0.6);

                    float3 nebula = lerp(_CoreDarkColor.rgb, _NebulaColorA.rgb, saturate(0.38 + n1 * 0.48));
                    nebula = lerp(nebula, _NebulaColorB.rgb, smoothstep(0.32, 0.82, n2) * 0.45);

                    float outerInk = smoothstep(-0.045, -0.003, d);
                    float3 cloudBody = lerp(nebula, _EdgeDarkColor.rgb, outerInk * 0.72);

                    float3 stars = 0.0;
                    stars += StarLayer(RotateCW(p, spin * 0.5), 11.0, _Time.y, 0.56);
                    stars += StarLayer(RotateCW(p, spin * 0.85), 19.0, _Time.y, 0.50) * 0.85;
                    stars += StarLayer(RotateCW(p, spin * 1.2), 28.0, _Time.y, 0.46) * 0.55;
                    cloudBody += stars * _StarIntensity * (1.0 - outerInk * 0.4);

                    float rimLine = smoothstep(0.010, 0.0018, abs(d));
                    float rimHalo = exp(-max(d, 0.0) * 32.0) * 0.45;
                    float rimMix1 = 0.5 + 0.5 * sin(ang * 2.5 + p.x * 3.0 + t * 4.0);
                    float rimMix2 = 0.5 + 0.5 * cos(ang * 3.5 - p.y * 3.0 - t * 3.0);
                    float3 rimCol = lerp(_CyanRim.rgb, _PinkRim.rgb, rimMix1);
                    rimCol = lerp(rimCol, _VioletRim.rgb, rimMix2 * 0.5);

                    float3 cloudCol = cloudBody * insideMask + rimCol * (rimLine + rimHalo * (1.0 - insideMask));
                    float cloudAlpha = saturate(insideMask * 0.96 + rimLine + rimHalo * 0.5) * fadeIn;

                    finalCol = lerp(finalCol, cloudCol, cloudAlpha);
                    finalAlpha = max(finalAlpha, cloudAlpha);

                    float3 flakes = StretchedSuctionFlakes(p, t) * fadeIn;
                    float flakeLum = saturate(max(flakes.r, max(flakes.g, flakes.b)));
                    finalCol += flakes * _Intensity;
                    finalAlpha = saturate(max(finalAlpha, flakeLum * 0.92));
                }
                // =========================================================
                // 阶段 2 & 3 (0.74 -> 1.00)：彩墨拼贴 + 平滑淡出至纯黑
                // =========================================================
                else
                {
                    float t2 = saturate((prog - 0.74) / 0.16);
                    float3 collage = PopCollageFrame(uv, t2);
                    // 从 0.84 到 0.96 平滑淡出压黑，告别生硬硬切
                    float fadeToBlack = smoothstep(0.84, 0.96, prog);
                    finalCol = lerp(collage, float3(0.0, 0.0, 0.0), fadeToBlack);
                    finalAlpha = 1.0;
                }

                float blackMask = saturate(_Blackout);
                finalCol = lerp(finalCol, float3(0.0, 0.0, 0.0), blackMask);
                finalAlpha = max(finalAlpha, blackMask);

                return half4(finalCol, saturate(finalAlpha));
            }

            // Evaluate the original field once in its own coordinates. Hardware
            // stereo, the comfort cover and the distance view retain the direct path.
            Varyings fieldVertex(uint id : SV_VertexID)
            {
                Varyings output = (Varyings)0;
                output.positionCS = GetFullScreenTriangleVertexPosition(id);
                float2 uv = GetFullScreenTriangleTexCoord(id);
                output.screenPos = float4(uv,0,1);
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
                    float2 uv = input.screenPos.xy / max(input.screenPos.w, .0001);
                    return SAMPLE_TEXTURE2D_LOD(_R189Field, sampler_R189Field, uv, 0);
                }
                return FieldValue(input);
            }
        ENDHLSL

        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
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
