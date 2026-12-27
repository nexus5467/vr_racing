Shader "VRRacing/R177/Dial"
{
 Properties {
  [HideInInspector] _R177Instrument("Brightness, slip / rev / inclination, softening, reserved",Vector)=(0,0,1,0)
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
   #include "R178Cabin.cginc"
   float4 _R148Bays[12],_R144Sky,_R144Source,_R144Edges;
   CBUFFER_START(UnityPerMaterial)
    float _Stand;
    float4 _R177Instrument;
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
     int slot=(int)round(i.trim.y);
     // Anti-glare backing, nickel, oxide, copper, signal, race yellow and glass.
     half3 base=type==0?half3(.019,.021,.026):type==1?half3(.41,.43,.46):
        type==2?half3(.064,.074,.087):type==3?half3(.372,.164,.079):
        type==4?half3(.68,.127,.025):type==5?half3(.647,.726,.101):
        type==6?half3(.009,.018,.023):type==7?(slot==11?half3(.118,.102,.073):half3(.028,.033,.046)):half3(.031,.037,.035);
     float gloss=(type==1||type==3)?.75:type==6?.88:type==7?.35:type==0?.18:.47;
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
     // R178. The cold lens and the rolled nickel ring use the same bay
     // direction as the rest of the case. Keep the LED bank independent.
     if(type==6){
        float sweep=exp2(-13*abs(r.y+.19*r.x-.27));
        lit=base*(sky*.36+key*.19)+sky*(.014+.044*rim+.026*sweep)+key*highlight*.047;
     }else if(type==1||type==3){
        float edgeRoll=exp2(-18*abs(r.y+.21*r.x+.32));
        lit+=lerp(base,sky,.39)*(.079+.12*rim)*edgeRoll;
     }else if(type==0||type==2){
        lit*=.78+.22*saturate(n.y+.53);
     }
     if(_Stand<.5)lit*=lerp(half3(1,1,1),half3(.31,.41,.58),_R171Night.x);
     // Fixed trim uses the same ignition level as the existing instruments.
     // PG86 slip magnitude, S34 calibrated shift bank, 4x4 total inclination.
     // The three-lamp banks use the same continuous rise as the race bar.
     if(type>=8&&_Stand<.5){
        float indicator=type-8;
        float threshold=(indicator+.5)/(slot==10?12:3);
        float signal=smoothstep(threshold-.065,threshold+.065,_R177Instrument.y);
        float3 tint=slot==10?(indicator<6?float3(.13,.81,.55):
                       indicator<10?float3(1,.58,.071):float3(.995,.093,.029)):
                       slot==9?lerp(float3(1,.53,.14),float3(1,.12,.046),indicator*.5):
                       lerp(float3(.35,.76,.38),float3(1,.37,.04),indicator*.5);
        float3 diode=tint*_R177Instrument.x*(_R177Instrument.z*(.028+signal*.83));
        lit+=R180Light(diode,R180Dark(_R144Source.w));
     }
     return half4(lit/(1+.27*lit),1);
   }
   ENDHLSL
  }
 }
}
