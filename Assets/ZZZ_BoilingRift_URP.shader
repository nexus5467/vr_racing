Shader "Custom/URP/ZZZ_BoilingRift"
{
    Properties
    {
        _DarkCore ("Dark Core Color", Color) = (0.04, 0.01, 0.11, 1)
        _DeepViolet ("Deep Violet Fill", Color) = (0.16, 0.03, 0.36, 1)
        [HDR] _RimPink ("Rim Neon Pink", Color) = (2.6, 0.35, 2.2, 1)
        [HDR] _RimCyan ("Rim Neon Cyan", Color) = (0.35, 1.8, 3.2, 1)
        [HDR] _RimWhite ("Rim Hot White", Color) = (3.5, 3.2, 4.0, 1)
        _BoilSpeed ("Boil Speed", Float) = 1.35
        _BoilScale ("Blob Cluster Scale", Float) = 3.2
        _RimWidth ("Neon Rim Thickness", Range(0.01, 0.14)) = 0.045
        _RimIntensity ("Neon Rim Intensity", Range(0.5, 3.0)) = 1.65
        _StarDensity ("Star Grid Scale", Float) = 34.0
        _DotPatternScale ("Halftone Dot Scale", Float) = 42.0
    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _DarkCore;
                half4 _DeepViolet;
                half4 _RimPink;
                half4 _RimCyan;
                half4 _RimWhite;
                float _BoilSpeed;
                float _BoilScale;
                float _RimWidth;
                float _RimIntensity;
                float _StarDensity;
                float _DotPatternScale;
            CBUFFER_END

            float2 hash22(float2 p)
            {
                p = float2(dot(p, float2(127.1, 311.7)), dot(p, float2(269.5, 183.3)));
                return frac(sin(p) * 43758.5453123);
            }

            float hash21(float2 p)
            {
                p = frac(p * float2(234.34, 435.345));
                p += dot(p, p + 34.23);
                return frac(p.x * p.y);
            }

            // 平滑并集（融合云团/气泡边界的关键）
            float smin(float a, float b, float k)
            {
                float h = clamp(0.5 + 0.5 * (b - a) / k, 0.0, 1.0);
                return lerp(b, a, h) - k * h * (1.0 - h);
            }

            // 评估沸腾云团的有向距离场（负值在内部，0 在边缘）
            float evalBlobField(float2 p, float t)
            {
                // 主体略微椭圆/起伏的中心团块
                float mainR = 0.24 + 0.025 * sin(atan2(p.y, p.x) * 3.0 + t * 1.4);
                float d = length(p) - mainR;

                // 多个沸腾融合的子团块
                for (int i = 0; i < 10; i++)
                {
                    float fi = float(i);
                    float angle = fi * 0.6283185 + t * (0.35 + 0.12 * sin(fi * 1.7));
                    float orbitR = 0.14 + 0.08 * sin(t * _BoilSpeed + fi * 2.1);
                    float2 center = float2(cos(angle), sin(angle)) * orbitR;
                    center += 0.03 * sin(t * 2.2 + fi * float2(3.1, 4.7));

                    float blobR = 0.065 + 0.045 * sin(t * _BoilSpeed * 1.3 + fi * 2.9);
                    float blobD = length(p - center) - blobR;
                    d = smin(d, blobD, 0.075);
                }

                return d;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                // 始终面向摄像机，避免球体高光穿帮
                float3 centerWS = TransformObjectToWorld(float3(0, 0, 0));
                float3 camRight = UNITY_MATRIX_V[0].xyz;
                float3 camUp = UNITY_MATRIX_V[1].xyz;
                float scaleX = length(UNITY_MATRIX_M[0].xyz);
                float scaleY = length(UNITY_MATRIX_M[1].xyz);

                float2 centeredUV = (IN.uv - 0.5) * 2.0;
                float3 worldPos = centerWS + camRight * (centeredUV.x * scaleX * 0.5) + camUp * (centeredUV.y * scaleY * 0.5);

                OUT.positionHCS = TransformWorldToHClip(worldPos);
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 p = (IN.uv - 0.5);
                float t = _Time.y;

                float d = evalBlobField(p, t);

                // 内部遮罩（1 在裂隙内部，0 在外部）
                float insideMask = smoothstep(0.008, -0.008, d);

                // 霓虹描边遮罩（紧贴 d ≈ 0 的边缘）
                float rimMask = exp(-pow(abs(d) / max(_RimWidth, 0.005), 1.6));

                // 边缘颜色随角度在粉紫、青蓝、局部亮白之间过渡
                float ang = atan2(p.y, p.x);
                float colorWave = sin(ang * 2.0 - t * 1.2) * 0.5 + 0.5;
                half3 rimCol = lerp(_RimPink.rgb, _RimCyan.rgb, colorWave);

                // 局部高光节点（像参考图边缘那些特别亮的白/粉/青光斑）
                float hotSpot = pow(max(0.0, sin(ang * 5.0 + t * 1.9) * cos(ang * 3.0 - t * 1.1)), 8.0) * rimMask;
                rimCol = lerp(rimCol, _RimWhite.rgb, saturate(hotSpot * 1.4));

                // 内部深紫底色 + 柔和紫晕
                float innerGrad = saturate(1.0 + d * 3.2);
                half3 col = lerp(_DarkCore.rgb, _DeepViolet.rgb, innerGrad * 0.65);

                // 内部闪烁星点
                float2 starCell = floor(p * _StarDensity);
                float starRnd = hash21(starCell);
                float2 starLocal = frac(p * _StarDensity) - 0.5;
                float starDist = length(starLocal);
                float twinkle = 0.5 + 0.5 * sin(t * (3.5 + starRnd * 5.0) + starRnd * 6.2831);
                float starCore = smoothstep(0.22, 0.02, starDist) * step(0.955, starRnd) * twinkle;
                half3 starTint = lerp(half3(1.8, 0.5, 2.6), half3(0.6, 1.6, 3.0), frac(starRnd * 17.3));
                col += starTint * starCore * insideMask * 1.6;

                // 局部半调网点（贴近边缘内侧微微透出）
                float2 dotUV = p * _DotPatternScale;
                float2 dotCell = frac(dotUV) - 0.5;
                float dotCircle = smoothstep(0.26, 0.14, length(dotCell));
                float dotZone = smoothstep(-0.14, -0.01, d) * (0.45 + 0.55 * sin(ang * 4.0 + 1.1));
                col += half3(0.45, 0.25, 0.95) * dotCircle * dotZone * insideMask * 0.55;

                // 叠加霓虹描边
                col += rimCol * rimMask * _RimIntensity;

                // 最终透明度：内部实心 + 外围描边衰减
                float outerGlow = exp(-max(d, 0.0) * 28.0) * 0.65;
                float alpha = saturate(insideMask + rimMask * 0.95 + outerGlow);

                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}