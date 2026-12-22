Shader "VRRacing/NewR08/Glass" {
 SubShader{
 Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Transparent-50" "RenderType"="Transparent"}
 Pass{
 Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
 HLSLPROGRAM
 #pragma target 3.5
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_instancing
 #include "Nocturne.hlsl"
 struct App {float4 v:POSITION;float3 normal:NORMAL;UNITY_VERTEX_INPUT_INSTANCE_ID};
 struct V {float4 clip:SV_POSITION;float3 world:TEXCOORD0;float3 normal:TEXCOORD1;UNITY_VERTEX_OUTPUT_STEREO};
 V vert(App i){
  V o;UNITY_SETUP_INSTANCE_ID(i);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
  o.world=TransformObjectToWorld(i.v.xyz);o.clip=TransformWorldToHClip(o.world);
  o.normal=TransformObjectToWorldNormal(i.normal);return o;
 }
 half4 frag(V i):SV_Target{
  UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
  float3 view=normalize(GetCameraPositionWS()-i.world);
  float edge=pow(1-saturate(abs(dot(normalize(i.normal),view))),4);
  return display8(float3(.155,.41,.56),.026+.13*edge);
 }
 ENDHLSL
 }
 }
}
