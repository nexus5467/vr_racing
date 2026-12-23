Shader "VRRacing/R149/Comfort" {
 Properties{_Fade("Coverage",Float)=0}
 SubShader{
  Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Overlay+900" "RenderType"="Transparent"}
  Pass{
   Cull Off ZTest Always ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_instancing
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   CBUFFER_START(UnityPerMaterial)
    float _Fade;
   CBUFFER_END
   struct A {float4 p:POSITION;UNITY_VERTEX_INPUT_INSTANCE_ID};
   struct V {float4 clip:SV_POSITION;UNITY_VERTEX_OUTPUT_STEREO};
   V vert(A i){
    V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.clip=float4(i.p.xy,UNITY_NEAR_CLIP_VALUE,1);return o;
   }
   half4 frag(V i):SV_Target{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    return half4(.001,.002,.004,saturate(_Fade));
   }
   ENDHLSL
  }
 }
}
