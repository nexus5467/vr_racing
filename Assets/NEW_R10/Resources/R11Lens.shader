Shader "VRRacing/NewR11/OpticalCover"{
 SubShader{
  Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-25"}
  Pass{
   Cull Back ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex R167Cover
   #pragma fragment frag
   #pragma multi_compile_instancing
   #include "../Shaders/Light.hlsl"
   #include "../Shaders/R167Panel.hlsl"
   #include "../Shaders/R172Coat.hlsl"
   CBUFFER_START(UnityPerMaterial)
   float4x4 _BodyLocal;
   CBUFFER_END
   R10Data R167Cover(R10Vertex i){
    R10Data o=R10Vert(i);
    R167Bend(o.ws,o.n,7);
    o.clip=TransformWorldToHClip(o.ws);
    return o;
   }
   half4 frag(R10Data i):SV_Target{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    float3 p=mul(_BodyLocal,float4(i.ws,1)).xyz;
    float3 n=normalize(i.n);
    float3 v=normalize(GetCameraPositionWS()-i.ws);
    float3 r=reflect(-v,n);
    float nv=abs(dot(v,n));
    float spread=length(fwidth(r));
    float3 env=R10Env(r,.58+min(1.9,spread*17));
    float spec=pow(saturate(dot(GetMainLight().direction,r)),186);
    float fre=.044+.956*pow(1-nv,5);
    float alpha=saturate(.042+.64*fre+.19*spec);
    float3 clear=float3(.017,.033,.052)*R10Night();
    // R153 assigns a synthetic z=2 transform to other cars. Restrict
    // the thick optical cover to the authored 812 body-space transform.
    if(abs(_BodyLocal._m33)>.5 && p.z>1){
        float path=rsqrt(.598+.402*nv*nv);
        float3 local=R172Local(env,i.ws,r,.82+min(2.62,16*spread),0);
        env=local+R172Lights(i.ws,r,spread*spread)*_R171Night.x;
        float t=1-nv;
        float3 antiReflection=lerp(float3(.81,.948,1.062),float3(.937,.847,1.058),t*t);
        env*=antiReflection;
        float F=.051+.949*Pow4(1-nv)*(1-nv);
        float coating=.66*(2*F/(1+F));
        float extinction=1-exp2(-.089*path);
        float shine=spec*.22*(1-.84*_R171Night.x);
        float a=min(.60,coating+extinction+shine);
        float3 c=env*float3(.78,.939,1.1)*(coating+.015)
                +float3(.014,.052,.08)*extinction+shine;
        return R167CoverDamage(half4(c/max(a,.054),a),i.ws);
    }
    if(p.z<1)return R167CoverDamage(half4(.7*env+clear,.065+.27*fre),i.ws);
    return R167CoverDamage(half4((clear*.045+env*(.67*fre+.013)+spec*.26)/max(.06,alpha),alpha),i.ws);
   }
   ENDHLSL
  }
 }
}
