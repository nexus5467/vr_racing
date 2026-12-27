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
    half4 cover:TEXCOORD4;
    half3 moduleAxis:TEXCOORD5;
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
    // NEW R14.38. One continuous curved front lens spans each segmented
    // reflector. Reconstruct its axis in the original stand space so that
    // both meshes and both showroom and race transforms use the same fit.
    o.cover=0;o.moduleAxis=0;
    [branch] if(v.optic.x>3.5){
     float3 p=v.p+float3(-.006969452,.05169989,.016266823)*_RoadSet;
     float3 c;
     if(p.x<0)c=p.x<-.662?float3(-.740551,.896552,-2.077408):float3(-.584223,.911776,-2.163530);
     else c=p.x>.627?float3(.706402,.896554,-2.090546):float3(.548561,.911779,-2.173862);
     float3 axis=float3(p.x<0?-.423049:.423049,0,-.906107);
     o.moduleAxis=TransformObjectToWorldNormal(axis);
     float3 delta=p-c;
     float3 radial=delta-axis*dot(axis,delta);
     o.cover=half4(TransformObjectToWorldNormal(axis+radial*5.25),length(radial)*1000);
    }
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
        half radius=i.cover.w;
        // NEW R14.40. A second return from the light-pipe backing.
        // Use actual module radius (mm) and an oblique path through
        // a 2.6 mm polymer window, per eye. Analytic, no scene copy.
        float3 axis180=i.moduleAxis;
        float3 normal180=SafeNormalize(i.cover.xyz);
        float3 radial180=normal180-axis180*dot(normal180,axis180);
        float c180=saturate(dot(v,normal180));
        float3 side180=v-normal180*c180;
        float offset180=dot(side180,radial180)*rsqrt(max(.0004,dot(radial180,radial180)));
        float r180=radius-2.6*offset180*rsqrt(1.515+c180*c180);
        float delta180=max(.12,.55*fwidth(r180));
        float roll180=abs(r180-44.95);
        float rail180=(1-smoothstep(.11,.73+delta180,roll180))*(.94/(.94+delta180));
        float step180=abs(r180-31.85);
        float relay180=(1-smoothstep(.10,.63+delta180,step180))*(.78/(.78+delta180));
        half brake=saturate(_RoadSignals.y*_RoadSet);
        half running=max(0,i.data.w-2.18*brake);
        half outer=smoothstep(47.5,49.5,radius);
        half die=smoothstep(23,28,radius)*(1-smoothstep(34,38,radius));
        half band=saturate(1-abs(abs(r.y+.19*r.x)-.585)*7);
        half spec=(.035+.16*edge+band*band*(.11+.41*closeUp))*(.15+.85*level);
        half3 red=half3(1,.009,.0035);
        half3 metal=half3(.71,.83,1);
        half3 glass=red*(.034+.204*level);
        // The steady light follows the wide outer pipe. The two die rows
        // under it carry most of the brake step, independent of the turns.
        half mainRing=running*(.50+.87*outer);
        half stopRing=brake*(3.08-.91*outer+.49*die);
        half3 emission=red*(.015+.048*light+mainRing+stopRing);
        if(type<4.5){
            glass=half3(.011,.014,.021)+metal*(.045*level);
            emission=0;
        }else if(type<5.5){
            glass=red*(.012+.079*level);
            emission=red*(.012+.28*running+.62*brake);
        }else if(type>6.5 && type<7.5){
            glass=half3(.104,.019,.003)*(.31+.63*level);
            emission=half3(1,.257,.009)*(.009+2.38*i.data.z);
        }else if(type>=7.5){
            glass=half3(.13,.15,.178)*(.21+.58*level);
            emission=half3(1,.952,.882)*(2.25*_RoadReverse);
        }
        // Separate normals for the smooth cover and the cut facets below
        // it. No screen-space or transparent pass. Both eyes evaluate the
        // highlight from their own view direction.
        half3 coverN=normal180;
        half3 ray=reflect(-v,coverN);
        half incidence=abs(dot(v,coverN));
        half f=1-saturate(incidence);
        half fresnel=.043+.74*f*f*f*f*f;
        half ruby=step(4.5,type)*step(type,6.5);
        half thick=rsqrt(.598+.402*incidence*incidence);
        half3 filterTint=lerp(half3(1,1,1),half3(.86,.41,.33),
                             saturate((thick-.94)*2.6)*ruby);
        half3 lit=glass*(.52+.33*face+.16*light)*filterTint;
        lit+=emission*level*level*(.89+.11*face);
        // Keep amber indicators and white reverse separate. Never leak
        // their signals onto a neighbouring ruby carrier.
        half guide180=rail180+.64*relay180;
        half halo180=.032*ruby+(.24+.19*brake)*level;
        lit+=closeUp*guide180*halo180*emission;
        lit+=red*(.156*edge*level*ruby+.093*guide180*ruby*closeUp);
        lit+=metal*(spec*(.35+.16*light));
        half strip=saturate(1-9*abs(ray.y+.21*ray.x-.38));
        half lower=saturate(1-6*abs(ray.y-.24*ray.x+.42));
        half film=(strip*strip+.24*lower*lower)*(.09+.91*closeUp);
        half3 sky=half3(.15,.22,.33)*(.68+.32*ray.y);
        half daylight=lerp(.26,1,light);
        half lens=1-smoothstep(60,63,radius);
        lit+=lens*daylight*(fresnel*(sky-lit*.63)+film*half3(.19,.244,.31));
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
