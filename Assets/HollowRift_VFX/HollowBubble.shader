Shader "Custom/URP/HollowBubble"
{
    Properties
    {
        [Header(Solid Black Core)]
        _CenterColor ("Center Pure Black", Color) = (0.0, 0.0, 0.0, 1.0)

        [Header(Neon Chromatic Rim)]
        [HDR] _CyanRim ("Neon Cyan (HDR)", Color) = (0.0, 1.9, 2.5, 1.0)
        [HDR] _VioletRim ("Neon Violet (HDR)", Color) = (0.85, 0.25, 2.4, 1.0)
        [HDR] _PinkRim ("Neon Pink (HDR)", Color) = (2.4, 0.12, 1.65, 1.0)
        _RimThickness ("Rim Thinness", Range(0.015, 0.12)) = 0.04
        _RimBrightness ("Rim Glow Multiplier", Range(0.5, 3.0)) = 1.25
        _RimFlowSpeed ("Neon Flow Speed", Range(0.0, 4.0)) = 0.8

        [Toggle] _SolidGlowMode ("Solid Glowing Dot Mode", Float) = 0
    }

    SubShader
    {
        Tags 
        { 
            "RenderType" = "Transparent" 
            "Queue" = "Transparent-1" 
            "RenderPipeline" = "UniversalPipeline" 
        }

        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _CenterColor;
                float4 _CyanRim;
                float4 _VioletRim;
                float4 _PinkRim;
                float _RimThickness;
                float _RimBrightness;
                float _RimFlowSpeed;
                float _SolidGlowMode;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 p = input.uv - 0.5;
                float dist = length(p);

                // 锐利圆形外边界
                float circle = smoothstep(0.495, 0.475, dist);
                if (circle <= 0.001) discard;

                if (_SolidGlowMode > 0.5)
                {
                    // 外围实心霓虹小光点模式
                    float core = smoothstep(0.47, 0.22, dist);
                    float3 col = input.color.rgb * _RimBrightness * 1.8 + float3(0.45, 0.45, 0.5) * smoothstep(0.28, 0.0, dist);
                    return half4(col, circle * core * input.color.a);
                }
                else
                {
                    // 1. 极细霓虹描边遮罩
                    float innerEdge = 0.48 - _RimThickness;
                    float rimMask = smoothstep(innerEdge - 0.01, innerEdge + 0.008, dist) * circle;

                    // 2. 青 / 紫 / 玫红三色霓虹沿圆周平滑流转（利用粒子颜色生成每颗球独立相位）
                    float angle = atan2(p.y, p.x);
                    float phase = dot(input.color.rgb, float3(12.9898, 78.233, 37.719));
                    float a = angle + phase + _Time.y * _RimFlowSpeed;

                    float wCyan   = pow(0.5 + 0.5 * cos(a), 1.5);
                    float wPink   = pow(0.5 + 0.5 * cos(a - 2.094395), 1.5);
                    float wViolet = pow(0.5 + 0.5 * cos(a - 4.188790), 1.5);
                    float wSum = wCyan + wPink + wViolet + 0.0001;

                    float3 neonCol = (_CyanRim.rgb * wCyan + _PinkRim.rgb * wPink + _VioletRim.rgb * wViolet) / wSum;

                    // 霓虹边中心微微提亮，做出灯管自发光质感
                    float rimMid = 0.48 - _RimThickness * 0.45;
                    float neonCore = exp(-abs(dist - rimMid) * 95.0) * 0.35;
                    float3 rimCol = (neonCol + neonCore) * _RimBrightness;

                    // 3. 纯黑实心 + 霓虹描边（强制 100% 不透明，彻底不透底）
                    float3 finalCol = lerp(_CenterColor.rgb, rimCol, rimMask);
                    float finalAlpha = circle * input.color.a;

                    return half4(finalCol, finalAlpha);
                }
            }
            ENDHLSL
        }
    }
}