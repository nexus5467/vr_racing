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

            float waterRipple(float2 uv, float t)
            {
                float w1 = sin(uv.x * 5.2 + t * 0.9 + sin(uv.y * 4.3 - t * 0.6));
                float w2 = sin(uv.y * 6.4 - t * 0.8 + sin(uv.x * 4.7 + t * 0.7));
                return saturate(0.5 + 0.25 * (w1 + w2));
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 d = normalize(i.dir);
                float y = d.y;
                float dep = saturate(_Depth);
                float t = _Time.y;

                float3 topC = lerp(_ShallowTop.rgb,    _DeepTop.rgb,    dep);
                float3 midC = lerp(_ShallowMid.rgb,    _DeepMid.rgb,    dep);
                float3 botC = lerp(_ShallowBottom.rgb, _DeepBottom.rgb, dep);

                // 丝滑无折痕垂直水色过渡（smoothstep 保证 y=0 处导数连续，彻底消除水平分界线！）
                float upT = smoothstep(-0.10, 0.78, y);
                float dnT = smoothstep(0.08, -0.72, y);
                float3 col = lerp(midC, topC, upT);
                col = lerp(col, botC, dnT);

                // 1) 头顶星月夜海斯涅尔折光窗（Snell's Window）：冷银星辉 + 极克制的星河粉紫边缘微晕
                //    随 _Depth 平滑消散，抵达岩洞/深渊前彻底归零（不再出现白天大太阳）
                float starWindowFade = pow(saturate(1.0 - dep * 1.15), 2.2);
                if (starWindowFade > 0.001 && y > -0.15)
                {
                    float3 starZenithDir = normalize(float3(-0.20, 0.94, 0.25));
                    float sd = saturate(dot(d, starZenithDir));
                    float2 domeUV = d.xz / max(y + 0.28, 0.28);
                    float rip = waterRipple(domeUV * 1.6, t * 0.45);
                    float snellCore = pow(sd, 9.0) * (0.65 + 0.45 * rip);
                    float snellHalo = pow(sd, 2.6) * (0.30 + 0.25 * rip);
                    // 外围环形微弱粉紫余晖呼应桥面宇宙行星环，主体保持写实深海冷银蓝
                    float rimRing = pow(sd, 2.2) * (1.0 - pow(sd, 6.0));
                    float3 windowCol = _SunGlowColor.rgb * (snellCore * 0.72 + snellHalo * 0.36)
                                     + _CosmicRimTint.rgb * rimRing * (0.28 + 0.22 * rip);
                    col += windowCol * _SunGlowStrength * starWindowFade;
                }

                // 2) 缓慢微弱的星辉水下散射光幕（进岩洞前彻底归零）
                float curtainFade = pow(saturate(1.0 - dep * 1.25), 2.0);
                if (curtainFade > 0.001 && y > -0.05)
                {
                    float az = atan2(d.z, d.x);
                    float slant = az + y * 0.65;
                    float ray1 = pow(saturate(sin(slant * 7.0 + t * 0.16) * 0.5 + 0.5), 4.0);
                    float ray2 = pow(saturate(sin(slant * 13.0 - t * 0.13 + 1.4) * 0.5 + 0.5), 5.0);
                    float rayMask = smoothstep(-0.05, 0.48, y) * (1.0 - smoothstep(0.68, 0.98, y));
                    float rays = (ray1 * 0.65 + ray2 * 0.45) * rayMask * _RayStrength * curtainFade;
                    col += lerp(_SunGlowColor.rgb, float3(0.14, 0.24, 0.48), dep) * rays * 0.28;
                }

                // 3) 水平线附近高斯柔和融向水雾色，零分界线
                float horizBlend = exp(-y * y * 24.0);
                col = lerp(col, midC, horizBlend * 0.60);

                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
