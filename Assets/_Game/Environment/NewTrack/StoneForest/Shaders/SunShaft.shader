// 天窗阳光光柱：加色混合的半透明柱体，用来表达「阳光从山顶洞口射入石林」的体积感。
// 设计要点：
//  1) additive，ZWrite Off，不参与深度 → 不会遮挡任何实体
//  2) 正面朝向视线的部分最亮（dot(n, v)），做出穿过散射介质的体积错觉
//  3) 沿轴（uv.y）淡入淡出，避免洞口和地面出现硬边
//  4) 全部立体宏齐全 —— SPSI 下漏一个宏右眼就会整根柱子消失
Shader "VRRacing/SunShaft"
{
    Properties
    {
        _Color      ("Shaft Colour", Color) = (1.0, 0.94, 0.80, 1)
        _Intensity  ("Intensity", Range(0, 2)) = 0.16
        _EdgePower  ("Edge Power", Range(0.5, 8)) = 2.2
        _FadeIn     ("Fade In (0-1)", Range(0, 1)) = 0.10
        _FadeOut    ("Fade Out (0-1)", Range(0, 1)) = 0.55
        _Streak     ("Streak Amount", Range(0, 1)) = 0.25
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Blend One One
        ZWrite Off
        ZTest LEqual
        Cull Off

        Pass
        {
            Name "Shaft"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float2 uv         : TEXCOORD2;
                float  fogCoord   : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Intensity;
                float _EdgePower;
                float _FadeIn;
                float _FadeOut;
                float _Streak;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS   = TransformObjectToWorldNormal(input.normalOS);
                o.uv         = input.uv;
                o.fogCoord   = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            float Hash11(float p)
            {
                p = frac(p * 0.1031);
                p *= p + 33.33;
                p *= p + p;
                return frac(p);
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                float3 n = normalize(i.normalWS);
                float3 v = SafeNormalize(GetCameraPositionWS() - i.positionWS);

                // 正对视线的那一面最厚 → 最亮，做出体积错觉
                float facing = saturate(abs(dot(n, v)));
                float core = pow(facing, _EdgePower);

                // 沿轴：洞口处最亮，往下连续衰减到无 —— 均匀亮度会读成一根白管子，
                // 只有「起点满强度 + 单调解算」才像一束穿下来的光。
                float along = saturate(i.uv.y);
                float axial = smoothstep(0.0, max(_FadeIn, 0.001), along)
                            * pow(saturate(1.0 - along), 0.8);

                // 极低频条纹：让光柱里有空气流动的层次，但不是明显的斑马线
                float streak = 1.0 - _Streak + _Streak * (0.55 + 0.45 * sin(along * 23.0 + Hash11(floor(i.uv.x * 8.0)) * 6.28));

                float a = core * axial * streak * _Intensity;
                float3 col = _Color.rgb * a;

                col = MixFog(col, i.fogCoord);
                return half4(col, a);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
