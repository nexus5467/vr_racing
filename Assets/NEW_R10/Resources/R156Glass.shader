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
    float rim=Pow4(1-nv);
    float3 r=reflect(-v,n);
    float spread=dot(fwidth(r),float3(1,1,1));
    float3 site=R10Env(r,1.36+min(1.75,spread*18));
    float3 sky=max(_R144Sky.rgb,.035);
    float day=saturate(_R144Bounce.w)*(1-saturate(_R144Sky.w));
    float3 horizon=sky*(.11+.26*smoothstep(-.19,.64,r.y));
    float3 reflected=site*lerp(.60,1.08,day)+horizon+_R144Bounce.rgb*.32;
    float opticalDepth=.236+.082*(1-nv);
    float ratio=.091+.51*rim;
    // A thicker, cool laminate reads at the edge opposite the sky.
    reflected*=float3(.72,.88,1.02);
    float3 green=float3(.009,.035,.061)*(.32+.72*sky);
    float alpha=opticalDepth+ratio;
    float3 c=green*opticalDepth+reflected*ratio;
    return half4(c/max(alpha,.001),min(alpha,.63));
   }
   ENDHLSL
  }
 }
}
