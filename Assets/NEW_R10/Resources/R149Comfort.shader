Shader "VRRacing/R149/Comfort" {
 Properties{_Fade("Coverage",Float)=0 _Vignette("Vignette",Float)=0}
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
    float _Vignette;
   CBUFFER_END
   struct A {float4 p:POSITION;UNITY_VERTEX_INPUT_INSTANCE_ID};
   struct V {float4 clip:SV_POSITION;UNITY_VERTEX_OUTPUT_STEREO};
   V vert(A i){
    V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.clip=float4(i.p.xy,UNITY_NEAR_CLIP_VALUE,1);return o;
   }
   half4 frag(V i):SV_Target{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    // Locomotion comfort vignette: darken the periphery while the virtual
    // origin moves, never the centre the visitor is looking at.
    float2 uv=i.clip.xy*_ScaledScreenParams.zw-1;
    float r=length(uv);
    float vig=saturate(_Vignette)*smoothstep(.42f,1.02f,r);
    return half4(.001,.002,.004,saturate(max(_Fade,vig)));
   }
   ENDHLSL
  }
 }
}
