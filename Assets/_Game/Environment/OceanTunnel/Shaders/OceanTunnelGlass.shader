// 海底全景透明玻璃隧道着色器 v2（URP 14 + OpenXR SPSI 立体渲染）
// 修复 -50~-102m 深潜后的焦散衰减区间，加入双层色散动态水波焦散 + 水下日光高光条纹 + 冰青菲涅尔折射边，
// 正视依然保持极清通透（不遮挡鱼群、沉船与利维坦），掠射与拱顶充满真实水下玻璃光影质感！
Shader "VRRacing/OceanTunnelGlass"
{
    Properties
    {
        _BaseTint ("Glass Base Tint", Color) = (0.14, 0.64, 0.88, 1)
        _BaseAlpha ("Base Opacity (center)", Range(0.0, 0.4)) = 0.065
        _FresnelColor ("Fresnel Edge Color", Color) = (0.48, 0.94, 1.0, 1)
        _FresnelPower ("Fresnel Power", Range(1.0, 8.0)) = 2.8
        _FresnelAlpha ("Fresnel Opacity", Range(0.0, 0.85)) = 0.46
        _CausticColor ("Caustic Shimmer Color", Color) = (0.62, 0.98, 1.0, 1)
        _CausticStrength ("Caustic Strength", Range(0.0, 2.0)) = 0.55
        _CausticScale ("Caustic Scale", Float) = 0.13
        _CausticSpeed ("Caustic Speed", Float) = 0.65
        _SpecStrength ("Sunlight Specular Strength", Range(0.0, 2.0)) = 0.55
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

        Pass
        {
            Name "OceanGlassForward"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseTint;
                half4 _FresnelColor;
                half4 _CausticColor;
                float _BaseAlpha;
                float _FresnelPower;
                float _FresnelAlpha;
                float _CausticStrength;
                float _CausticScale;
                float _CausticSpeed;
                float _SpecStrength;
            CBUFFER_END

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
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }

            float causticPattern(float2 p, float t)
            {
                float a = sin(p.x * 1.7 + t * 1.1 + sin(p.y * 1.3 - t * 0.7));
                float b = sin(p.y * 2.1 - t * 0.9 + sin(p.x * 1.5 + t * 0.8));
                float c = sin((p.x + p.y) * 1.4 + t * 0.6);
                float v = abs(a + b + c * 0.6) * 0.36;
                return pow(saturate(1.0 - v), 3.6);
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                float3 n = normalize(i.normalWS);
                float3 v = normalize(_WorldSpaceCameraPos - i.positionWS);
                // 翻转法线使其朝向视线一侧，保证内壁高光和菲涅尔物理正确
                if (dot(n, v) < 0.0) n = -n;

                float ndotv = saturate(dot(n, v));
                float fres = pow(saturate(1.0 - ndotv), _FresnelPower);

                // 适配 OCEAN-v3 深度（-10m ~ -105m）：中层 -50m 焦散清晰明快，深渊 -102m 柔和微弱
                float depthFactor = saturate((i.positionWS.y + 108.0) / 72.0);
                float topMask = smoothstep(0.08, 0.78, abs(n.y));
                float t = _Time.y * _CausticSpeed;
                float2 cp = i.positionWS.xz * _CausticScale;

                // 轻微 RGB 色散焦散（真实亚克力厚玻璃折射光感）
                float cR = causticPattern(cp + float2(0.06, 0.02), t) + causticPattern(cp * 1.65 + 4.2, -t * 0.82) * 0.6;
                float cG = causticPattern(cp, t) + causticPattern(cp * 1.65 + 4.2, -t * 0.82) * 0.6;
                float cB = causticPattern(cp - float2(0.06, 0.03), t) + causticPattern(cp * 1.65 + 4.2, -t * 0.82) * 0.6;
                float3 caustRGB = float3(cR, cG, cB) * topMask * (0.22 + 0.78 * depthFactor);

                // 顶部日光透射玻璃高光条纹
                float3 sunDir = normalize(float3(-0.22, 0.93, 0.28));
                float3 hDir = normalize(sunDir + v);
                float spec = pow(saturate(dot(n, hDir)), 36.0) * _SpecStrength * (0.2 + 0.8 * depthFactor);

                float3 col = lerp(_BaseTint.rgb, _FresnelColor.rgb, fres * 0.85);
                col += caustRGB * _CausticColor.rgb * _CausticStrength;
                col += float3(0.68, 0.96, 1.0) * spec;

                float dist = length(_WorldSpaceCameraPos - i.positionWS);
                float distFade = 1.0 - smoothstep(170.0, 420.0, dist);

                float caustLuma = dot(caustRGB, float3(0.3, 0.5, 0.2));
                float alpha = saturate(_BaseAlpha + fres * _FresnelAlpha + caustLuma * _CausticStrength * 0.28 + spec * 0.35)
                            * (0.35 + 0.65 * distFade);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
