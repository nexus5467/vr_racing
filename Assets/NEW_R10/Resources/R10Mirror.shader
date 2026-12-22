Shader "VRRacing/NewR10/RearGlass" {
 Properties{_View("Camera",2D)="black"{} _Live("Powered",Float)=0}
 SubShader{
  Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
  Pass{
   Cull Off ZWrite On
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex R10Vert
   #pragma fragment frag
   #include "../Shaders/Light.hlsl"
   TEXTURE2D(_View);SAMPLER(sampler_View);
   CBUFFER_START(UnityPerMaterial)
   float4x4 _BodyLocal;
   float _Live;
   CBUFFER_END
   half4 frag(R10Data i):SV_Target{
    float3 q=mul(_BodyLocal,float4(i.ws,1)).xyz;
    bool side=abs(q.x)>.7;
    float u=side?(q.x-(q.x<0?-.960:.974))/.179:(q.x-.0029)/.199;
    float v=side?(q.y-.9595)/.136:(q.y-1.0952)/.0485;
    float2 uv=.5+float2(u,v);
    uv.x=.5-(side?.318:.615)*u-(side?sign(q.x)*.303:0);
    uv.y=.535+(side?.725:.582)*v;
    float3 cam=SAMPLE_TEXTURE2D(_View,sampler_View,saturate(uv)).rgb;
    float rim=smoothstep(.38,.524,max(abs(u),abs(v)));
    float3 col=lerp(float3(.014,.023,.041),cam*float3(.71,.798,.84),_Live);
    return half4(col*(1-.4*rim)+float3(.007,.015,.022)*saturate(v+.76),1);
   }
   ENDHLSL
  }
 }
}
