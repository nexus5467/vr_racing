Shader "VRRacing/R11/Rain"
{
 SubShader{
  Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Transparent-20" "DisableBatching"="True"}
  Pass{
   Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
   HLSLPROGRAM
   #pragma target 3.5
   #pragma multi_compile_instancing
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   float4 _R11Wet;
   float4 _R144Sky,_R144Bounce;
   struct A {float3 pos:POSITION;float2 uv:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID};
   struct V {float4 clip:SV_POSITION;float3 data:TEXCOORD0;UNITY_VERTEX_OUTPUT_STEREO};
   V vert(A input){
    V o;UNITY_SETUP_INSTANCE_ID(input);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    float3 seed=input.pos;float2 uv=input.uv;
    float3 eye=GetCameraPositionWS();
    float3 box=float3(32,15,32);
    float3 wind=float3(2.8,-14-4*seed.x,1.4);
    float3 ray=(frac(seed+(wind*_Time.y-eye)/box)-.5)*box;
    float d=length(ray);
    float3 p=eye+ray+wind*(uv.y-.5)*.015;
    p+=UNITY_MATRIX_V[0].xyz*(uv.x-.5)*max(.012,d*.00145);
    o.clip=TransformWorldToHClip(p);
    o.data=float3(uv,smoothstep(3,5,d)*(1-smoothstep(13,16,d))*step(.53*_R11Wet.w,seed.y));
    return o;
   }
   half4 frag(V i):SV_Target{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    float2 t=i.data.xy*2-1;
    float daylight=saturate(_R144Bounce.w)*(1-saturate(_R144Sky.w));
    float3 silver=float3(.79,.89,1)*_R144Sky.rgb+_R144Bounce.rgb;
    return half4(silver,.28*daylight*_R11Wet.x*i.data.z*saturate(1-dot(t,t)));
   }
   ENDHLSL
  }
 }
}
