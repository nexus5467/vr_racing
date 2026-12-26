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
   #pragma multi_compile_instancing
   #include "../Shaders/Light.hlsl"
   #include "../Shaders/R144Mirror.hlsl"
   CBUFFER_START(UnityPerMaterial)
   float4x4 _BodyLocal;
   float _Live;
   float4 _R156Eye;
   CBUFFER_END
   half4 frag(R10Data i):SV_Target{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    float3 q=mul(_BodyLocal,float4(i.ws,1)).xyz;
    bool side=abs(q.x)>.7;
    float u=side?(q.x-(q.x<0?-.960:.974))/.179:(q.x-.0028)/.19875;
    float v=side?(q.y-.9595)/.136:(q.y-1.09503)/.04855;
    float2 uv=side?float2(.5-.262*sign(q.x)-.342*u,.544+.766*v):float2(.5-.564*u,.57+.45*v);
    float2 frame=float2(u,v)*2;
    float corner=side?.258:.27;
    float2 d=abs(frame)-1+corner;
    float border=corner-length(max(d,0))-min(max(d.x,d.y),0);
    float3 camera=mul(_BodyLocal,float4(GetCameraPositionWS(),1)).xyz;
    float2 parallax=R156Shift(q,camera,_R156Eye.xyz,side?1:0);
    return R144Mirror(uv,border,side?1:0,_Live,parallax,i.ws,i.n);
   }
   ENDHLSL
  }
 }
}
