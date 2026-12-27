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
   float4 _R11Wet,_R170Water;
   float4 _R144Sky,_R144Bounce;
   struct A {float3 pos:POSITION;float2 uv:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID};
   struct V {float4 clip:SV_POSITION;float3 data:TEXCOORD0;UNITY_VERTEX_OUTPUT_STEREO};
   V vert(A input){
    V o=(V)0;UNITY_SETUP_INSTANCE_ID(input);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    float3 seed=input.pos;float2 uv=input.uv;
    float odds=frac(dot(seed,float3(19.17,7.31,13.1)));
    float density=lerp(.39,1,_R11Wet.x)*lerp(1,.61,_R11Wet.w);
    if(odds>density||_R11Wet.x<.001){o.clip=float4(-3,-3,0,1);return o;}
    // Wrap a fixed world lattice around the common head centre. No eye-dependent
    // respawn and no roll of the precipitation with head motion.
    float3 centre=GetObjectToWorldMatrix()._m03_m13_m23;
    float3 box=float3(32,14,32);
    float3 wind=float3(1.4+2.3*_R11Wet.x,-12-6*seed.x,1.2);
    float3 ray=(frac(seed+(wind*_Time.y-centre)/box)-.5)*box;
    float d=length(ray);
    float3 drift=wind-float3(_R170Water.z,0,_R170Water.w)*.63;
    float3 side=cross(ray,drift);
    side*=rsqrt(dot(side,side)+.001);
    float3 p=centre+ray+drift*(uv.y-.5)*(.011+.006*seed.z);
    p+=side*(uv.x-.5)*max(.012,d*.00172);
    o.clip=TransformWorldToHClip(p);
    float fade=smoothstep(2.65,4.7,d)*(1-smoothstep(13,16,d))*(1-smoothstep(5.8,7,abs(ray.y)));
    o.data=float3(uv,fade*saturate((density-odds)*20));
    return o;
   }
   half4 frag(V i):SV_Target{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    float2 t=i.data.xy*2-1;
    half3 silver=clamp(float3(.88,.94,1)*_R144Sky.rgb+_R144Bounce.rgb,.105,.8);
    return half4(silver,(.105+.19*_R11Wet.x)*i.data.z*saturate(1-dot(t,t)));
   }
   ENDHLSL
  }
 }
}
