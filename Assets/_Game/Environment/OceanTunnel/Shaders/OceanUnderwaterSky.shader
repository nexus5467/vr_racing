// 独立海底生态球天空盒 v3（URP 14 + OpenXR SPSI 立体渲染）
// 写实深邃星月夜海：承接跨海斜拉桥宇宙星河夜空，浅中层为午夜靛蓝 + 银蓝星辉折光窗（带极克制星河粉紫边缘微晕），
// 随 _Depth (0=入水浅中层 ~ 1=岩洞/深渊海盆) 平滑沉入纯粹幽暗深渊，水面折光与光幕在岩洞前彻底归零。
Shader "VRRacing/OceanUnderwaterSky"
{
    Properties
    {
        _Depth ("Depth Factor 0 MidSea 1 Abyss", Range(0, 1)) = 0
        _ShallowTop ("MidSea Starlit Top", Color) = (0.095, 0.195, 0.365, 1)
        _ShallowMid ("MidSea Mid Water (matches Fog)", Color) = (0.045, 0.105, 0.215, 1)
        _ShallowBottom ("MidSea Deep Floor", Color) = (0.018, 0.045, 0.105, 1)
        _DeepTop ("Abyss Top", Color) = (0.022, 0.048, 0.108, 1)
        _DeepMid ("Abyss Mid Water (matches Fog)", Color) = (0.012, 0.026, 0.062, 1)
        _DeepBottom ("Abyss Floor", Color) = (0.005, 0.010, 0.025, 1)
        _SunGlowColor ("Underwater Starlight Window Color", Color) = (0.48, 0.64, 0.92, 1)
        _CosmicRimTint ("Subtle Cosmic Violet Edge Tint", Color) = (0.45, 0.19, 0.38, 1)
        _SunGlowStrength ("Underwater Starlight Window Strength", Range(0, 2.5)) = 0.65
        _RayStrength ("Volumetric Light Curtain Strength", Range(0, 1.5)) = 0.24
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
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Depth;
                half4 _ShallowTop;
                half4 _ShallowMid;
                half4 _ShallowBottom;
                half4 _DeepTop;
                half4 _DeepMid;
                half4 _DeepBottom;
                half4 _SunGlowColor;
                half4 _CosmicRimTint;
                float _SunGlowStrength;
                float _RayStrength;
            CBUFFER_END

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

            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.dir = normalize(v.positionOS.xyz);
                return o;
            }

            #include "R173Submerged.hlsl"

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                return Submerged173(normalize(i.dir),_Depth);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
