// 远景山脊 / 树林 / 石柱：无阴影、无碰撞的雾化剪影材质。
// 只做低频明暗和大块面变化，避免 VR 里出现高频闪烁。
Shader "VRRacing/DistantRidge"
{
    Properties
    {
        _BaseColor ("Base", Color) = (0.11, 0.15, 0.16, 1)
        _TopColor ("Top", Color) = (0.22, 0.29, 0.30, 1)
        _SunDir ("Sun Direction", Vector) = (0.6424, 0.7660, -0.0224, 0)
        _BaseY ("Height Origin", Float) = -33
        _HeightScale ("Height Scale", Float) = 140
        _Shade ("Side Shade", Range(0, 1)) = 0.72
        _Mottle ("Mottle", Range(0, 1)) = 0.12
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
        }
        Cull Off
        ZWrite On
        ZTest LEqual
        LOD 100

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            // 单通道实例化立体渲染（OpenXR m_renderMode = SinglePassInstanced）
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float fogCoord : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _TopColor;
                float4 _SunDir;
                float _BaseY;
                float _HeightScale;
                float _Shade;
                float _Mottle;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.fogCoord = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                float3 n = normalize(i.normalWS);
                float3 v = SafeNormalize(GetCameraPositionWS() - i.positionWS);
                if (dot(n, v) < 0.0) n = -n;   // Cull Off，双面受光

                float ndl = saturate(dot(n, normalize(_SunDir.xyz))) * 0.5 + 0.5;
                float h = saturate((i.positionWS.y - _BaseY) / max(_HeightScale, 1.0));
                float3 col = lerp(_BaseColor.rgb, _TopColor.rgb, pow(h, 0.8));
                col *= lerp(_Shade, 1.06, ndl);

                // 低频大块面斑驳（几十米级），不引入高频细节
                float m = 0.5 + 0.5 * sin(i.positionWS.x * 0.0055 + sin(i.positionWS.z * 0.0038) * 2.0);
                m = lerp(m, 0.5 + 0.5 * sin(i.positionWS.z * 0.009 + i.positionWS.x * 0.002), 0.35);
                col *= lerp(1.0 - _Mottle, 1.0 + _Mottle, m);

                col = MixFog(col, i.fogCoord);
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
