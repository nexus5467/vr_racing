Shader "VRRacing/R198/Crimson"
{
    Properties {}
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Geometry" "RenderType"="Opaque"}
        Pass
        {
            Cull Off ZWrite On
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            struct A { float3 pos : POSITION; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 pos : SV_POSITION; float3 world : TEXCOORD0; half4 color : COLOR; UNITY_VERTEX_OUTPUT_STEREO };
            V vert(A a){
                V o;UNITY_SETUP_INSTANCE_ID(a);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos=TransformObjectToHClip(a.pos);
                o.world=TransformObjectToWorld(a.pos);
                o.color=a.color;
                return o;
            }
            half4 frag(V v):SV_Target{
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(v);
                float3 n=normalize(cross(ddy(v.world),ddx(v.world)));
                half light=.72h+.28h*abs(dot(n,normalize(half3(-.6,.63,.43))));
                half3 base=v.color.rgb;
                #if !defined(UNITY_COLORSPACE_GAMMA)
                base=SRGBToLinear(base);
                #endif
                half fog=saturate((distance(GetCameraPositionWS(),v.world)-100)*.0012h);
                return half4(lerp(base*light,half3(.69h,.41h,.28h),fog*.76h),1);
            }
            ENDHLSL
        }
    }
}
