Shader "VRRacing/R149/Comfort" {
 Properties{_Fade("Coverage",Float)=0
             _Turn("Peripheral shading",Float)=0}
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
    float _Fade, _Turn;
   CBUFFER_END
   struct A {float4 p:POSITION;UNITY_VERTEX_INPUT_INSTANCE_ID};
   struct V {float4 clip:SV_POSITION;float2 tangent:TEXCOORD0;UNITY_VERTEX_OUTPUT_STEREO};
   V vert(A i){
    V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.clip=float4(i.p.xy,UNITY_NEAR_CLIP_VALUE,1);
    // Use the forward ray in each eye's own asymmetric projection.
    // The two eyes share angular radii, independent of target aspect.
    float4 centre=mul(UNITY_MATRIX_P,float4(0,0,-1,1));
    float2 scale=abs(float2(UNITY_MATRIX_P._m00,UNITY_MATRIX_P._m11));
    o.tangent=(i.p.xy*centre.w-centre.xy)/max(scale,.001);
    return o;
   }
   half4 frag(V i):SV_Target{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    float edge=smoothstep(.32,1.40,dot(i.tangent,i.tangent));
    return half4(.001,.002,.004,saturate(max(_Fade,_Turn*edge)));
   }
   ENDHLSL
  }
 }
}
