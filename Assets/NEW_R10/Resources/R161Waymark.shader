Shader "VRRacing/R161/Waymark" {
 Properties{
   _Sheet("Route symbols",2D)="black"{}
   _Bypass("Continuous mode",Float)=0
 }
 SubShader{
  Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
  Pass{
   Tags{"LightMode"="SRPDefaultUnlit"}
   ZWrite On Cull Back
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_instancing
   #include "../../NEW_R08/Shaders/Nocturne.hlsl"
   TEXTURE2D(_Sheet);SAMPLER(sampler_Sheet);
   CBUFFER_START(UnityPerMaterial)
    float _Bypass;
   CBUFFER_END
   struct A{float4 v:POSITION;float3 uv:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID};
   struct B{float4 clip:SV_POSITION;float3 uv:TEXCOORD0;float3 p:TEXCOORD1;UNITY_VERTEX_OUTPUT_STEREO};
   B vert(A i){
    B o;UNITY_SETUP_INSTANCE_ID(i);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.p=TransformObjectToWorld(i.v.xyz);o.clip=TransformWorldToHClip(o.p);o.uv=i.uv;return o;
   }
   half4 frag(B i):SV_Target{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    float2 q=saturate(i.uv.xy);
    float row=i.uv.z;
    float3 accent=row<.5?float3(.026,.773,1.26):row<1.5?float3(.88,.94,1):float3(1.37,.485,.053);
    float2 uv=float2(q.x,(3-row+q.y-(row>1.5?_Bypass:0))*.25);
    float ink=SAMPLE_TEXTURE2D(_Sheet,sampler_Sheet,uv).r;
    float2 sd=min(q,1-q)*float2(3,1);
    float d=min(sd.x,sd.y);
    float px=max(.001,fwidth(d));
    float rim=saturate(.5+(.007-abs(d-.031))/px);
    float foot=1-smoothstep(.04,.04+px,q.y);
    float stripe=1-smoothstep(.025,.025+px,1-q.y);
    float3 base=float3(.004,.010,.019)+accent*(.017+.049*q.y);
    float3 color=lerp(base,accent,foot*.94+stripe*.75+rim*.35);
    float neutral=step(.28,q.x)*(1-step(.707,q.x));
    color=lerp(color,lerp(accent,float3(.985,1.03,1.04),neutral*.78),ink);
    float3 delta=GetCameraPositionWS()-i.p;
    return display8(air8(color,route(i.p),dir8(normalize(delta)),length(delta)),1);
   }
   ENDHLSL
  }
 }
}
