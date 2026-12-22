Shader "VRRacing/NewR10/Street" {
 SubShader{
  Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
  Pass{
   Cull Off ZWrite On
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex R10Vert
   #pragma fragment frag
   #pragma multi_compile_fog
   #include "../Shaders/Light.hlsl"
   half4 frag(R10Data i):SV_Target{
    int k=(int)floor(i.uv.x+.01);
    float3 n=normalize(i.n);
    float3 col=float3(.052,.062,.079);
    if(k==0)col=float3(.011,.017,.023);
    if(k==2)col=float3(.067,.093,.105);
    if(k==3)col=float3(.021,.24,.291);
    if(k==4)col=float3(.971,.53,.14);
    if(k==5)col=float3(.603,.112,.044);
    if(k==6)return half4(1,.812,.481,1);
    if(k==7)col=float3(.076,.196,.037);
    if(k==8)col=float3(.314,.395,.396);
    if(k==9)col=float3(.188,.319,.062);
    if(k==10)col=float3(.121,.072,.043);
    if(k==11)col=float3(.026,.09,.055);
    if(k==12)col=float3(.116,.141,.166);
    if(k==13)col=float3(.85,.565,.211);
    if(k==14)return half4(.85,.37,.079,1);
    Light main=GetMainLight();
    float3 c=col*(.71+.60*frac(i.uv.x))*(.62+.28*n.y+.78*saturate(dot(n,main.direction))*main.color)*R10Night();
    float d=distance(i.ws,GetCameraPositionWS());
    c=lerp(c,float3(.22,.33,.42),.47*smoothstep(125,640,d)*(1-_R09Environment.y));
    return half4(MixFog(c,ComputeFogFactor(TransformWorldToHClip(i.ws).z)),1);
   }
   ENDHLSL
  }
 }
}
