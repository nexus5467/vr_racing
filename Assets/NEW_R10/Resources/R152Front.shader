Shader "VRRacing/R152/Front optics"
{
 Properties {
  [HideInInspector] _RoadSet("Race",Float)=0
  [HideInInspector] _RoadSignals("Main, brake, left, right",Vector)=(0,0,0,0)
 }
 SubShader
 {
  Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
  Pass
  {
   Cull Off
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma target 3.5
   #pragma multi_compile_instancing
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   float4 _R148Welcome;
   CBUFFER_START(UnityPerMaterial)
    float4 _RoadSignals;
    float _RoadSet;
   CBUFFER_END
   struct A { float4 p:POSITION; float3 n:NORMAL; float4 uv:TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
   struct V { float4 pos:SV_POSITION; float3 p:TEXCOORD0; float3 n:TEXCOORD1; float4 uv:TEXCOORD2; half turn:TEXCOORD3; UNITY_VERTEX_OUTPUT_STEREO };
   V vert(A i)
   {
    V o;
    UNITY_SETUP_INSTANCE_ID(i);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.p=TransformObjectToWorld(i.p.xyz);
    o.pos=TransformWorldToHClip(o.p);
    o.n=TransformObjectToWorldNormal(i.n);
    o.uv=i.uv;
    o.turn=i.p.x<0?_RoadSignals.z:_RoadSignals.w;
    return o;
   }
   half4 frag(V i):SV_Target
   {
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    float3 n=SafeNormalize(i.n);
    float3 v=GetWorldSpaceNormalizeViewDir(i.p);
    float3 r=reflect(-v,n);
    float f=Pow4(1-saturate(abs(dot(v,n))));
    float stripe=abs(abs(r.y+.16*r.x)-.57);
    float glint=1-smoothstep(.015,.085+fwidth(stripe),stripe);
    float3 env=float3(.42,.60,.82)*(.12+.27*r.y+.18*r.y*r.y)+glint*float3(.88,.87,.83)+.2*f;
    float2 q=i.uv.xy;
    float d=length(q);
    int k=(int)(i.uv.z+.5);
    float2 on=_R148Welcome.yz*(abs(i.uv.w-_R148Welcome.x)<.4?1:0);
    if(_RoadSet>.5){
     on=float2(i.turn,_RoadSignals.x);
     env*=lerp(1,.36,on.y);
    }
    float3 ice=float3(.66,.855,1);
    float3 gold=float3(1,.33,.035);
    if(abs(i.uv.w-5)<.25) on.y*=.73;
    float3 c=.009+.067*env;
    if(k==1) c=.052+.72*env;
    if(k==2) c=(.06+.72*env)*(.56+.44*d)+ice*.09*on.y;
    if(k==3)
    {
     float edge=smoothstep(.68,.96,d);
     float core=1-smoothstep(.08,.61,d);
     c=float3(.009,.029,.061)+.38*env+ice*(.054*core+.047*edge+on.y*(.09+.60*core));
     c+=float3(.18,.38,.68)*exp2(-36*abs(d-.81));
    }
    if(k==4) c=ice*(.106+.73*on.y)+.19*env;
    if(k==5) c=gold*(.16+1.07*on.x)+.24*env;
    if(k==6) c=.019+.21*env;
    if(k==7) c=float3(1,.83,.54)*(.075+.68*on.y)+.23*env;
    if(_RoadSet>.5 && k==4)c+=ice*.31*(1-on.y);
    return half4(c,1);
   }
   ENDHLSL
  }
 }
}
