Shader "VRRacing/NewR08/Halos"
{
 SubShader{
 Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Transparent+40" "RenderType"="Transparent" "DisableBatching"="True"}
 Pass{
 Blend One One ZWrite Off Cull Off
 HLSLPROGRAM
 #pragma target 3.5
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_instancing
 #include "Nocturne.hlsl"
 struct App{float4 v:POSITION;float4 attr:TEXCOORD0;float4 color:COLOR;UNITY_VERTEX_INPUT_INSTANCE_ID};
 struct Out{float4 pos:SV_POSITION;float2 uv:TEXCOORD0;float4 color:TEXCOORD1;UNITY_VERTEX_OUTPUT_STEREO};
 Out vert(App i){
  Out o;UNITY_SETUP_INSTANCE_ID(i);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
  float3 world=TransformObjectToWorld(i.v.xyz);
  float3 vs=TransformWorldToView(world);o.uv=i.attr.xy;
  float depth=-vs.z;
  float intensity=saturate((i.attr.w-depth)/(.46*i.attr.w))*smoothstep(.7,4,depth);
  vs.xy+=o.uv*i.attr.z;
  o.pos=mul(UNITY_MATRIX_P,float4(vs,1));
  o.color=i.color*intensity;
  return o;
 }
 half4 frag(Out i):SV_Target{
  UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
  float r=dot(i.uv,i.uv);
  float power=2.32*exp2(-r*540)+.34*exp2(-r*42)+.098*exp2(-r*6.9);
  return display8(i.color.rgb*power,0);
 }
 ENDHLSL
 }
 }
}
