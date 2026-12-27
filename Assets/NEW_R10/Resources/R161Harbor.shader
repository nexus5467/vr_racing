Shader "VRRacing/NewR161/Harbour" {
 Properties{[HideInInspector] _R162Travel("Local travel",Vector)=(0,0,0,0)}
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
   CBUFFER_START(UnityPerMaterial)
    float4 _R162Travel;
   CBUFFER_END
   struct A {float4 p:POSITION;float3 n:NORMAL;float2 uv:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID};
   struct V {float4 clip:SV_POSITION;float3 p:TEXCOORD0;float3 n:TEXCOORD1;float m:TEXCOORD2;float3 ws:TEXCOORD3;UNITY_VERTEX_OUTPUT_STEREO};
   V vert(A i){
    V o;UNITY_SETUP_INSTANCE_ID(i);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    // Only the bed under the bypass follows its alternate height.
    // The upper buildings and navigation marks have fixed foundations.
    if(_R161Flat>.5 && i.p.y<129 && i.p.x>541 && i.p.x<560.2 && i.p.z>3047 && i.p.z<3131){
     float z=i.p.z;
     float t=z-3026;
     float rise=z<3089?2.408*t*t/3136:1.958-.055*(min(z,3126)-3096);
     i.p.y-=rise*smoothstep(108,122,i.p.y);
    }
    // The original local coordinates keep the baked detail locked to its host.
    float3 rest=i.p.xyz;
    int channel=(int)floor(i.uv.x*(1./32.));
    i.uv.x-=32*channel;
    if(channel==1||channel==2){
      i.p.x+=channel==1?_R162Travel.x:-_R162Travel.x;
      i.p.y+=_R162Travel.y;
    }else if(channel>=3){
      i.p.z+=_R162Travel.z;
      // Four lines anchored to fixed drum cradles stretch from their lower ends.
      if(channel==4 && rest.y<140)i.p.y+=_R162Travel.w;
      if(channel==5)i.p.y+=_R162Travel.w;
    }
    if(i.uv.x>14.7 && i.uv.x<15){
      // Only the free tip moves. The head stays stitched to the catenary.
      float wave=sin(_R08Clock*1.63+rest.z*1.47);
      i.p.x+=.18*wave;
      i.p.y+=.047*wave*wave;
    }
    o.ws=TransformObjectToWorld(i.p.xyz);
    o.clip=TransformWorldToHClip(o.ws);
    o.p=rest;o.n=i.n;o.m=i.uv.x;
    return o;
   }
   static const float3 tones[32]={
    float3(.135,.139,.162),float3(.38,.38,.35),float3(.072,.092,.133),
    float3(.74,.68,.52),float3(.078,.139,.195),float3(.57,.52,.41),float3(.33,.154,.071),
    float3(.085,.141,.193),float3(2.3,1.05,.38),float3(.12,1.35,1.91),
    float3(.47,1.48,1.64),float3(.05,.154,.147),float3(.47,.178,.079),
    float3(.053,.124,.16),float3(.61,.092,.074),float3(.021,.41,.46),
    float3(.126,.184,.205),float3(.375,.163,.09),float3(.7,.86,.98),
    float3(.79,.115,.055),float3(.031,.337,.467),float3(.88,.42,.093),
    float3(.73,.66,.46),float3(.03,.063,.116),float3(.085,.11,.155),float3(.88,.035,.012),
    float3(.189,.208,.235),float3(.104,.122,.149),float3(.08,.35,.46),
    float3(.073,.225,.137),float3(.252,.126,.071),float3(.022,.051,.084)
   };
   half4 frag(V i):SV_Target{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    float3 p=i.p;
    float3 v=TransformWorldToObjectDir(GetCameraPositionWS()-i.ws,false);
    float d=max(length(v),.01);v/=d;
    float3 n=normalize(i.n+float3(0,1e-6,0));if(dot(v,n)<0)n=-n;
    int id=clamp((int)floor(i.m+.001),0,31);
    float seed=floor(frac(i.m)*128+.5)/128;
    float3 a=tones[id]*(.69+.6*seed);
    float2 q=float2(abs(n.x)>abs(n.z)?p.z:p.x,p.y);
    float brightness=.5+.5*n.y;
    float diffuse=max(0,dot(n,MoonDir));
    float view=saturate(dot(v,n));
    float rim=Pow4(1-view);
    float3 lamp=0;
    bool cliff=id==0||id==26||id==27;
    [branch] if(id==28){
      // Streaks are advected in fall time, not at a fixed scroll rate.
      // Fall strata have a common time origin under the bridge.
     float along=p.x+.19*p.z;
      float t=sqrt(max(.14,130.0-p.y)*.204);
      float2 u=float2(along*.46+seed*.13,(t-_R08Clock)*.76);
      float4 water=WEATHER(u);
      float curl=sin(13.1*u.x+4.7*u.y+water.g*3.6);
      float froth=saturate(.74*water.r+.83*water.a-.21+.22*curl);
      float band=sin(29.2*u.x+5.4*u.y+water.r*4.0);
      froth*=.83+.16*band*(1-smoothstep(.025,.25,fwidth(u.x)));
      float3 col=lerp(float3(.012,.144,.231),float3(.416,.737,.91),froth);
      if(_R160Quality>.5 && d<195){
        float filaments=WEATHER(u*float2(3.2,2.21)+water.gb*.115).a;
        col+=float3(.154,.209,.24)*filaments*(1-smoothstep(95,195,d));
      }
      float breaking179=1-smoothstep(79,116,p.y);
     float bubbles179=smoothstep(.21,.84,froth+water.b*.21);
     col+=float3(.107,.199,.227)*breaking179*bubbles179;
     col*=.72+.29*seed+.14*rim;
      col=lerp(float3(.15,.201,.341),col,smoothstep(41,92,p.y));
      return display8(air8(col,p,v,d),1);
    }
    [branch] if(cliff){
      float2 face=float2(p.x+.73*p.z,p.y+.157*p.x-.09*p.z);
      float4 w=WEATHER(face*.046);
      float cut=face.y*.39+.38*w.a+.19*w.r;
      float coord=abs(frac(cut)-.5);
      float width=max(.001,fwidth(cut));
      float nearRock=1-smoothstep(72,212,d);
      float edge=1-smoothstep(.018,.11+width,coord);
      float crack=edge*nearRock*(1-smoothstep(.1,.45,width));
      float lip=smoothstep(.29,.82,n.y);
      float damp=smoothstep(.17,.77,w.a*.68+w.g*.31);
      float2 fault=face*float2(.123,.177)+.21*w.gb;
      float4 folded=WEATHER(fault);
      float stoneNoise=sin(4.72*fault.x+2.35*fault.y+folded.g*6.43);
      float mineral=.17+.64*w.r+.31*w.a+.38*(folded.r-.5)+.22*stoneNoise;
      float seam=abs(frac(1.93*fault.x+.36*folded.g+.12*w.r)-.5);
      mineral*=1-.32*(1-smoothstep(.001,.075+fwidth(fault.x),seam))*nearRock;
      a*=clamp(mineral,.49,1.52)*(1-.44*crack);
      a*=lerp(float3(.81,.86,.98),float3(1.36,1.23,1.07),seed);
      a=lerp(a,float3(.086,.162,.141),damp*lip*.53);
      [branch] if(_R160Quality>.5 && d<156){
        float4 detail=WEATHER(face*.31+w.rg*.15);
        float fine=1-smoothstep(70,156,d);
        a*=1+(detail.a-.5)*.55*fine;
        n=normalize(n+float3(detail.r-.5,.42*(detail.g-.5),detail.b-.5)*.68*fine);
        diffuse=max(0,dot(n,MoonDir));
      }
      float bank=1-smoothstep(48,122,p.y);
      lamp+=float3(.025,.049,.098)*(.3+rim)*bank;
      lamp+=float3(.036,.082,.098)*rim*(.35+.46*damp);
    }
    if(id==7){
      float x=q.x*.59+seed;
      float aa=min(.36,fwidth(x));
      float width=abs(frac(x)-.5);
      float frame=(1-smoothstep(.428-aa,.476+aa,width));
      float panel=hash2(float2(floor(x),floor(seed*128+.5)));
      float blinds=.84+.16*cos(q.y*16)*(1-smoothstep(.02,.179,fwidth(q.y)));
      float bright=lerp(.069,.88,smoothstep(.18,.65,panel));
      float curtain=1-.32*smoothstep(.21,.4,width)*smoothstep(.27,.75,panel);
      bright*=curtain;
      float3 warm=lerp(float3(.81,.36,.135),float3(1.22,.811,.413),panel);
      float3 tint=lerp(warm,float3(.16,.5,.8),smoothstep(.77,.96,panel));
      float interior=1;
      if(_R160Quality>.5 && d<164){
        float localView=abs(n.x)>abs(n.z)?v.z:v.x;
        float back=x-.26*localView/(.45+view);
        float mullion=1-smoothstep(.026,.066+aa,abs(frac(back+.32)-.5));
        float shade=smoothstep(.27,.61,frac(back+.18*seed));
        float shelf=1-smoothstep(.023,.067+min(.16,fwidth(q.y)*.4),abs(frac(q.y*.531)-.5));
        float nearRoom=1-smoothstep(65,164,d);
        interior-=nearRoom*(.36*mullion+.19*shade+.28*shelf);
       // Recessed brass window frames, curtains, reading lamps and slatted
       // shutters. Vary by bay and storey, preserving a dark window group.
       float row179=q.y*.325;
       float unit179=hash2(float2(floor(x)+seed*39,floor(row179)));
       float2 cell179=frac(float2(back,row179));
       float line179=1-smoothstep(.015,.04+aa,abs(cell179.x-.49));
       float valance179=smoothstep(.73,.87,cell179.y)*step(.46,unit179);
       float lamp179=saturate(1-length((cell179-float2(.26+.44*unit179,.56))*float2(4.3,7.8)));
       float shutter179=smoothstep(.22,.27,unit179);
       tint=lerp(tint,float3(1.04,.64,.31),nearRoom*.24*unit179);
       interior*=1-nearRoom*(.51*line179+.35*valance179+.52*(1-shutter179));
       lamp+=nearRoom*float3(1,.58,.21)*lamp179*lamp179*shutter179*frame;
       a+=nearRoom*float3(.049,.037,.026)*line179;
      }
      lamp+=tint*bright*frame*blinds*(.72+.19*seed)*interior;
      lamp+=float3(.045,.123,.236)*rim;
    }
    if(id==8||id==9||id==25)lamp=a*.83;
    if(id==29){a*=.88+.26*seed;lamp+=float3(.019,.066,.041)*rim;}
    if(id==31){lamp+=float3(.014,.029,.041);}
    if(id==30){a*=.91+.27*WEATHER(q*float2(.032,.74)).r;}
    if(id==22){
      // Cobalt coated objective. Radial sky reflection is referenced to
      // the actual two scope axes, so the rim stays dark in both eyes.
      bool west=p.x<550;
      float r=west?6.47:7.4;
      float3 centre=west?float3(485,130.79,3091):float3(615,129,3181);
      float3 axis=normalize(float3(.714,.64,-.282));
      float3 start=centre+float3(0,r*1.55,0)+axis*(r*1.76+1.835);
      float3 u=normalize(cross(float3(0,0,1),axis));
      float2 lens=float2(dot(p-start,u),dot(p-start,cross(axis,u)))/1.58;
      float radius=saturate(dot(lens,lens));
      float2 h=(lens-float2(.29,-.21))*float2(1,1.74);
      float gleam=exp2(-9*dot(h,h));
      a=float3(.008,.036,.105);
      lamp=float3(.009,.071,.194)*(1-.59*radius)
           +float3(.19,.51,.71)*gleam
           +float3(.036,.161,.33)*smoothstep(.42,.92,radius);
    }
    if(id==13){
      float3 reflected=reflect(-v,n);
      a=float3(.026,.056,.115)+.086*max(0,reflected.y);
      lamp=float3(.221,.122,.040)*smoothstep(-.47,.21,reflected.y);
      lamp+=float3(.053,.146,.209)*(.33+rim);
    }
    if(id==10){
      // Rotating Fresnel housing. A broad optical highlight, never a strobe.
      float angle=.42*_R08Clock+seed*7;
      float shine=saturate(dot(n.xz,float2(cos(angle),sin(angle))));
      lamp=lerp(float3(.34,.81,1.18),float3(2.61,1.93,1.08),Pow4(shine));
    }
    if(id==14)a=seed>.64?float3(.88,.76,.54):seed>.3?float3(.051,.39,.42):a;
    if(id==4||id==12||id==16||id==19||id==20||id==21){
      float glint=Pow4(saturate(dot(n,normalize(v+MoonDir))));
      lamp+=float3(.13,.216,.413)*glint+float3(.029,.062,.11)*rim;
    }
    if((id==4||id==12||id==6)&&d<157 && _R160Quality>.5){
      float2 grid=float2(p.x+.32*p.y+.19*p.z,p.z-.46*p.y);
      float2 uv=id==6?q*float2(.76,3.8):grid*float2(1.22,2.8);
      float2 fw=min(.49,fwidth(uv));
      float2 joint=1-smoothstep(.018-fw,.052+fw,abs(frac(uv+.5)-.5));
      float tileVariation=hash2(floor(uv));
       float seam179=max(joint.x,joint.y);
       float wear179=(1-smoothstep(38,132,d))*(1-smoothstep(.08,.42,max(fw.x,fw.y)));
       a*=1+wear179*(.18*(tileVariation-.5)-.093*seam179);
       lamp+=float3(.033,.056,.081)*rim*wear179*(1-seam179);
      float tone=(tileVariation-.5)*.21-.28*max(joint.x,joint.y);
      a*=1+tone*(1-smoothstep(.12,.62,max(fw.x,fw.y)))*(1-smoothstep(73,157,d));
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
    if(cliff){
      float mist=saturate((123-p.y)*.014);
      col=lerp(col,float3(.097,.135,.237),mist*mist*.68);
    }
    if(id==3||id==17||id==6||id==30)col+=a*float3(.161,.099,.038);
    if(id==3||id==17||id==4||id==12||id==6){
     float grain=WEATHER(q*float2(.079,.163)).r;
     col*=.71+.52*grain;
     col*=.80+.20*smoothstep(125,138,p.y);
    }
    if(id==13){
     float grazing=pow(saturate(1-view),3);
     float3 sky=reflect(-v,n);
     float layer=saturate(.34+sky.y*.93);
     col+=lerp(float3(.003,.012,.039),float3(.069,.108,.16),layer)*(.58+grazing);
     lamp*=.56;
    }
    if(d<91)col=R160Receiver(col,i.ws,TransformObjectToWorldNormal(n),a);
    // Soft shoulder on cabin luminaires, no frame-dependent flashes.
    float peak=max(lamp.r,max(lamp.g,lamp.b));
    lamp*=rcp(1+.62*max(0,peak-.57));
    return display8(air8(col+lamp,p,v,d),1);
   }
   ENDHLSL
  }
 }
}
