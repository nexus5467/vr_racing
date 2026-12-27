Shader "VRRacing/Exhibits/R177 reflected fleet"
{
 SubShader{
  Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque"}
  Pass{
   Cull Off ZWrite On ZTest LEqual
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma target 3.5
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   float4 _R176Observer,_R177Colour;float _R176Face;
   struct App {float3 p:POSITION;float3 n:NORMAL;float2 uv:TEXCOORD0;};
   struct V {float4 pos:SV_POSITION;float3 n:TEXCOORD0;float3 world:TEXCOORD1;float3 p:TEXCOORD2;float2 uv:TEXCOORD3;};
   V vert(App i){
    V o;o.p=i.p;o.world=TransformObjectToWorld(i.p);o.n=TransformObjectToWorldNormal(i.n);o.uv=i.uv;
    float3 rel=o.world-_R176Observer.xyz;
    float3 d=_R176Face<1.5?rel.zyx:(_R176Face<3.5?rel.xzy:rel);
    d.z*=frac(.5*_R176Face)>.25?-1:1;
    #if UNITY_UV_STARTS_AT_TOP
    d.y=-d.y;
    #endif
    #if UNITY_REVERSED_Z
    o.pos=float4(d.xy*.872,.05,d.z);
    #else
    o.pos=float4(d.xy*.872,d.z-.10,d.z);
    #endif
    return o;
   }
   half4 frag(V i):SV_Target{
    float3 eye=_R176Observer.xyz-i.world;
    float3 v=SafeNormalize(eye),n=SafeNormalize(i.n);
    n*=dot(n,v)<0?-1:1;
    float up=saturate(.4+.6*n.y);
    float3 r=reflect(-v,n);
    float edge=1-saturate(dot(v,n));
    float key=exp2(-6*abs(r.y-.67));
    float3 tint=_R177Colour.rgb;
    float lit=.52+.55*_R177Colour.w;
    float3 c=tint*(.27+.62*up)*lit;
    float3 highlight=float3(.94,.90,.81)*(.032+.205*key)*lit;
    c+=highlight+float3(.12,.19,.31)*edge*edge;
    float high=i.uv.y>3.5&&i.uv.y<5.6?.923:.846;
    bool canopy=i.uv.y<8.5&&i.uv.y>.5&&i.p.y>high&&abs(n.y)<.73;
    if(i.uv.x>3.5)c=float3(.017,.022,.031)*up;
    else if(i.uv.x>2.5||canopy)c=float3(.021,.043,.073)+highlight*.52;
    else if(i.uv.x>1.5)c=float3(.017,.019,.024)+highlight*.21;
    c*=.26+.74*smoothstep(.035,.38,i.p.y);
    return half4(c,min(.91,length(eye)/42));
   }
   ENDHLSL
  }
 }
}
