// 海底沙床动态水波焦散着色器（URP 14 + OpenXR SPSI 立体渲染）
// 结合 Davis3D WavySand 法线凹凸 + 主光/阴影接收 + 双层色散动态 T_Caustics 焦散光网 + 完整水下指数雾融合！
Shader "VRRacing/OceanSeabedCaustics"
{
    Properties
    {
        _BaseMap ("Sand Albedo", 2D) = "white" {}
        _BaseColor ("Sand Tint", Color) = (0.48, 0.64, 0.68, 1)
        _BumpMap ("Sand Normal", 2D) = "bump" {}
        _BumpScale ("Normal Scale", Range(0, 2.5)) = 1.15
        _CausticMap ("Caustics Texture", 2D) = "black" {}
        _CausticColor ("Caustics Color", Color) = (0.52, 0.96, 1.0, 1)
        _CausticStrength ("Caustics Intensity", Range(0, 3.0)) = 1.35
        _CausticScale ("Caustics World Scale", Float) = 0.042
        _CausticSpeed ("Caustics Speed", Float) = 0.065
        _Smoothness ("Wet Sand Sheen", Range(0, 1)) = 0.28
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _SHADOWS_SOFT

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);    SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap);    SAMPLER(sampler_BumpMap);
            TEXTURE2D(_CausticMap); SAMPLER(sampler_CausticMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                float _BumpScale;
                half4 _CausticColor;
                float _CausticStrength;
                float _CausticScale;
                float _CausticSpeed;
                float _Smoothness;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float2 uv         : TEXCOORD2;
                float  fogFactor  : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                VertexPositionInputs pos = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = pos.positionCS;
                o.positionWS = pos.positionWS;
                o.normalWS   = TransformObjectToWorldNormal(v.normalOS);
                o.uv         = TRANSFORM_TEX(v.uv, _BaseMap);
                o.fogFactor  = ComputeFogFactor(pos.positionCS.z);
                return o;
            }

            float3 SampleChromaticCaustics(float2 wp, float t)
            {
                float2 uv1 = wp * _CausticScale + float2(t * 0.9, t * 0.55);
                float2 uv2 = wp * (_CausticScale * 1.37) + float2(-t * 0.72, t * 0.84);
                float2 off = float2(0.008, 0.004);

                float r1 = SAMPLE_TEXTURE2D(_CausticMap, sampler_CausticMap, uv1 + off).r;
                float g1 = SAMPLE_TEXTURE2D(_CausticMap, sampler_CausticMap, uv1).r;
                float b1 = SAMPLE_TEXTURE2D(_CausticMap, sampler_CausticMap, uv1 - off).r;

                float r2 = SAMPLE_TEXTURE2D(_CausticMap, sampler_CausticMap, uv2 - off).r;
                float g2 = SAMPLE_TEXTURE2D(_CausticMap, sampler_CausticMap, uv2).r;
                float b2 = SAMPLE_TEXTURE2D(_CausticMap, sampler_CausticMap, uv2 + off).r;

                // 相乘+叠加制造真实水波亮网尖峰
                float3 c = float3(r1, g1, b1) * float3(r2, g2, b2) * 2.4 + (float3(r1, g1, b1) + float3(r2, g2, b2)) * 0.25;
                return saturate(c);
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                float2 sandUV = i.positionWS.xz * 0.065;
                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, sandUV).rgb * _BaseColor.rgb;
                half3 tsNorm = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, sandUV), _BumpScale);

                float3 nWS = normalize(i.normalWS);
                // 简易世界系沙纹扰动（无需顶点切线也能完美渲染海床起伏法线）
                float3 pertN = normalize(float3(nWS.x + tsNorm.x * 0.45, max(nWS.y, 0.25), nWS.z + tsNorm.y * 0.45));

                float4 shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                float ndotl = saturate(dot(pertN, mainLight.direction));
                float atten = mainLight.shadowAttenuation;

                // 漫反射 + 环境天光 + 轻微湿沙高光
                float3 viewDir = normalize(_WorldSpaceCameraPos - i.positionWS);
                float3 halfDir = normalize(mainLight.direction + viewDir);
                float spec = pow(saturate(dot(pertN, halfDir)), 24.0) * _Smoothness * ndotl * atten;

                float3 amb = SampleSH(pertN) * 0.85;
                float3 lit = albedo * (amb + mainLight.color * (ndotl * atten)) + mainLight.color * spec * 0.35;

                // 随深度动态衰减的双层色散水波焦散（-50m 珊瑚区璀璨夺目，-72m 柔和幽蓝，-102m 深渊微弱神秘）
                float depthVis = saturate((i.positionWS.y + 106.0) / 62.0);
                float upMask = smoothstep(0.15, 0.75, pertN.y);
                float3 caust = SampleChromaticCaustics(i.positionWS.xz, _Time.y * _CausticSpeed);
                lit += albedo * caust * _CausticColor.rgb * _CausticStrength * upMask * (0.14 + 0.86 * depthVis) * (0.35 + 0.65 * atten);

                lit = MixFog(lit, i.fogFactor);
                return half4(lit, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
