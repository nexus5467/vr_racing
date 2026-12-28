Shader "VRRacing/R156/Laminated shell"
{
 Properties { _Inside("Cockpit",Float)=0 }
 SubShader{
  Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Transparent-50" "RenderType"="Transparent" "DisableBatching"="True"}
  Pass{
   Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex R10Vert
   #pragma fragment frag
   #pragma multi_compile_instancing
   #include "../Shaders/Light.hlsl"
   CBUFFER_START(UnityPerMaterial)
    float _Inside;
   CBUFFER_END
   float4 _R144Sky,_R144Bounce;
   half4 frag(R10Data i):SV_Target{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    // The R13 inner film handles the seal, wipers, cabin reflections and
    // droplets. Don't darken it with a second reflection of the same sky.
    [branch] if(_Inside>.5)return half4(.013,.038,.048,.008);
    float3 v=GetWorldSpaceNormalizeViewDir(i.ws),n=SafeNormalize(i.n);
    float nv=saturate(abs(dot(v,n)));
    // R14.28. Coated two-interface window, matched to the showroom.
    float rim=Pow4(1-nv)*(1-nv);
    float f=.042+.958*rim;
    float pair=2*f/(1+f);
    float path=rsqrt(.567+.433*nv*nv);
    float3 r=reflect(-v,n);
    float spread=dot(fwidth(r),float3(1,1,1));
    // NEW R14.42. The outside glass uses the angular silhouette because
    // donor UV atlases do not contain the measured R13 aperture distances.
    float bevel182=smoothstep(.42,.86,1-nv)*(1-smoothstep(.026,.125,spread));
    float3 site=R10Env(r,1.04+min(2.07,spread*17)-.29*bevel182);
    float3 sky=max(_R144Sky.rgb,.035);
    float day=saturate(_R144Bounce.w)*(1-saturate(_R144Sky.w));
    float3 horizon=sky*(.11+.26*smoothstep(-.19,.64,r.y));
    float3 reflected=site*lerp(.60,1.08,day)+horizon+_R144Bounce.rgb*.32;
    // Absorption acts on transmitted light only. A neutral reflected
    // sky is visible at grazing angles, with a cooler transmitted cabin.
    float absorption=1-exp2(-.253*path);
    float ratio=min(.78,pair+.056*bevel182*(1-pair));
    float alpha=ratio+(1-ratio)*absorption;
    float3 green=float3(.006,.031,.04)*(.3+.68*sky);
    float3 c=green*((1-ratio)*absorption)+reflected*ratio*float3(.89,.98,1.015);
    return half4(c/max(alpha,.001),alpha);
   }
   ENDHLSL
  }
 }
}
