// 巨型风化石（MegaStone）：世界空间三平面程序化噪声，不需要 UV / 切线
// 环 FBX 完全没有 UV（uv=0），普通贴图上去就是纯色，所以质感全部走程序化：
//   1) 大块面斑驳（70 m 级）  2) 层理 / 沉积带   3) 中频崩落凹坑（7 m 级）
//   4) 高频颗粒               5) 由高度场解析梯度算出的法线起伏
//   6) 朝上的面落尘土（灰黄），凹陷处压暗
Shader "VRRacing/MegaStone"
{
    Properties
    {
        [MainColor] _BaseColor("Base Color", Color) = (0.235, 0.240, 0.240, 1)
        _DarkTint("Crevice Tint", Color) = (0.50, 0.53, 0.56, 1)
        _LightTint("Highlight Tint", Color) = (1.55, 1.48, 1.36, 1)
        _DustColor("Dust Color", Color) = (0.62, 0.585, 0.505, 1)
        _DustAmount("Dust Amount", Range(0, 1)) = 0.45

        _MacroScale("Macro Scale (1/m)", Float) = 0.012
        _MidScale("Mid Scale (1/m)", Float) = 0.115
        _MicroScale("Micro Scale (1/m)", Float) = 0.75

        _StrataFreq("Strata Frequency (1/m)", Float) = 0.075
        _StrataStrength("Strata Strength", Range(0, 1)) = 0.34
        _CrackStrength("Crack Darkness", Range(0, 1)) = 0.50

        _BumpStrength("Surface Relief", Range(0, 4)) = 2.0
        _BumpEps("Relief Sample Distance (m)", Float) = 1.1

        _SmoothnessMin("Smoothness Min", Range(0, 1)) = 0.03
        _SmoothnessMax("Smoothness Max", Range(0, 1)) = 0.20
        _AOStrength("Recess Occlusion", Range(0, 1)) = 0.50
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
            half4 _BaseColor;
            half4 _DarkTint;
            half4 _LightTint;
            half4 _DustColor;
            float _DustAmount;
            float _MacroScale;
            float _MidScale;
            float _MicroScale;
            float _StrataFreq;
            float _StrataStrength;
            float _CrackStrength;
            float _BumpStrength;
            float _BumpEps;
            float _SmoothnessMin;
            float _SmoothnessMax;
            float _AOStrength;
        CBUFFER_END

        // ---------- 3D value noise（iq 的 hash，便宜且够用） ----------
        float Hash31(float3 p)
        {
            p = frac(p * 0.3183099 + float3(0.1, 0.2, 0.3));
            p *= 17.0;
            return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
        }

        float VNoise(float3 x)
        {
            float3 i = floor(x);
            float3 f = frac(x);
            f = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);

            float n000 = Hash31(i + float3(0, 0, 0));
            float n100 = Hash31(i + float3(1, 0, 0));
            float n010 = Hash31(i + float3(0, 1, 0));
            float n110 = Hash31(i + float3(1, 1, 0));
            float n001 = Hash31(i + float3(0, 0, 1));
            float n101 = Hash31(i + float3(1, 0, 1));
            float n011 = Hash31(i + float3(0, 1, 1));
            float n111 = Hash31(i + float3(1, 1, 1));

            float nx00 = lerp(n000, n100, f.x);
            float nx10 = lerp(n010, n110, f.x);
            float nx01 = lerp(n001, n101, f.x);
            float nx11 = lerp(n011, n111, f.x);
            return lerp(lerp(nx00, nx10, f.y), lerp(nx01, nx11, f.y), f.z);
        }

        // 两倍频：省一半 ALU，做大面积起伏足够
        float FBm2(float3 p)
        {
            float a = VNoise(p);
            float b = VNoise(p * 2.03 + 11.7);
            return a * 0.667 + b * 0.333;
        }

        // 脊状噪声：1-|2n-1|，出锐利棱线，是"岩石"和"棉花"的分水岭
        float Ridged(float3 p)
        {
            float n = VNoise(p);
            n = 1.0 - abs(n * 2.0 - 1.0);
            return n * n;
        }

        // 高度场：决定法线起伏（中频为主，加脊线和大块面倾斜）
        float StoneHeight(float3 p)
        {
            float mid  = FBm2(p * _MidScale) * 0.58;
            float rid  = Ridged(p * _MidScale * 2.6 + 5.3) * 0.26;
            float mac  = FBm2(p * _MacroScale * 2.3) * 0.16;
            return mid + rid + mac;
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
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.fogCoord = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                float3 p = i.positionWS;
                float3 n = normalize(i.normalWS);

                // ---------- 噪声场（先算，法线要用它做起伏遮罩） ----------
                float macro = FBm2(p * _MacroScale);
                float mid   = FBm2(p * _MidScale);
                float micro = VNoise(p * _MicroScale);

                // 起伏遮罩：有的地方是整块平滑石面，有的地方崩碎 —— 全均匀起伏会像海绵
                float reliefMask = 0.10 + 1.55 * smoothstep(0.30, 0.68, macro);

                // ---------- 法线：高度场解析梯度（无 UV、无切线） ----------
                float e = max(_BumpEps, 0.05);
                float h0 = StoneHeight(p);
                float3 grad = float3(
                    StoneHeight(p + float3(e, 0, 0)) - h0,
                    StoneHeight(p + float3(0, e, 0)) - h0,
                    StoneHeight(p + float3(0, 0, e)) - h0) / e;
                float3 gradT = grad - n * dot(grad, n);   // 只留切向分量
                n = normalize(n - gradT * _BumpStrength * reliefMask);

                // ---------- 反照率 ----------
                float field = saturate(macro * 0.40 + mid * 0.34 + micro * 0.26);
                float3 col = _BaseColor.rgb;
                col *= lerp(_DarkTint.rgb, _LightTint.rgb, field);

                // ---- 沉积砌层：层间硬缝 + 每层色调差 ----
                // warp 让层线不是水平直线，而是一层层起伏的石带
                float warp = (VNoise(p * 0.0035) - 0.5) * 26.0 + (VNoise(p * 0.02) - 0.5) * 5.0;
                float sy = (p.y + warp) * _StrataFreq;
                float layerId = floor(sy);
                float lf = frac(sy);

                float seam = smoothstep(0.0, 0.055, lf) * smoothstep(1.0, 0.945, lf);
                col *= lerp(1.0 - _StrataStrength, 1.0, seam);

                float layerTint = Hash31(float3(layerId, 3.0, 7.0));
                col *= 0.88 + layerTint * 0.26;

                // 崩落凹坑 / 缝隙：中频噪声的高值区压暗
                float crack = smoothstep(0.54, 0.84, VNoise(p * _MidScale * 1.85 + 3.1));
                col *= 1.0 - crack * _CrackStrength * 0.55;

                // 凹陷处的自遮蔽
                float recess = saturate((0.5 - field) * 2.0);
                col *= 1.0 - recess * _AOStrength * 0.45;

                // 朝上的面落尘土
                float up = saturate(n.y * 0.5 + 0.5);
                col = lerp(col, col * 0.55 + _DustColor.rgb * 0.45, pow(up, 2.5) * _DustAmount);

                // 粗糙度：干燥面更哑光，凹处稍亮（潮）
                float smoothness = lerp(_SmoothnessMin, _SmoothnessMax, saturate(field * 0.7 + micro * 0.3));

                SurfaceData surf = (SurfaceData)0;
                surf.albedo = col;
                surf.alpha = 1.0;
                surf.metallic = 0.0;
                surf.smoothness = smoothness;
                surf.normalTS = half3(0, 0, 1);   // 法线已在世界空间改好
                surf.occlusion = 1.0;
                surf.specular = 0.0;

                InputData inputData = (InputData)0;
                inputData.positionWS = p;
                inputData.normalWS = n;
                inputData.viewDirectionWS = SafeNormalize(GetCameraPositionWS() - p);
                inputData.shadowCoord = TransformWorldToShadowCoord(p);
                inputData.fogCoord = i.fogCoord;
                inputData.bakedGI = SampleSH(n);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);

                half4 color = UniversalFragmentPBR(inputData, surf);
                color.rgb = MixFog(color.rgb, inputData.fogCoord);
                return color;
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/CommonMaterial.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct A
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct V
            {
                float4 positionCS : SV_POSITION;
            };

            V ShadowVert(A input)
            {
                V o = (V)0;
                UNITY_SETUP_INSTANCE_ID(input);
                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 nrmWS = TransformObjectToWorldNormal(input.normalOS);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDirWS = normalize(_LightPosition - posWS);
            #else
                float3 lightDirWS = _LightDirection;
            #endif
                float4 posCS = TransformWorldToHClip(ApplyShadowBias(posWS, nrmWS, lightDirWS));
            #if UNITY_REVERSED_Z
                posCS.z = min(posCS.z, UNITY_NEAR_CLIP_VALUE);
            #else
                posCS.z = max(posCS.z, UNITY_NEAR_CLIP_VALUE);
            #endif
                o.positionCS = posCS;
                return o;
            }

            half4 ShadowFrag(V input) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing

            struct A
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct V
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            V DepthVert(A input)
            {
                V o = (V)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return o;
            }
            half4 DepthFrag(V input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                return 0;
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
