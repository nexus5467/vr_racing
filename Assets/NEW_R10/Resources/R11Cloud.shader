Shader "VRRacing/R11/Cloud"
{
 SubShader{
  Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Transparent-99"}
  Pass{
   Cull Off ZWrite Off ZTest LEqual Blend SrcAlpha OneMinusSrcAlpha
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   float4 _R11Wet;
   struct V {float4 clip:SV_POSITION;float3 dir:TEXCOORD0;};
   V vert(float4 p:POSITION){
    V o;o.dir=p.xyz;
    o.clip=TransformWorldToHClip(p.xyz*8+GetCameraPositionWS());
    o.clip.z=UNITY_RAW_FAR_CLIP_VALUE*o.clip.w;
    return o;
   }
   float h(float2 x){
    float3 v=frac(x.xyx*float3(.1031,.103,.0973));
    v+=dot(v,v.yzx+33.3);
    return frac((v.x+v.y)*v.z);
   }
   float soft(float2 u){
    float2 b=floor(u);float2 f=frac(u);f=f*f*(3-2*f);
    return lerp(lerp(h(b),h(b+float2(1,0)),f.x),lerp(h(b+float2(0,1)),h(b+1),f.x),f.y);
   }
   half4 frag(V i):SV_Target{
    float3 d=normalize(i.dir);
    float2 p=3.4*d.xz/(.28+max(0,d.y))+_Time.y*float2(.048,-.023);
    float n=.55*soft(p)+.27*soft(p*2.13)+.13*soft(p*4.31);
    if(_R11Wet.w<.5)n+=.05*soft(p*8.91);
    float3 sky=lerp(float3(.155,.225,.297),float3(.62,.71,.76),saturate(n*1.32-.18));
    sky=lerp(float3(.53,.61,.68),sky,smoothstep(.015,.43,d.y));
    return half4(sky,.96*_R11Wet.x);
   }
   ENDHLSL
  }
 }
}
