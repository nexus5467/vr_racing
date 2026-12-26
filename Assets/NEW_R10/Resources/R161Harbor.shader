Shader "VRRacing/NewR161/Harbour" {
 SubShader{
  Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" "DisableBatching"="True"}
  Pass{
   Cull Off ZWrite On
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_instancing
   #include "../../NEW_R08/Shaders/Nocturne.hlsl"
   #include "../Shaders/R160Light.hlsl"
   float _R161Flat;
   struct A {float4 p:POSITION;float3 n:NORMAL;float2 uv:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID};
   struct V {float4 clip:SV_POSITION;float3 p:TEXCOORD0;float3 n:TEXCOORD1;float m:TEXCOORD2;float3 ws:TEXCOORD3;UNITY_VERTEX_OUTPUT_STEREO};
   V vert(A i){
    V o;UNITY_SETUP_INSTANCE_ID(i);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    // Only the bed under the bypass follows its alternate height.
    // The upper buildings and navigation marks have fixed foundations.
    if(_R161Flat>.5 && i.p.x>541 && i.p.x<560.2 && i.p.z>3047 && i.p.z<3131){
     float z=i.p.z;
     float t=z-3026;
     float rise=z<3089?2.408*t*t/3136:1.958-.055*(min(z,3126)-3096);
     i.p.y-=rise*smoothstep(108,122,i.p.y);
    }
    o.ws=TransformObjectToWorld(i.p.xyz);
    o.clip=TransformWorldToHClip(o.ws);
    o.p=i.p.xyz;o.n=i.n;o.m=i.uv.x;
    return o;
   }
   static const float3 tones[19]={
    float3(.135,.139,.162),float3(.38,.38,.35),float3(.072,.092,.133),
    float3(.74,.68,.52),float3(.078,.139,.195),float3(.57,.52,.41),float3(.33,.154,.071),
    float3(.085,.141,.193),float3(2.3,1.05,.38),float3(.12,1.35,1.91),
    float3(.47,1.48,1.64),float3(.05,.154,.147),float3(.47,.178,.079),
    float3(.053,.124,.16),float3(.61,.092,.074),float3(.021,.41,.46),
    float3(.126,.184,.205),float3(.375,.163,.09),float3(.7,.86,.98)
   };
   half4 frag(V i):SV_Target{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    float3 p=i.p;
    float3 v=TransformWorldToObjectDir(GetCameraPositionWS()-i.ws,false);
    float d=max(length(v),.01);v/=d;
    float3 n=normalize(i.n+float3(0,1e-6,0));if(dot(v,n)<0)n=-n;
    int id=clamp((int)floor(i.m+.001),0,18);
    float seed=floor(frac(i.m)*128+.5)/128;
    float3 a=tones[id]*(.69+.6*seed);
    float2 q=float2(abs(n.x)>abs(n.z)?p.z:p.x,p.y);
    float brightness=.5+.5*n.y;
    float diffuse=max(0,dot(n,MoonDir));
    float view=saturate(dot(v,n));
    float rim=Pow4(1-view);
    float3 lamp=0;
    if(id==0){
      float2 rock=float2(p.x+.53*p.z,p.y+.18*p.x-.06*p.z);
      float4 w=WEATHER(rock*.048);
      float bed=rock.y*.32+w.a*.76;
      float detail=1-smoothstep(90,330,d);
      float fissure=(1-smoothstep(.018,.12+fwidth(bed),abs(frac(bed)-.5)))*detail;
      a*=lerp(.46,1.61,w.a)*(.71+.45*w.r)*(1-.39*fissure);
      if(_R160Quality>.5 && d<130){
       float strata=WEATHER(rock*.357).g;
       a*=1+(strata-.5)*.48*(1-smoothstep(68,130,d));
      }
      float exposure=saturate((132-p.y)*.012);
      lamp+=float3(.025,.072,.131)*(.32+rim)*exposure+float3(.026,.055,.093)*rim;
    }
    if(id==7){
      float x=q.x*.59+seed;
      float aa=min(.36,fwidth(x));
      float width=abs(frac(x)-.5);
      float frame=(1-smoothstep(.428-aa,.476+aa,width));
      float panel=hash2(float2(floor(x),floor(seed*128+.5)));
      float blinds=.84+.16*cos(q.y*16)*(1-smoothstep(.02,.179,fwidth(q.y)));
      float bright=lerp(.122,1.0,smoothstep(.17,.44,panel));
      float3 warm=lerp(float3(.81,.36,.135),float3(1.22,.811,.413),panel);
      float3 tint=lerp(warm,float3(.16,.5,.8),smoothstep(.77,.96,panel));
      lamp=tint*bright*frame*blinds*(.74+.19*seed);
      lamp+=float3(.045,.123,.236)*rim;
    }
    if(id==8||id==9)lamp=a;
    if(id==10){
      // Rotating Fresnel housing. A broad optical highlight, never a strobe.
      float angle=.42*_R08Clock+seed*7;
      float shine=saturate(dot(n.xz,float2(cos(angle),sin(angle))));
      lamp=lerp(float3(.34,.81,1.18),float3(2.61,1.93,1.08),Pow4(shine));
    }
    if(id==14)a=seed>.64?float3(.88,.76,.54):seed>.3?float3(.051,.39,.42):a;
    if(id==4||id==12||id==16){
      float glint=Pow4(saturate(dot(n,normalize(v+MoonDir))));
      lamp+=float3(.13,.216,.413)*glint+float3(.029,.062,.11)*rim;
    }
    if((id==1||id==3||id==17)&&_R160Quality>.5 && d<116){
      float2 uv=n.y>.6?p.xz:q;
      uv*=float2(.94,1.99);
      uv.x+=.5*floor(uv.y);
      float2 w=min(.33,fwidth(uv));
      float2 grout=1-smoothstep(.007-w,.022+w,abs(frac(uv)-.5));
      a*=.91+.16*hash2(floor(uv))-.21*max(grout.x,grout.y)*(1-smoothstep(49,116,d));
    }
    float3 sky=lerp(float3(.051,.082,.168),float3(.215,.321,.592),brightness);
    float3 col=a*(sky+float3(.54,.59,.76)*diffuse);
    if(id==0){
      float mist=saturate((119-p.y)*.015);
      col=lerp(col,float3(.147,.182,.341),.45*mist);
    }
    if(id==3||id==17||id==6)col+=a*float3(.206,.108,.034);
    if(d<91)col=R160Receiver(col,i.ws,TransformObjectToWorldNormal(n),a);
    return display8(air8(col+lamp,p,v,d),1);
   }
   ENDHLSL
  }
 }
}
