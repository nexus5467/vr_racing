// 独立海底生态球天空盒 v2.1（URP 14 + OpenXR SPSI 立体渲染）
// 真实光学深海质感：丝滑无折痕垂直水色渐变 + 动态水面斯涅尔折光亮斑 + 缓慢扫动的丁达尔水下光幕，
// 随 _Depth (0=-48m 阳光中层 ~ 1=-102m 深渊海盆) 动态平滑沉入深海。
Shader "VRRacing/OceanUnderwaterSky"
{
    Properties
    {
        _Depth ("Depth Factor 0 MidSea 1 Abyss", Range(0, 1)) = 0
        _ShallowTop ("MidSea Sunlit Top", Color) = (0.14, 0.72, 0.90, 1)
        _ShallowMid ("MidSea Mid Water (matches Fog)", Color) = (0.045, 0.34, 0.58, 1)
        _ShallowBottom ("MidSea Deep Floor", Color) = (0.012, 0.10, 0.22, 1)
        _DeepTop ("Abyss Top", Color) = (0.022, 0.12, 0.28, 1)
        _DeepMid ("Abyss Mid Water (matches Fog)", Color) = (0.008, 0.036, 0.105, 1)
        _DeepBottom ("Abyss Floor", Color) = (0.002, 0.010, 0.032, 1)
        _SunGlowColor ("Underwater Sun Window Color", Color) = (0.58, 0.96, 1.0, 1)
        _SunGlowStrength ("Underwater Sun Window Strength", Range(0, 2.5)) = 1.15
        _RayStrength ("Volumetric Light Curtain Strength", Range(0, 1.5)) = 0.42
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

                // 1) 头顶动态水下斯涅尔亮斑（Snell's Window）+ 水面波纹折光
                float3 sunDir = normalize(float3(-0.22, 0.93, 0.28));
                float sd = saturate(dot(d, sunDir));
                float2 domeUV = d.xz / max(y + 0.25, 0.25);
                float rip = waterRipple(domeUV * 1.4, t * 0.65);
                float snellCore = pow(sd, 12.0) * (0.75 + 0.45 * rip);
                float snellHalo = pow(sd, 3.2) * (0.35 + 0.25 * rip);
                float sunFade = 1.0 - dep * 0.84;
                col += _SunGlowColor.rgb * (snellCore * 0.9 + snellHalo * 0.45) * _SunGlowStrength * sunFade;

                // 2) 缓慢摆动的深海丁达尔光幕（模拟远景水柱散射光束）
                float az = atan2(d.z, d.x);
                float slant = az + y * 0.65;
                float ray1 = pow(saturate(sin(slant * 7.0 + t * 0.22) * 0.5 + 0.5), 4.0);
                float ray2 = pow(saturate(sin(slant * 13.0 - t * 0.17 + 1.4) * 0.5 + 0.5), 5.0);
                float rayMask = smoothstep(-0.05, 0.48, y) * (1.0 - smoothstep(0.68, 0.98, y));
                float rays = (ray1 * 0.65 + ray2 * 0.45) * rayMask * _RayStrength * (1.0 - dep * 0.75);
                col += lerp(_SunGlowColor.rgb, float3(0.18, 0.62, 0.88), dep) * rays * 0.35;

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
