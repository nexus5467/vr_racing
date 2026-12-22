Shader "VRRacing/R13/Rear glass"
{
 Properties{_View("Rear view",2D)="black"{} _Live("Ready",Float)=0}
 SubShader{
  Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+20" "DisableBatching"="True"}
  Pass{
   Cull Off ZWrite On Offset -2,-2
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_instancing
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   TEXTURE2D(_View);SAMPLER(sampler_View);
   CBUFFER_START(UnityPerMaterial)
   float _Live;
   CBUFFER_END
   struct V{float4 clip:SV_POSITION;float2 uv:TEXCOORD0;UNITY_VERTEX_OUTPUT_STEREO};
   struct InData{float4 pos:POSITION;float2 uv:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID};
   V vert(InData i){
    V o;UNITY_SETUP_INSTANCE_ID(i);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.clip=TransformObjectToHClip(i.pos.xyz);o.uv=i.uv;return o;
   }
   half4 frag(V i):SV_Target{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    half3 rgb=SAMPLE_TEXTURE2D(_View,sampler_View,saturate(i.uv)).rgb;
    return half4(lerp(half3(.015,.028,.044),rgb*half3(.71,.805,.862)+half3(.004,.008,.011),_Live),1);
   }
   ENDHLSL
  }
 }
}
