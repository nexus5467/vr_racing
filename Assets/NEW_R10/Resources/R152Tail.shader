Shader "VRRacing/R152/Rear optics"
{
 Properties {
  [HideInInspector] _RoadSet("Race",Float)=0
  [HideInInspector] _RoadSignals("Main, brake, left, right",Vector)=(0,0,0,0)
  [HideInInspector] _RoadReverse("Reverse",Float)=0
 }
 SubShader {
  Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
  Pass {
   Cull Off
   ZWrite On
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_instancing
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "../Shaders/R167Panel.hlsl"
   float4 _R148Bays[12];
   float4 _R148Welcome;
   #ifndef R171_STATE
   #define R171_STATE
   float4 _R171Night;
   #endif
   CBUFFER_START(UnityPerMaterial)
    float4 _RoadSignals;
    float _RoadSet,_RoadReverse;
   CBUFFER_END
   struct A {
    float3 p:POSITION;float3 n:NORMAL;float3 optic:TEXCOORD0;
    UNITY_VERTEX_INPUT_INSTANCE_ID
   };
   struct V {
    float4 pos:SV_POSITION;float3 p:TEXCOORD0;float3 n:TEXCOORD1;
    half4 data:TEXCOORD2;half power:TEXCOORD3;
    UNITY_VERTEX_OUTPUT_STEREO
   };
   V vert(A v){
    V o;
    UNITY_SETUP_INSTANCE_ID(v);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.p=TransformObjectToWorld(v.p);
    o.n=TransformObjectToWorldNormal(v.n);
    if(_RoadSet>.5)R167Bend(o.p,o.n,7);
    o.pos=TransformWorldToHClip(o.p);
    if(_RoadSet>.5){
     half turn=v.p.x<0?_RoadSignals.z:_RoadSignals.w;
     half stop=_RoadSignals.y;
     half running=lerp(.115,.38+.23*_R171Night.x,_RoadSignals.x);
     o.data=half4(v.optic.xy,turn,running+stop*2.18);
     o.power=1-.76*_RoadSignals.x;
    }else{
     int k=clamp((int)round(v.optic.z),0,11);
     float2 welcome=abs(_R148Welcome.x-k)<.35?saturate(_R148Welcome.yz):float2(0,0);
     o.data=half4(v.optic.xy,welcome);
     o.power=saturate(_R148Bays[k].w);
    }
    return o;
   }
   half4 frag(V i):SV_Target {
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    float3 eye=GetCameraPositionWS()-i.p;
    float rangeSq=dot(eye,eye);
    half3 v=eye*rsqrt(max(.0001,rangeSq));
    half3 n=SafeNormalize(i.n);
    half3 r=reflect(-v,n);
    half closeUp=1-smoothstep(6,49,rangeSq);
    half face=abs(dot(v,n));
    half edge=(1-face)*(1-face);
    half type=i.data.x,level=i.data.y;
    half light=i.power;
    // Gunmetal carrier, ruby light pipe, amber turn diodes, unlit clear reverse cups.
    half3 pigment=half3(.021,.026,.035);
    half3 hot=0;
    // Four recessed 812 modules. The physical diffuser faces carry their
    // own intensities: black carrier, ruby return, stop ring, outboard
    // indicator and inboard reversing optic. Preserve the car's switch data.
    [branch] if(type>3.5){
        half band=saturate(1-abs(abs(r.y+.19*r.x)-.585)*7);
        half spec=(.043+.19*edge+band*band*(.12+.65*closeUp))*(.15+.85*level);
        half3 red=half3(1,.009,.0035);
        half3 metal=half3(.71,.83,1);
        if(type<4.5){
            return half4(half3(.011,.014,.021)+metal*(spec*.58+.045*level),1);
        }
        half3 glass=red*(.042+.22*level);
        half3 emission=red*(.018+.071*light+1.26*i.data.w);
        if(type<5.5){
            glass=red*(.011+.084*level);
            emission*=.29;
        }else if(type>6.5 && type<7.5){
            glass=half3(.12,.021,.003)*(.4+.6*level);
            emission=half3(1,.241,.009)*(.012+1.95*i.data.z);
        }else if(type>=7.5){
            glass=half3(.12,.14,.169)*(.26+.54*level);
            emission=half3(1,.95,.846)*(1.84*_RoadReverse);
        }
        // Depth-varying ruby acrylic, with a second broad highlight on
        // the continuous cover above the segmented reflector cups.
        half thick=rsqrt(.598+.402*face*face);
        half3 filterTint=lerp(half3(1,1,1),half3(.88,.51,.45),
                             saturate((thick-.91)*2.6)*step(type,6.5));
        half3 lit=glass*(.54+.38*face+.18*light)*filterTint+emission*level*level;
        half film=exp2(-31*abs(r.y+.21*r.x-.38));
        half inner=exp2(-19*abs(r.y-.24*r.x+.42));
        lit+=half3(.23,.33,.47)*(film+.23*inner)*(.24+.76*level)*closeUp;
        lit+=half3(.26,.016,.008)*edge*level*step(type,6.5);
        lit+=metal*(spec*(.39+.15*light));
        return half4(_RoadSet>.5?R167Cracked(lit,i.p,7):lit,1);
    }
    if(type>.5 && type<1.5){
     pigment=half3(.058,.0018,.0025);
     hot=half3(1,.013,.008)*(.014+.052*light+1.18*i.data.w);
    }else if(type>1.5 && type<2.5){
     pigment=half3(.092,.022,.003);
     hot=half3(1,.245,.009)*(.01+1.84*i.data.z);
    }else if(type>2.5){
     pigment=half3(.123,.145,.162);
     hot=half3(1,.96,.87)*(1.58*_RoadReverse);
    }
    half energy=level*level;
    half3 colour=pigment*(.25+.46*face+.32*light+.56*level)+hot*(.035*level+.91*energy);
    // Reflections from the showroom's high strip lights move across the bevels.
    half band=saturate(1-abs(abs(r.y)-.64)*5);
    half glint=band*band*(.13+.54*closeUp);
    half spec=(.025+.086*edge+glint)*(.28+.72*level);
    if(_RoadSet>.5)spec*=.22+.46*light;
    colour+=spec*half3(.78,.9,1)*(type<.5?1.16:.56);
    return half4(_RoadSet>.5?R167Cracked(colour,i.p,7):colour,1);
   }
   ENDHLSL
  }
 }
}
