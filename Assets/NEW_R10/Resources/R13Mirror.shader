Shader "VRRacing/R13/Rear glass"
{
 Properties{_View("Rear view",2D)="black"{} _Live("Ready",Float)=0}
 SubShader{
  Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+20" "DisableBatching"="True"}
  Pass{
   Cull Off ZWrite On Offset -2,-2
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_instancing
   #include "../Shaders/Light.hlsl"
   #include "../Shaders/R144Mirror.hlsl"
   CBUFFER_START(UnityPerMaterial)
   float _Live;
   float4 _R156Eye;
   CBUFFER_END
   struct V{float4 clip:SV_POSITION;float4 lens:TEXCOORD0;float3 ws:TEXCOORD1;float3 normal:TEXCOORD2;float2 shift:TEXCOORD3;UNITY_VERTEX_OUTPUT_STEREO};
   struct InData{float4 pos:POSITION;float3 normal:NORMAL;float2 uv:TEXCOORD0;float2 edge:TEXCOORD1;UNITY_VERTEX_INPUT_INSTANCE_ID};
   V vert(InData i){
    V o;UNITY_SETUP_INSTANCE_ID(i);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.clip=TransformObjectToHClip(i.pos.xyz);o.lens=float4(i.uv,i.edge);
    o.ws=TransformObjectToWorld(i.pos.xyz);
    o.normal=TransformObjectToWorldNormal(i.normal);
    o.shift=R156Shift(i.pos.xyz,TransformWorldToObject(GetCameraPositionWS()),_R156Eye.xyz,i.edge.y);
    return o;
   }
   half4 frag(V i):SV_Target{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    return R144Mirror(i.lens.xy,i.lens.z,i.lens.w,_Live,i.shift,i.ws,i.normal);
   }
   ENDHLSL
  }
 }
}
