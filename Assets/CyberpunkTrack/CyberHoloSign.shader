Shader "Custom/URP/CyberHoloSign"
{
    Properties
    {
        [HDR] _MainColor ("Holo Primary Color (HDR)", Color) = (0.05, 1.6, 2.2, 1)
        [HDR] _AccentColor ("Holo Accent Color (HDR)", Color) = (2.2, 0.15, 1.3, 1)
        _ScanlineDensity ("Scanline Density", Range(10, 200)) = 65.0
        _ScrollSpeed ("Scroll Speed", Range(-5, 5)) = 1.5
        _PatternType ("Pattern (0=Sign, 1=Chevron, 2=Strip)", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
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
                UNITY_VERTEX_OUTPUT_STEREO
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _MainColor;
                float4 _AccentColor;
                float _ScanlineDensity;
                float _ScrollSpeed;
                float _PatternType;
            CBUFFER_END

            float hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.uv;
                float t = _Time.y * _ScrollSpeed;

                // 赛博扫描线与轻微闪烁
                float scan = 0.72 + 0.28 * sin(uv.y * _ScanlineDensity - t * 6.0);
                float flicker = 0.92 + 0.08 * sin(_Time.y * 23.0 + uv.x * 5.0);

                float3 col = _MainColor.rgb;
                float alpha = 0.9;

                if (_PatternType < 0.5)
                {
                    // 模式 0：赛博朋克全息巨幕广告牌（科技边框 + 数据块 + 动态光带）
                    float borderX = step(0.95, abs(uv.x - 0.5) * 2.0);
                    float borderY = step(0.92, abs(uv.y - 0.5) * 2.0);
                    float border = max(borderX, borderY);

                    float2 grid = floor(float2(uv.x * 8.0, uv.y * 14.0 + floor(t * 0.5)));
                    float block = step(0.58, hash21(grid));
                    float bar = smoothstep(0.15, 0.0, abs(frac(uv.y - t * 0.25) - 0.5));

                    col = lerp(_MainColor.rgb * 0.35, _AccentColor.rgb, block * 0.75);
                    col += _MainColor.rgb * (border * 1.4 + bar * 0.8);
                    alpha = saturate(0.28 + block * 0.45 + border * 0.7 + bar * 0.3);
                }
                else if (_PatternType < 1.5)
                {
                    // 模式 1：急弯全息流动转向箭头 (>>>)
                    float2 p = uv;
                    float chevron = frac(p.x * 3.0 - t * 1.4 + abs(p.y - 0.5) * 1.6);
                    float arrow = smoothstep(0.35, 0.42, chevron) * smoothstep(0.75, 0.68, chevron);
                    float edgeFade = smoothstep(0.0, 0.1, p.y) * smoothstep(1.0, 0.9, p.y);
                    col = lerp(_MainColor.rgb, _AccentColor.rgb, step(0.5, frac(p.x * 3.0 - t * 1.4)));
                    alpha = arrow * edgeFade * 0.95;
                }
                else
                {
                    // 模式 2：赛道护栏/隧道流光灯带
                    float pulse = 0.65 + 0.35 * sin(uv.x * 12.0 - t * 4.0);
                    col = lerp(_MainColor.rgb, _AccentColor.rgb, 0.5 + 0.5 * sin(uv.x * 3.0 - t));
                    col *= pulse;
                    alpha = 0.95;
                }

                return half4(col * scan * flicker, alpha);
            }
            ENDHLSL
        }
    }
}