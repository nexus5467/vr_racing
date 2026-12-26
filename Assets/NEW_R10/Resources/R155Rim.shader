Shader "VRRacing/R155/Rims"
{
 Properties {
  _Gallery("Indoor",Float)=0
  _Bay("Gallery bay",Float)=0
  _Finish("Stock / silver / carbon / bronze",Float)=0
  _Caliper("Red / yellow / blue / orange",Float)=0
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
    o.ws=TransformObjectToWorld(i.p.xyz);o.pos=TransformWorldToHClip(o.ws);
    o.n=TransformObjectToWorldNormal(i.n);o.local=i.p.xyz;
    o.uv=i.uv;
    half3 dye=i.c.rgb*i.c.rgb;
    int kind=(int)(i.uv.x+.5);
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
    [branch] if(type>2.5 && type<5.5 && nearby>0){
     float angle=atan2(i.local.z,i.local.y)*.159154943;
     if(tyre){
      if(type<3.5){
       float rings=abs(frac((radius-.286)*143)-.5);
       float rib=1-smoothstep(.048,.14+pixel*46,rings);
       float bead=1-smoothstep(.00065,.0012+pixel,abs(radius-.296));
       float band=1-smoothstep(.0038,.005+pixel,abs(radius-.286));
       float index=abs(frac(angle*8)-.5);
       float ticks=1-smoothstep(.21,.30+pixel*12,abs(frac(angle*112+(radius-.286)*21)-.5));
       // Alternating embossed sidewall blocks and finely ribbed mould lines.
       float stamp=band*(1-smoothstep(.17,.21,index))*ticks;
       pigment*=1+nearby*(.23*bead+.29*stamp)-fine*.17*rib;
       gloss+=.09*stamp*nearby;
      }else{
       float shoulder=smoothstep(.076,.121,width);
       float lane=floor((width+.0255)/.051);
       float phase=angle*46+width*5.3+.32*lane+shoulder*.24;
       float block=abs(frac(phase)-.5);
       float cut=1-smoothstep(.042,.083+pixel*10,block);
       float crossCut=abs(frac(angle*92-width*6.9)-.5);
       float sipe=1-smoothstep(.025,.083+pixel*21,crossCut);
       pigment*=1+nearby*(.06-.65*cut)-fine*sipe*.28;
       gloss*=1-.67*cut*nearby;
      }
     }else{
      float2 delta=float2((frac(angle*30+radius*9)-.5)*radius*.20944,
                          (frac(radius*53+.23)-.5)*.01887);
      float hole=length(delta);
      half bore=1-smoothstep(.0021,.003+pixel,hole);
      half lip=1-smoothstep(.0002,.0007+pixel,abs(hole-.0035));
      pigment*=1+nearby*(.16*lip-.91*bore)+fine*.069*sin(radius*3350);
      gloss*=1-nearby*bore*.87;
     }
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
    lit+=env*(.004+.218*metal)+key*flash*(.005+.33*metal);
    if(tyre)lit*=1-.24*smoothstep(.34,.94,n.y);
    lit*=ao*(.9+.1*n.y);
    return half4(lit/(1+.28*lit),1);
   }
   ENDHLSL
  }
 }
}
