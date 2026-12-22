Shader "VRRacing/NewR11/OpticalCover"{
 SubShader{
  Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-25"}
  Pass{
   Cull Back ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex R10Vert
   #pragma fragment frag
   #pragma multi_compile_instancing
   #include "../Shaders/Light.hlsl"
   CBUFFER_START(UnityPerMaterial)
   float4x4 _BodyLocal;
   CBUFFER_END
   half4 frag(R10Data i):SV_Target{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    float3 p=mul(_BodyLocal,float4(i.ws,1)).xyz;
    float3 n=normalize(i.n);
    float3 v=normalize(GetCameraPositionWS()-i.ws);
    float3 r=reflect(-v,n);
    float nv=abs(dot(v,n));
    float3 env=R10Env(r,.69);
    float spec=pow(saturate(dot(GetMainLight().direction,r)),186);
    float fre=.044+.956*pow(1-nv,5);
    float alpha=saturate(.042+.64*fre+.19*spec);
    float3 clear=float3(.017,.033,.052)*R10Night();
    if(p.z<1)return half4(.7*env+clear,.065+.27*fre);
    return half4((clear*.045+env*(.67*fre+.013)+spec*.26)/max(.06,alpha),alpha);
   }
   ENDHLSL
  }
 }
}
