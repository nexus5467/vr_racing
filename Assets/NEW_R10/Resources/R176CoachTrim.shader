Shader "VRRacing/R176/Coach Trim"
{
 Properties {
  [HideInInspector] _Stand("Static display",Float)=0
 }
 SubShader {
  Tags {"RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry"}
  Pass {
   Tags {"LightMode"="SRPDefaultUnlit"}
   Cull Back ZWrite On
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_instancing
   #include "../Shaders/Light.hlsl"
   float4 _R148Bays[12],_R144Sky,_R144Source,_R144Edges;
   CBUFFER_START(UnityPerMaterial)
    float _Stand;
   CBUFFER_END
   struct A {float4 p:POSITION;float3 n:NORMAL;float2 trim:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID};
   struct V {float4 pos:SV_POSITION;float3 ws:TEXCOORD0;half3 n:TEXCOORD1;half2 trim:TEXCOORD2;UNITY_VERTEX_OUTPUT_STEREO};
   V vert(A i){
     V o;UNITY_SETUP_INSTANCE_ID(i);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
     o.pos=TransformObjectToHClip(i.p.xyz);
     o.ws=TransformObjectToWorld(i.p.xyz);
     o.n=TransformObjectToWorldNormal(i.n);o.trim=i.trim;
     return o;
   }
   half4 frag(V i):SV_Target{
     UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
     float3 n=SafeNormalize(i.n);
     float3 v=GetWorldSpaceNormalizeViewDir(i.ws),r=reflect(-v,n);
     int type=(int)round(i.trim.x);
     // EPDM trim, prismatic facet, machined alloy, dark vanes, amber and tow eye.
     half3 base=type==0?half3(.015,.020,.024):type==1?half3(.20,.28,.34):
        type==2?half3(.30,.33,.36):type==3?half3(.055,.067,.087):
        type==4?half3(.60,.165,.019):half3(.61,.053,.015);
     float gloss=type==0?.17:type==1?.84:type==2?.71:type==3?.42:type==4?.65:.57;
     float3 dir;half3 sky,key;
     if(_Stand>.5){
        float4 bay=_R148Bays[clamp((int)round(i.trim.y),9,11)];
        dir=SafeNormalize(bay.xyz+float3(0,3.65,1.3)-i.ws);
        sky=half3(.49,.54,.68)*(.70+.50*bay.w);
        key=half3(1,.91,.79)*(.55+.73*bay.w);
     }else{
        Light l=GetMainLight();dir=l.direction;
        sky=lerp(R10Night(),_R144Sky.rgb,_R144Edges.w);
        key=lerp(min(l.color,1.5)*R10Night(),_R144Source.rgb,_R144Edges.w);
     }
     float stripe=exp2(-44*abs(abs(r.y+.16*r.z)-.41));
     float face=saturate(dot(dir,n));
     float rim=Pow4(1-saturate(dot(n,v)));
     half3 lit=base*(sky*(.40+.23*n.y)+key*(.16+.49*face));
     float highlight=exp2((saturate(dot(dir,r))-1)*lerp(14,95,gloss));
     lit+=(sky*(.065+.288*stripe+.128*rim)+key*.59*highlight)*gloss*gloss;
     if(_Stand<.5)lit*=lerp(half3(1,1,1),half3(.31,.41,.58),_R171Night.x);
     return half4(lit/(1+.27*lit),1);
   }
   ENDHLSL
  }
 }
}
