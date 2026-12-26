Shader "VRRacing/R155/Rims"
{
 Properties {
  _Gallery("Indoor",Float)=0
  _Bay("Gallery bay",Float)=0
  _Finish("Stock / silver / carbon / bronze",Float)=0
  _Caliper("Red / yellow / blue / orange",Float)=0
  [HideInInspector] _R156Patch("Local ground plane and squeeze",Vector)=(0,1,0,0)
  [HideInInspector] _R156Rotor("Disc heat, radius, flange, speed fade",Vector)=(0,.18,.235,0)
 }
 SubShader {
  Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" "RenderType"="Opaque" }
  Pass {
   Cull Back ZWrite On
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_instancing
   #include "../Shaders/Light.hlsl"
   float4 _R148Bays[12];
   float4 _R144Sky,_R144Source,_R144Edges;
   CBUFFER_START(UnityPerMaterial)
    float _Gallery,_Bay,_Finish,_Caliper;
    float4 _R156Patch,_R156Rotor;
   CBUFFER_END

   struct A {
    float4 p:POSITION;float3 n:NORMAL;half4 c:COLOR;float2 uv:TEXCOORD0;
    UNITY_VERTEX_INPUT_INSTANCE_ID
   };
   struct V {
    float4 pos:SV_POSITION;float3 ws:TEXCOORD0;float3 n:TEXCOORD1;
    half4 color:TEXCOORD2;float3 local:TEXCOORD3;half2 uv:TEXCOORD4;
    UNITY_VERTEX_OUTPUT_STEREO
   };
   V vert(A i){
    V o;UNITY_SETUP_INSTANCE_ID(i);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    float3 p=i.p.xyz,normal=i.n;
    half3 dye=i.c.rgb*i.c.rgb;
    int kind=(int)(i.uv.x+.5);
    // Rubber only. Texture coordinates stay on the original carcass while
    // successive tread blocks pass through the stationary contact patch.
    [branch] if((kind==3||kind==4)&&_R156Patch.w>.000001){
     float3 plane=_R156Patch.xyz;
     float d=_R156Patch.w;
     float radius=length(p.yz);
     float down=-dot(p.yz,plane.yz)/max(.1,radius);
     float patch=smoothstep(.72,.971,down);
     float wall=smoothstep(_R156Rotor.z+.003,.283,radius)*(1-smoothstep(.295,.320,radius));
     float bulge=patch*wall;
     p.x+=sign(p.x)*min(.0085,.38*d)*bulge;
     // Preserve the three recessed water channels even along the flat patch.
     float channel=abs(p.x)<.071 && radius>.319 ? max(0,.325-radius):0;
     float overlap=d-.325-dot(p,plane)+channel;
     float softness=.002;
     float ease=max(0,softness-abs(overlap));
     float lift=max(0,overlap)+ease*ease/(4*softness);
     p.yz+=plane.yz*(max(lift,.13*d*bulge)/max(.22,dot(plane.yz,plane.yz)));
     float flatten=smoothstep(-.002,.006,overlap)*smoothstep(.297,.323,radius);
     normal=lerp(normal,-plane,flatten*.83);
     normal.yz+=plane.yz*bulge*(.29*radius-.083)*94*d/.012;
     dye*=1-.31*smoothstep(.278,.323,-dot(p,plane));
    }
    o.ws=TransformObjectToWorld(p);o.pos=TransformWorldToHClip(o.ws);
    o.n=TransformObjectToWorldNormal(normal);o.local=i.p.xyz;
    o.uv=i.uv;
    if(_Finish>.5 && (kind==1||kind==2||kind==8)){
     half3 colour=_Finish<1.5?half3(.68,.73,.79):_Finish<2.5?half3(.049,.057,.071):half3(.47,.265,.107);
     if(kind==1)dye=colour;
     if(kind==2)dye=lerp(dye,colour,.43);
     if(kind==8)dye=lerp(dye,colour*.24,.61);
    }
    if(kind==6)dye=_Caliper<.5?half3(.93,.037,.021):_Caliper<1.5?half3(1,.64,.017):
                          _Caliper<2.5?half3(.026,.22,.92):half3(1,.21,.013);
    o.color=half4(dye,i.c.a);
    return o;
   }

   half4 frag(V i):SV_Target {
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    float3 n=SafeNormalize(i.n),v=GetWorldSpaceNormalizeViewDir(i.ws),r=reflect(-v,n);
    half3 pigment=i.color.rgb;
    half gloss=i.color.a,ao=i.uv.y;
    half type=i.uv.x;
    bool tyre=type>2.5 && type<4.5;
    float radius=length(i.local.yz);
    float width=abs(i.local.x);
    // Use the spatial pixel footprint before wrapping polar coordinates. This
    // keeps the sidewall and the drilled track stable in oblique stereo views.
    float pixel=max(.00003,max(length(ddx(i.local)),length(ddy(i.local))));
    float nearby=1-smoothstep(.002,.009,pixel);
    float fine=1-smoothstep(.00045,.0027,pixel);
    half3 radiant=0;
    half specMask=1;
    float motion=1-_R156Rotor.w;
    [branch] if(tyre && nearby>0){
     float angle=atan2(i.local.z,i.local.y)*.159154943;
     if(type<3.5){
      // Fine mould ribs, raised twin cords and two densities of lettering-like
      // relief. The bands scale with the free sidewall of each rim profile.
      float height=.304-_R156Rotor.z;
      float wall=(radius-_R156Rotor.z)/height;
      float rings=abs(frac((radius-.286)*202)-.5);
      float rib=1-smoothstep(.055,.15+pixel*50,rings);
      float cords=min(abs(wall-.29),abs(wall-.83))*height;
      float bead=1-smoothstep(.00058,.00135+pixel,cords);
      float band=1-smoothstep(.105,.14+pixel/height,abs(wall-.56));
      float index=abs(frac(angle*8)-.5);
      float slot=frac(angle*112+(wall-.56)*.98);
      float ticks=1-smoothstep(.21,.29+pixel*13,abs(slot-.5));
      float stamp=band*(1-smoothstep(.16,.21,index))*ticks*motion;
      float edge=band*(1-smoothstep(.16,.21,index))*(.5-slot)*ticks;
      float stipple=sin(angle*1608.495+radius*1963)*sin(radius*1590);
      pigment*=1+nearby*(.29*bead+.46*stamp)+fine*(motion*(.56*edge+.083*stipple)-.20*rib);
      gloss+=nearby*(.13*stamp+.085*bead);
     }else{
      float shoulder=smoothstep(.076,.121,width);
      float lane=floor((width+.0255)/.051);
      float phase=angle*46+width*5.3+.32*lane+shoulder*.24;
      float block=abs(frac(phase)-.5);
      float cut=1-smoothstep(.042,.083+pixel*10,block);
      float crossCut=abs(frac(angle*92-width*6.9)-.5);
      float sipe=1-smoothstep(.025,.083+pixel*21,crossCut);
      pigment*=1+nearby*lerp(-.032,.06-.65*cut,motion)-motion*fine*sipe*.28;
      gloss*=1-.67*cut*nearby*motion;
     }
    }
    [branch] if(type>4.5 && type<5.5){
     float outer=_R156Rotor.y;
     float track=saturate((radius/outer-.59)/.395);
     float edge=1-smoothstep(.0,.115,min(track,1-track));
     float heat=_R156Rotor.x;
     // The outer swept band warms first. A narrow bronze temper line spreads
     // to a violet tint before the hottest part begins to radiate.
     float annulus=1-smoothstep(.19,.55,abs(track-.62));
     float warm=heat*(.62+.38*annulus);
     float bore=0;
     [branch] if(nearby>0){
      float angle=atan2(i.local.z,i.local.y)*.159154943;
      float ringSpacing=(outer*.41-.016)/3;
      float row=(radius-outer*.59-.008)/ringSpacing;
      float cell=floor(row+.5);
      float2 offsets=float2((frac(angle*26+.16*cell+.018*cell*cell)-.5)*radius*.24166,
                            (row-cell)*ringSpacing);
      float dist=length(offsets);
      float drill=1-smoothstep(.00215,.0030+pixel*.56,dist);
      float bevel=1-smoothstep(.00034,.00095+pixel*.42,abs(dist-.00345));
      float limit=step(0,cell)*step(cell,3);
      bore=nearby*limit*lerp(.027,drill,motion);
      pigment*=1+nearby*motion*limit*bevel*(.20+.12*offsets.y/.004)-.93*bore;
      specMask=1-.955*bore;
      float scoring=sin(radius*2870+sin(radius*423)*1.8);
      float finePass=sin(radius*6421+scoring*.34);
      float trackWear=sin(radius*919+sin(radius*73));
      pigment*=1+nearby*.044*trackWear+fine*.086*scoring+.038*fine*fine*finePass;
      gloss+=fine*(.079*scoring+.042*finePass);
     }
     pigment*=1-.32*edge;
     pigment*=lerp(half3(1,1,1),half3(1.19,.81,.52),smoothstep(.045,.30,warm));
     pigment*=lerp(half3(1,1,1),half3(.76,.75,1.53),smoothstep(.29,.55,warm));
     radiant=half3(1,.102,.013)*smoothstep(.38,.96,warm)*(.81+.57*annulus)*specMask;
     radiant+=half3(.51,.24,.027)*smoothstep(.78,1,warm)*specMask;
    }
    half3 sky,key;
    float3 dir;
    half strip;
    if(_Gallery>.5){
     float4 bay=_R148Bays[clamp((int)round(_Bay),0,11)];
     dir=SafeNormalize(bay.xyz+float3(0,3.6,-1)-i.ws);
     sky=half3(.47,.54,.64)*(.7+.53*bay.w);
     key=half3(1,.918,.816)*(.45+.83*bay.w);
     strip=exp2(-64*abs(abs(r.y+.11*r.z)-.49))+.37*exp2(-41*abs(r.y-.18));
    }else{
     Light sun=GetMainLight();
     dir=sun.direction;
     sky=lerp(R10Night(),_R144Sky.rgb,_R144Edges.w);
     key=lerp(min(sun.color,1.5)*R10Night(),_R144Source.rgb,_R144Edges.w);
     strip=exp2(-29*abs(r.y-.17))*.66;
    }
    half fres=Pow4(1-saturate(dot(n,v)));
    half facing=saturate(dot(n,dir));
    half3 lit=pigment*(sky*(.45+.22*n.y)+key*(.1+.54*facing));
    half flash=exp2((saturate(dot(r,dir))-1)*lerp(18,114,gloss));
    half metal=gloss*gloss;
    half3 env=sky*(.27+.24*r.y+.23*fres+1.24*strip);
    [branch] if(_Gallery<.5 && gloss>.44){
     env=env*.51+.68*R10Env(r,lerp(3.8,1.2,gloss))*sky;
    }
    lit+=(env*(.004+.218*metal)+key*flash*(.005+.33*metal))*specMask;
    if(tyre)lit*=1-.24*smoothstep(.34,.94,n.y);
    lit*=ao*(.9+.1*n.y);
    lit+=radiant;
    return half4(lit/(1+.28*lit),1);
   }
   ENDHLSL
  }
 }
}
