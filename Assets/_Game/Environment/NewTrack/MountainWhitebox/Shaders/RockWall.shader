// 山体「青山 / 峰丛」着色器 —— 全程序化，不依赖 UV（白模网格没有 UV）
// 结构：坡度植被（缓坡成片 / 陡壁沿竖条）+ world-Y 层理（带距离衰减）+ 檐口苔藓 + 水痕 + 近似 AO
Shader "VRRacing/RockWall"
{
    Properties
    {
        [Header(Base Rock)]
        _ColorRock("Rock (bone white)", Color) = (0.80, 0.79, 0.74, 1)
        _ColorRockWarm("Rock Warm Band", Color) = (0.72, 0.68, 0.57, 1)
        _StrataFreq("Strata Frequency (per m)", Float) = 0.085
        _StrataWarp("Strata Warp (m)", Float) = 45
        _StrataContrast("Strata Contrast", Range(0, 1)) = 0.16

        [Header(Vegetation)]
        _ColorVeg("Vegetation (deep green)", Color) = (0.155, 0.300, 0.105, 1)
        _ColorMoss("Moss / Olive", Color) = (0.255, 0.320, 0.125, 1)
        _VegAmount("Vegetation Amount", Range(0, 2)) = 1.25
        _VegSlopeLo("Cliff Veg Start (steepness)", Range(0, 1)) = 0.62
        _VegSlopeHi("Cliff Veg End (steepness)", Range(0, 1)) = 1.02
        _VegBands("Vertical Streak Scale", Float) = 8.0
        _VegStretchY("Vertical Stretch (per m)", Float) = 0.022

        [Header(Wet Streaks)]
        _ColorWet("Wet Streak Color", Color) = (0.10, 0.11, 0.12, 1)
        _WetStart("Wet Threshold", Range(0, 1)) = 0.64
        _WetStrength("Wet Strength", Range(0, 1)) = 0.70

        [Header(Shading)]
        _SmoothRock("Smoothness Rock", Range(0, 1)) = 0.07
        _SmoothVeg("Smoothness Vegetation", Range(0, 1)) = 0.16
        _SmoothWet("Smoothness Wet", Range(0, 1)) = 0.55
        _AOStrength("Cavity AO Strength", Range(0, 1)) = 0.24
        _MacroScale("Macro Patch Scale", Float) = 0.0045
        _MesoScale("Meso Detail Scale", Float) = 0.022
        _NormalDetail("Surface Relief", Range(0, 3)) = 1.0
        _DetailFadeStart("Detail Fade Start (m)", Float) = 700
        _DetailFadeEnd("Detail Fade End (m)", Float) = 2200
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
        }
        LOD 300

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _ColorRock;
            half4 _ColorRockWarm;
            float _StrataFreq;
            float _StrataWarp;
            half  _StrataContrast;

            half4 _ColorVeg;
            half4 _ColorMoss;
            half  _VegAmount;
            half  _VegSlopeLo;
            half  _VegSlopeHi;
            float _VegBands;
            float _VegStretchY;

            half4 _ColorWet;
            half  _WetStart;
            half  _WetStrength;

            half  _SmoothRock;
            half  _SmoothVeg;
            half  _SmoothWet;
            half  _AOStrength;
            float _MacroScale;
            float _MesoScale;
            float _NormalDetail;
            float _DetailFadeStart;
            float _DetailFadeEnd;
        CBUFFER_END

        // ---------- 程序化噪声 ----------
        float hash13(float3 p3)
        {
            p3 = frac(p3 * 0.1031);
            p3 += dot(p3, p3.yzx + 33.33);
            return frac((p3.x + p3.y) * p3.z);
        }

        float vnoise(float3 p)
        {
            float3 i = floor(p);
            float3 f = frac(p);
            f = f * f * (3.0 - 2.0 * f);
            float n000 = hash13(i);
            float n100 = hash13(i + float3(1, 0, 0));
            float n010 = hash13(i + float3(0, 1, 0));
            float n110 = hash13(i + float3(1, 1, 0));
            float n001 = hash13(i + float3(0, 0, 1));
            float n101 = hash13(i + float3(1, 0, 1));
            float n011 = hash13(i + float3(0, 1, 1));
            float n111 = hash13(i + float3(1, 1, 1));
            float nx00 = lerp(n000, n100, f.x);
            float nx10 = lerp(n010, n110, f.x);
            float nx01 = lerp(n001, n101, f.x);
            float nx11 = lerp(n011, n111, f.x);
            return lerp(lerp(nx00, nx10, f.y), lerp(nx01, nx11, f.y), f.z);
        }

        float fbm3(float3 p)
        {
            float a = 0.5;
            float s = 0.0;
            [unroll]
            for (int k = 0; k < 4; k++)
            {
                s += a * vnoise(p);
                p *= 2.03;
                a *= 0.5;
            }
            return s;
        }

        // 程序化法线扰动：用低频 fbm 的梯度给大平面制造起伏
        float3 PerturbNormalWS(float3 p, float3 n, float strength)
        {
            const float e = 2.0;
            const float f = 0.055;
            float h0 = fbm3(p * f);
            float hx = fbm3((p + float3(e, 0, 0)) * f);
            float hz = fbm3((p + float3(0, 0, e)) * f);
            float2 g = float2(hx - h0, hz - h0) / e;
            g -= dot(g, n.xz) * n.xz * 0.5;
            return normalize(n - float3(g.x, 0.0, g.y) * strength * 22.0);
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "../../../../../NEW_R10/Shaders/R160Light.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float  fogCoord   : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs n = GetVertexNormalInputs(input.normalOS);

                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = n.normalWS;
                o.fogCoord = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                // SPSI：缺失此宏时片元阶段的 per-eye 数据（阴影坐标等）取到左眼那份
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                float3 p = i.positionWS;
                float3 nrm = NormalizeNormalPerPixel(i.normalWS);
                float up = saturate(nrm.y);
                float steep = 1.0 - up;

                // 细节随距离淡出（防止远景观感变摩尔纹 / 木纹）
                float camDist = distance(GetCameraPositionWS(), p);
                float detail = 1.0 - saturate((camDist - _DetailFadeStart) / max(_DetailFadeEnd - _DetailFadeStart, 1.0));

                // 环向方向（无 atan2 接缝），做竖向条带
                float2 dir = normalize(p.xz + float2(1e-5, 1e-5));

                // 多尺度斑驳
                float macro = fbm3(p * _MacroScale);
                float meso  = fbm3(p * _MesoScale);

                // 竖向拉伸噪声：同一条带沿 y 拉长 → 竖条 / 水痕
                float vStreak = fbm3(float3(dir.x * _VegBands, dir.y * _VegBands, p.y * _VegStretchY) + 11.3);

                // ---- 层理（world-Y）----
                float warp = (fbm3(p * 0.008) - 0.5) * _StrataWarp;
                float bandA = sin((p.y + warp) * _StrataFreq) * 0.5 + 0.5;
                float bandB = sin((p.y + warp * 1.5) * _StrataFreq * 2.6 + 1.3) * 0.5 + 0.5;
                float strata = lerp(0.5, bandA * 0.75 + bandB * 0.25, detail);

                // ---- 植被：缓坡成片绿，陡壁只沿竖条长绿 ----
                float slopeSoft = 1.0 - smoothstep(_VegSlopeLo, _VegSlopeHi, steep);
                float bandMask = smoothstep(0.30, 0.65, vStreak);
                float veg = lerp(bandMask * 1.00, 1.0, slopeSoft);
                veg *= lerp(0.62, 1.18, macro);
                veg = saturate(veg * _VegAmount);
                // 顶面强制成片；越高的地方越绿（青山峰顶），谷底稍暗
                veg = saturate(veg + smoothstep(0.72, 0.96, up) * 0.45);
                veg *= lerp(0.78, 1.12, saturate(p.y / 900.0 + 0.10));

                // ---- 岩石底色 ----
                float3 rock = lerp(_ColorRock.rgb, _ColorRockWarm.rgb, saturate(meso * 1.4 - 0.28));
                rock *= lerp(1.0 - _StrataContrast, 1.0 + _StrataContrast * 0.30, strata);
                // 远处细节收敛，避免高频斑块
                rock = lerp(rock * 0.97, rock, detail);

                // ---- 植被色 ----
                float3 vegCol = lerp(_ColorMoss.rgb, _ColorVeg.rgb, saturate(meso * 1.5));
                vegCol *= lerp(0.82, 1.10, saturate(vStreak * 1.2 - 0.10));

                float3 col = lerp(rock, vegCol, veg);

                // ---- 陡壁水痕 ----
                float wet = smoothstep(_WetStart, _WetStart + 0.18, vStreak);
                wet *= smoothstep(0.28, 0.68, steep);
                wet *= (1.0 - veg * 0.85);
                col = lerp(col, _ColorWet.rgb, wet * _WetStrength);

                // ---- 近似 AO / 凹处压暗 ----
                float ao = lerp(1.0 - _AOStrength, 1.0, saturate(meso * 1.3 + macro * 0.40));
                ao *= lerp(0.86, 1.0, up);
                ao *= lerp(0.90, 1.0, saturate(p.y / 700.0));
                col *= ao;

                // ---- 粗糙度 ----
                float smoothness = lerp(_SmoothRock, _SmoothVeg, veg);
                smoothness = lerp(smoothness, _SmoothWet, wet);

                SurfaceData surf = (SurfaceData)0;
                surf.albedo = col;
                surf.alpha = 1.0;
                surf.metallic = 0.0;
                surf.smoothness = smoothness;
                surf.occlusion = 1.0;
                surf.specular = 0.0;
                surf.normalTS = half3(0, 0, 1);

                float3 nLit = PerturbNormalWS(p, nrm, _NormalDetail * detail);
                InputData inputData = (InputData)0;
                inputData.positionWS = p;
                inputData.normalWS = nLit;
                inputData.viewDirectionWS = SafeNormalize(GetCameraPositionWS() - p);
                inputData.shadowCoord = TransformWorldToShadowCoord(p);
                inputData.fogCoord = i.fogCoord;
                inputData.bakedGI = SampleSH(nrm);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);

                half4 color = UniversalFragmentPBR(inputData, surf);
                color.rgb=R160Receiver(color.rgb,p,nLit,col);
                color.rgb = MixFog(color.rgb, inputData.fogCoord);
                return color;
            }
            ENDHLSL
        }

        // ---------------------------------------------------------------- 阴影投射
        // 山体是单面壳：不写这个 pass，整座山不投影 → 阳光直接穿山照进来，
        // 石柱之间没有互相遮挡，天窗洞口也剪不出光斑。
        // Cull Off 是必须的：壳的内外表面共用同一批三角面，光从任何一侧来都要挡住。
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }

            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Off

            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            // 团结引擎这份 Shadows.hlsl 用了 LerpWhiteTo（定义在 CommonMaterial.hlsl）却没自己 include，
            // 缺这一行 ShadowCaster 会直接编译失败，整座山不投影。
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/CommonMaterial.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            // 每帧由 ShadowUtils.SetupShadowCasterConstantBuffer 写入
            float3 _LightDirection;
            float3 _LightPosition;

            struct SCIn
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct SCOut
            {
                float4 positionCS : SV_POSITION;
            };

            SCOut ShadowVert(SCIn input)
            {
                SCOut o = (SCOut)0;
                UNITY_SETUP_INSTANCE_ID(input);

                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS   = TransformObjectToWorldNormal(input.normalOS);

            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDirectionWS = normalize(_LightPosition - positionWS);
            #else
                float3 lightDirectionWS = _LightDirection;
            #endif

                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));

            #if UNITY_REVERSED_Z
                positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
            #else
                positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
            #endif

                o.positionCS = positionCS;
                return o;
            }

            half4 ShadowFrag(SCOut i) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }
    }

    FallBack "Universal Render Pipeline/Lit"
}
