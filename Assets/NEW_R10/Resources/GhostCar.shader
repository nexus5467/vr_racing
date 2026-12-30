Shader "VRRacing/GhostCar"
{
    Properties
    {
        _BaseColor("Base Color", Color) = (0.18, 0.88, 1.0, 0.24)
        _RimColor("Rim Color", Color) = (0.55, 0.96, 1.0, 0.92)
        _Opacity("Proximity", Range(0, 1)) = 1
        _RimPower("Rim Power", Range(0.5, 6.0)) = 2.1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+40" "RenderType"="Transparent" }
        Pass
        {
            Name "GhostHologram"
            Cull Back
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _RimColor;
                half _RimPower;
                half _Opacity;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 panel : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 viewDirWS : TEXCOORD1;
                float2 panel : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = posInputs.positionCS;
                output.panel = input.panel;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.viewDirWS = GetWorldSpaceNormalizeViewDir(posInputs.positionWS);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half3 n = SafeNormalize(input.normalWS);
                half3 v = normalize(input.viewDirWS);
                half ndotv = saturate(abs(dot(n, v)));
                half fresnel = pow(1.0h - ndotv, _RimPower);
                // NEW R14.57. Steady in both eyes. Intersecting the player's
                // car fades the whole shell instead of flashing at the seat.
                half tyres = step(1.5h, input.panel.x) * (1.0h - step(2.5h, input.panel.x));
                half dark = max(tyres, step(2.5h, input.panel.x));
                half3 tint = lerp(_BaseColor.rgb, half3(0.025h, 0.24h, 0.36h), dark);
                half3 col = lerp(tint, _RimColor.rgb, fresnel);
                half alpha = min(0.78h, _BaseColor.a + fresnel * _RimColor.a + 0.08h * tyres);
                return half4(col, alpha * _Opacity);
            }
            ENDHLSL
        }
    }
}
