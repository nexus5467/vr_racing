// 水下丁达尔体积光柱着色器（URP 14 + OpenXR SPSI 立体渲染）
// 柔边加法光束 + 掠射角软消隐（绝无硬边穿帮）+ 缓慢流动水波闪烁感 + 深度/距离自适应柔和过渡！
Shader "VRRacing/OceanGodRay"
{
    Properties
    {
        _Color ("Sunbeam Color", Color) = (0.34, 0.88, 1.0, 1)
        _Intensity ("Intensity", Range(0, 2.0)) = 0.28
        _EdgeFadePower ("Soft Edge Fresnel Power", Range(0.5, 5.0)) = 1.9
        _Speed ("Shimmer Speed", Float) = 0.45
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent+10"
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "OceanGodRayPass"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Intensity;
                float _EdgeFadePower;
                float _Speed;
            CBUFFER_END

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
                o.uv         = v.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                float3 n = normalize(i.normalWS);
                float3 v = normalize(_WorldSpaceCameraPos - i.positionWS);
                // 边缘柔化：越靠近圆柱/锥体侧边越透明，完全没有纸片边缘感
                float facing = pow(abs(dot(n, v)), _EdgeFadePower);

                // 顶部向底部平滑渐弱，避免底部切平生硬
                float vertFade = smoothstep(0.0, 0.25, i.uv.y) * (1.0 - smoothstep(0.75, 1.0, i.uv.y));

                // 缓慢水波光柱闪烁条纹
                float t = _Time.y * _Speed;
                float streak = 0.62 + 0.38 * sin(i.uv.x * 18.84 + t + sin(i.positionWS.x * 0.03))
                             * (0.75 + 0.25 * cos(i.uv.x * 12.56 - t * 0.7));

                // 近相机渐隐（防止贴脸过曝）+ 远景雾化衰减
                float dist = length(_WorldSpaceCameraPos - i.positionWS);
                float nearFade = smoothstep(14.0, 38.0, dist);
                float farFade  = 1.0 - smoothstep(160.0, 380.0, dist);

                float alpha = saturate(facing * vertFade * streak * nearFade * farFade * _Intensity);
                return half4(_Color.rgb, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
