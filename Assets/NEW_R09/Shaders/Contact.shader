Shader "VRRacing/NewR09/Contact"
{
 SubShader {
 Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Transparent-425" "RenderType"="Transparent" "IgnoreProjector"="True"}
 Pass{
 Blend DstColor Zero
 ZWrite Off Cull Off Offset -1,-1
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_instancing
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 struct A{float4 p:POSITION;float2 uv:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID};
 struct B{float4 p:SV_POSITION;float2 uv:TEXCOORD0;UNITY_VERTEX_OUTPUT_STEREO};
 B vert(A a){B b;UNITY_SETUP_INSTANCE_ID(a);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(b);
 b.p=TransformObjectToHClip(a.p.xyz);b.uv=a.uv*2-1;return b;}
 half4 frag(B b):SV_Target{
  float2 w=abs(b.uv);float2 g=w*w;
  float core=1-smoothstep(.15,1,dot(g,g));
  float2 delta=(w-float2(.625,.58))*float2(6.3,7.6);
  float tyre=exp2(-dot(delta,delta)*1.2);
  return half4(1-core*float3(.47,.435,.38)-tyre*.24,1);
 }
 ENDHLSL
 }
 }
}
