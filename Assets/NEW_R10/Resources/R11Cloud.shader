Shader "VRRacing/R11/Cloud"
{
 SubShader{
  Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Transparent-99" "DisableBatching"="True"}
  Pass{
   Cull Off ZWrite Off ZTest LEqual Blend SrcAlpha OneMinusSrcAlpha
   HLSLPROGRAM
   #pragma target 3.5
   #pragma multi_compile_instancing
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   float4 _R11Wet,_R146Journey,_R171Night;
   struct A {float4 p:POSITION;UNITY_VERTEX_INPUT_INSTANCE_ID};
   struct V {float4 clip:SV_POSITION;float3 dir:TEXCOORD0;UNITY_VERTEX_OUTPUT_STEREO};
   V vert(A input){
    V o;UNITY_SETUP_INSTANCE_ID(input);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    float4 p=input.p;o.dir=p.xyz;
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
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    float3 d=normalize(i.dir);
    float2 p=3.4*d.xz/(.28+max(0,d.y))+_Time.y*float2(.048,-.023);
    float n=.55*soft(p)+.27*soft(p*2.13);
    if(_R11Wet.w<.5)n+=.13*soft(p*4.31)+.05*soft(p*8.91);
    else n+=.09;
    float3 sky=lerp(float3(.155,.225,.297),float3(.62,.71,.76),saturate(n*1.32-.18));
    sky=lerp(float3(.53,.61,.68),sky,smoothstep(.015,.43,d.y));
    // Retain dusk on the bridge. Never bring the noon sky into the sea portal.
    float dark=saturate(_R146Journey.x*.72+_R146Journey.y+_R146Journey.z+_R146Journey.w);
    sky*=lerp(float3(.67,.72,.80),float3(.15,.18,.27),dark);
    float a=saturate(_R11Wet.x*1.47);
    float3 night=lerp(float3(.043,.07,.135),float3(.004,.012,.046),smoothstep(0,.49,d.y));
    night*=.49+n*.83;
    night+=float3(.11,.032,.044)*saturate(.91-d.y*3)*(.18+.72*soft(d.xz*5));
    return half4(lerp(sky,night,_R171Night.x),lerp(.985*a,1,_R171Night.x));
   }
   ENDHLSL
  }
 }
}
