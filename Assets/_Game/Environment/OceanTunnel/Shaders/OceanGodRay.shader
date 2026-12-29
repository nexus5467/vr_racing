// 水下星辉体积光柱着色器 v2（URP 14 + OpenXR SPSI 立体渲染）
// 柔边星月散射光束：仅在浅中层水体可见，随深度指数衰减并在岩洞入口（y <= -88m / x <= -7520）前彻底消隐，
// 杜绝深渊漆黑海盆中出现违和的“白天太阳光柱”。
Shader "VRRacing/OceanGodRay"
{
    Properties
    {
        _Color ("Starlight Beam Color", Color) = (0.30, 0.48, 0.82, 1)
        _Intensity ("Intensity", Range(0, 2.0)) = 0.16
        _EdgeFadePower ("Soft Edge Fresnel Power", Range(0.5, 5.0)) = 2.1
        _Speed ("Shimmer Speed", Float) = 0.35
        _FadeTopY ("Beam Full Depth Y", Float) = -12.0
        _FadeZeroY ("Beam Zero Depth Y", Float) = -88.0
        _FadeZeroX ("Beam Zero X (Cave Entrance)", Float) = -7520.0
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
                float _FadeTopY;
                float _FadeZeroY;
                float _FadeZeroX;
            CBUFFER_END

            // R14.51. One shared undersea direction for both eyes.
            float _R160Quality;
            float4 _R190Plume, _R145Scatter;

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
                float2 water : TEXCOORD3;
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
                // Waves stay in the water as the car or headset turns.
                float2 lane=pos.positionWS.xz+float2(-.28,.39)*pos.positionWS.y;
                float t=_Time.y*_Speed;
                o.water=float2(dot(lane,float2(.098,.054))+t*.77,
                               dot(lane,float2(-.057,.129))-t*.56);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                // 随深度指数衰减并在岩洞入口前彻底消隐（深渊与岩洞内不再出现上方光柱）
                float depthFade = smoothstep(_FadeZeroY, _FadeTopY, i.positionWS.y);
                float caveMask  = smoothstep(_FadeZeroX, _FadeZeroX + 320.0, i.positionWS.x);
                float envMask   = depthFade * depthFade * caveMask;
                if (envMask <= 0.001)
                    return half4(0.0, 0.0, 0.0, 0.0);

                // R14.37. The exposure is exactly zero outside the original
                // smoothstep support. Resolve the eye before this early out.
                float3 delta = GetCameraPositionWS() - i.positionWS;
                float dist2 = dot(delta,delta);
                UNITY_BRANCH if(dist2 <= 196.0 || dist2 >= 144400.0)
                    return half4(0.0,0.0,0.0,0.0);
                float3 n = normalize(i.normalWS);
                float3 v = normalize(delta);
                // 边缘柔化：越靠近圆柱/锥体侧边越透明，完全没有纸片边缘感
                float facing = pow(abs(dot(n, v)), _EdgeFadePower);

                // 顶部向底部平滑渐弱，避免底部切平生硬
                float vertFade = smoothstep(0.0, 0.25, i.uv.y) * (1.0 - smoothstep(0.75, 1.0, i.uv.y));

                // 缓慢水波光柱闪烁条纹
                float t = _Time.y * _Speed;
                float streak = 0.62 + 0.38 * sin(i.uv.x * 18.84 + t + sin(i.positionWS.x * 0.03))
                             * (0.75 + 0.25 * cos(i.uv.x * 12.56 - t * 0.7));

                // 近相机渐隐（防止贴脸过曝）+ 远景雾化衰减
                float dist = sqrt(dist2);
                float nearFade = smoothstep(14.0, 38.0, dist);
                float farFade  = 1.0 - smoothstep(160.0, 380.0, dist);

                // Break up the broad even cone with soft world-space shafts.
                // The original depth cutoff remains authoritative.
                float3 hue=_Color.rgb;
                UNITY_BRANCH if(_R160Quality>.5)
                {
                    float shafts=.5+.25*sin(i.water.x)+.25*sin(i.water.y);
                    streak*=.69+.64*shafts*shafts;
                    float toward=saturate(dot(-v,_R190Plume.xyz));
                    float scatter=toward*toward*_R190Plume.w;
                    hue*=lerp(float3(.52,.88,1.01),float3(1,.99,.98),depthFade);
                    hue+=_R145Scatter.rgb*(.63*scatter);
                }
                float alpha = saturate(facing * vertFade * streak * nearFade * farFade * envMask * _Intensity);
                return half4(hue, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
