Shader "VRRacing/R153/Reflector backing"
{
 Properties { _Ruby("Ruby substrate",Float)=0 }
 SubShader {
  Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
  Pass {
   Cull Off ZWrite On
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex R167Cover
   #pragma fragment frag
   #pragma multi_compile_instancing
   #include "../Shaders/Light.hlsl"
   #include "../Shaders/R167Panel.hlsl"
   CBUFFER_START(UnityPerMaterial)
    float _Ruby;
   CBUFFER_END
   R10Data R167Cover(R10Vertex i){
    R10Data o=R10Vert(i);
    R167Bend(o.ws,o.n,7);
    o.clip=TransformWorldToHClip(o.ws);
    return o;
   }
   half4 frag(R10Data i):SV_Target {
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    float3 v=GetWorldSpaceNormalizeViewDir(i.ws);
    float3 n=SafeNormalize(i.n);
    float3 ray=reflect(-v,n);
    half3 dye=lerp(half3(.017,.025,.036),half3(.105,.002,.004),_Ruby);
    half rim=Pow4(1-saturate(abs(dot(n,v))));
    half3 colour=dye*(.52+.25*n.y)+R10Env(ray,1.3)*(.061+.19*rim);
    return half4(colour*R10Night(),1);
   }
   ENDHLSL
  }
 }
}
