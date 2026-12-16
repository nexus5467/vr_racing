Shader "Custom/URP/VoidRiftCore"
{
    Properties
    {
        [HDR] _CoreColor ("Core Dark Color", Color) = (0.04, 0.01, 0.08, 1)
        [HDR] _NebulaColor1 ("Nebula Magenta", Color) = (1.6, 0.25, 1.4, 1)
        [HDR] _NebulaColor2 ("Nebula Cyan-Violet", Color) = (0.5, 0.7, 2.2, 1)
        [HDR] _RimColor ("Rim Glow Color", Color) = (1.2, 0.3, 1.8, 1)
        _NoiseScale ("Nebula Scale", Float) = 3.5
        _ScrollSpeed ("Nebula Speed", Float) = 0.35
        _StarDensity ("Star Density", Float) = 28.0
        _RimPower ("Rim Power", Range(0.5, 8.0)) = 2.6
        _SoftEdge ("Edge Softness", Range(0.01, 0.5)) = 0.15
    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Back

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 viewDirWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                float3 positionOS : TEXCOORD3;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _CoreColor;
                half4 _NebulaColor1;
                half4 _NebulaColor2;
                half4 _RimColor;
                float _NoiseScale;
                float _ScrollSpeed;
                float _StarDensity;
                float _RimPower;
                float _SoftEdge;
            CBUFFER_END

            // 简单哈希与价值噪声
            float hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float noise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = hash21(i);
                float b = hash21(i + float2(1.0, 0.0));
                float c = hash21(i + float2(0.0, 1.0));
                float d = hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float fbm(float2 p)
            {
                float v = 0.0;
                float amp = 0.5;
                for (int i = 0; i < 4; i++)
                {
                    v += amp * noise(p);
                    p = p * 2.03 + float2(1.7, 9.2);
                    amp *= 0.5;
                }
                return v;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                // 顶点微弱呼吸起伏
                float pulse = sin(_Time.y * 2.5 + IN.positionOS.y * 6.0) * 0.015;
                float3 pos = IN.positionOS.xyz * (1.0 + pulse);

                VertexPositionInputs posInputs = GetVertexPositionInputs(pos);
                OUT.positionHCS = posInputs.positionCS;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.viewDirWS = GetWorldSpaceNormalizeViewDir(posInputs.positionWS);
                OUT.uv = IN.uv;
                OUT.positionOS = IN.positionOS.xyz;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 N = normalize(IN.normalWS);
                float3 V = normalize(IN.viewDirWS);
                float ndotv = saturate(dot(N, V));
                float fresnel = pow(1.0 - ndotv, _RimPower);

                // 利用球面坐标与时间生成多层星云流动
                float2 flowUV = IN.positionOS.xy * _NoiseScale + float2(_Time.y * _ScrollSpeed, -_Time.y * _ScrollSpeed * 0.7);
                float n1 = fbm(flowUV);
                float n2 = fbm(flowUV * 1.6 - float2(_Time.y * _ScrollSpeed * 0.5, _Time.y * 0.2));

                // 内部闪烁星点
                float2 starGrid = floor(IN.positionOS.xy * _StarDensity);
                float starSeed = hash21(starGrid);
                float twinkle = sin(_Time.y * (3.0 + starSeed * 6.0) + starSeed * 6.28) * 0.5 + 0.5;
                float starMask = step(0.965, starSeed) * twinkle * smoothstep(0.2, 0.8, ndotv);

                // 颜色混合
                half3 col = _CoreColor.rgb;
                col = lerp(col, _NebulaColor1.rgb, smoothstep(0.35, 0.85, n1) * 0.75);
                col = lerp(col, _NebulaColor2.rgb, smoothstep(0.45, 0.9, n2) * 0.55);
                col += _NebulaColor2.rgb * starMask * 1.8;
                col += _RimColor.rgb * fresnel * 1.3;

                // 边缘柔化防止硬边
                float alpha = smoothstep(0.0, _SoftEdge, ndotv);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}