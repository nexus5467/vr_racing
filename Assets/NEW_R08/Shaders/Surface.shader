Shader "VRRacing/NewR08/MoonLit" {
 Properties{
 _Tint("Base reflectance",Color)=(.4,.4,.4,1)
 _Base("Albedo",2D)="white"{}
 _Mask("Roughness R / Normal AG",2D)="gray"{}
 _Pack("Metres, normal gain, metalness, roughness",Vector)=(2,.5,0,.5)
 _Opt("Role, normalization, variations, object projection",Vector)=(0,1,0,0)
 _Lamp("Radiance",Color)=(0,0,0,0)
 [HideInInspector] _R09LensCenter("Car position",Vector)=(0,0,0,0)
 [HideInInspector] _R09LensAxis("Car heading",Vector)=(0,0,0,0)
 [HideInInspector] _R09LensSide("Car right",Vector)=(0,0,0,0)
 }
 SubShader{
  Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
  Pass{
  Tags{"LightMode"="SRPDefaultUnlit"}
  Cull Off ZWrite On
  HLSLPROGRAM
  #pragma target 3.5
  #pragma vertex vert
  #pragma fragment frag
  #pragma multi_compile_instancing
  #include "Nocturne.hlsl"
  #include "../../NEW_R10/Shaders/R160Light.hlsl"
  #include "../../NEW_R10/Shaders/R160Asphalt.hlsl"
  TEXTURE2D(_Base);SAMPLER(sampler_Base);
  TEXTURE2D(_Mask);SAMPLER(sampler_Mask);
  TEXTURE2D(_R08Snow);SAMPLER(sampler_R08Snow);
  TEXTURE2D(_R08SnowNR);SAMPLER(sampler_R08SnowNR);
  TEXTURE2D(_R08Ice);SAMPLER(sampler_R08Ice);
  TEXTURE2D(_R08IceNR);SAMPLER(sampler_R08IceNR);
  TEXTURE2D(_R08ShadowPeak);SAMPLER(sampler_R08ShadowPeak);
  TEXTURE2D(_R08ShadowCity);SAMPLER(sampler_R08ShadowCity);
  TEXTURE2D(_R08ShadowDock);SAMPLER(sampler_R08ShadowDock);
  CBUFFER_START(UnityPerMaterial)
  float4 _Tint,_Pack,_Opt,_Lamp;
  float4 _R09LensCenter,_R09LensAxis,_R09LensSide;
  CBUFFER_END
  float4 _R09Environment; // ocean, moon, suspension, harbour
  struct App {float4 v:POSITION;float3 normal:NORMAL;UNITY_VERTEX_INPUT_INSTANCE_ID};
  struct Vis {
   float4 clip:SV_POSITION;float3 pos:TEXCOORD0;float3 n:TEXCOORD1;
   float3 local:TEXCOORD2;float3 axis:TEXCOORD3;float3 focus:TEXCOORD4;float3 ws:TEXCOORD5;
   UNITY_VERTEX_OUTPUT_STEREO
  };
  Vis vert(App i){
   Vis o;UNITY_SETUP_INSTANCE_ID(i);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
   float3 pos=TransformObjectToWorld(i.v.xyz);
   o.ws=pos;o.clip=TransformWorldToHClip(pos);o.pos=route(pos);o.n=dir8(TransformObjectToWorldNormal(i.normal));
   o.axis=i.normal;o.local=i.v.xyz*float3(length(unity_ObjectToWorld._m00_m10_m20),length(unity_ObjectToWorld._m01_m11_m21),length(unity_ObjectToWorld._m02_m12_m22));
   o.focus=route(TransformObjectToWorld(float3(0,0,0)));
   return o;
  }
  float shadowMap(float3 p,float3 n,float3 c,float span,float res,TEXTURE2D_PARAM(map,sam)){
   float3 p0=p-c;
   float2 xy=float2(dot(p0,float3(.837166,0,.546949)),dot(p0,float3(.293605,.843706,-.449395)))/span+.5;
   if(any(xy<.001)||any(xy>.999))return 1;
   float delta=span/res;
   float z=dot(p0,MoonDir)+delta*(.57+1.9*(1-saturate(dot(n,MoonDir))));
   float2 f=frac(xy*res-.5);float2 dx=float2(.5/res,0);
   float a=SAMPLE_TEXTURE2D_LOD(map,sam,xy-dx.xy-dx.yx,0).r;
   float b=SAMPLE_TEXTURE2D_LOD(map,sam,xy+dx.xy-dx.yx,0).r;
   float d=SAMPLE_TEXTURE2D_LOD(map,sam,xy-dx.xy+dx.yx,0).r;
   float e=SAMPLE_TEXTURE2D_LOD(map,sam,xy+dx.xy+dx.yx,0).r;
   float4 lit=saturate(1+(z-float4(a,b,d,e))/delta);
   return lerp(lerp(lit.x,lit.y,f.x),lerp(lit.z,lit.w,f.x),f.y);
  }
  float shade(float3 p,float3 n,int id){
   if(_R08Lean>.5)return 1;
   if(id==2)return shadowMap(p,n,float3(100,340,2600),6300,2048,TEXTURE2D_ARGS(_R08ShadowPeak,sampler_R08ShadowPeak));
   if(abs(p.x-529.54)<77 && abs(p.z-3810)<99 && p.y<192)return shadowMap(p,n,float3(529.54,132,3810),238,1024,TEXTURE2D_ARGS(_R08ShadowDock,sampler_R08ShadowDock));
   if(p.z>3260)return lerp(1,shadowMap(p,n,float3(502,240,4080),1600,1536,TEXTURE2D_ARGS(_R08ShadowCity,sampler_R08ShadowCity)),smoothstep(3260,3310,p.z));
   return 1;
  }
  float3 fres(float3 f0,float l){float u=1-saturate(l);float v=u*u;return f0+(1-f0)*v*v*u;}
  float3 sunlit(float3 a,float3 n,float3 v,float3 l,float rough,float metal){
   float nl=saturate(dot(n,l)),nv=max(.03,dot(n,v));
   float3 h=normalize(v+l);
   float nh=saturate(dot(n,h)),lh=saturate(dot(h,l));
   float r2=rough*rough;float r4=r2*r2;
   float den=nh*nh*(r4-1)+1;
   float D=r4/(3.141592*den*den+.00001);
   float k=rough+1;k=k*k*.125;
   float V=.25/(lerp(nv,1,k)*lerp(nl,1,k)+.001);
   float3 F=fres(lerp(float3(.04,.04,.04),a,metal),lh);
   return (a*(1-F)*(1-metal)*.31831+min(4,D*V)*F)*nl;
  }
  float3 ambient(float3 a,float3 n,float3 v,float rough,float metallic){
   float3 R=reflect(-v,n);
   float y=saturate(n.y*.53+.5);
   float3 sky=lerp(float3(.034,.043,.102),float3(.176,.292,.57),y);
   float3 glint=lerp(float3(.026,.041,.085),float3(.33,.51,.93),saturate(R.y*1.6+.31));
   glint+=float3(.36,.215,.127)*pow(1-abs(R.y),6);
   float3 F=fres(lerp(float3(.032,.032,.036),a,metallic),saturate(dot(v,n)));
   return (1-metallic)*a*sky+glint*F*(1-rough*.89);
  }
  half4 frag(Vis i):SV_Target{
   UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
   float3 p=i.pos;
   float3 eye=route(GetCameraPositionWS());float3 view=eye-p;
   float dist=max(length(view),.0001);view/=dist;
   float3 n=normalize(i.n+float3(0,.000001,0));
   n=dot(view,n)<0?-n:n;
   int role=(int)(_Opt.x+.1);
   float3 local=lerp(p,i.local,_Opt.w);
   float3 faceAxis=abs(lerp(n,i.axis,_Opt.w));
   float3 t=faceAxis.x>faceAxis.z?float3(0,0,1):float3(1,0,0);
   float3 b=faceAxis.y>max(faceAxis.x,faceAxis.z)?float3(0,0,1):float3(0,1,0);
   t=b.z>.5?float3(1,0,0):t;
   float2 coord=float2(dot(local,t),dot(local,b));
   float2 uv=coord/max(.001,_Pack.x);
   float3 tint=_Tint.rgb;float3 emit=_Lamp.rgb;
   float3 albedo=tint;float rough=_Pack.w,metal=_Pack.z;
   float day=smoothstep(3470,3810,p.z);
   if(role==5){
    float gain=1+.23*max(0,dot(n,view));
    return display8(air8(emit*gain,p,view,dist),1);
   }
   if(role==4){
    // A stable mix of lit and unlit bays, no per-frame randomisation.
    float2 cell=floor((local.xy+float2(local.z*.105,0)+.35)/max(.75,_Pack.x));
    float choice=hash2(cell+floor(i.focus.xz*.45));
    float3 color=lerp(float3(.031,.081,.155),lerp(float3(.63,.172,.046),float3(1.34,.758,.285),choice),smoothstep(.16,.31,choice));
    float fr=pow(1-saturate(dot(view,n)),3);
    // Curtain position, room temperature and occasional soft light changes are fixed per bay.
    float2 bay=frac((local.xy+float2(local.z*.105,0)+.35)/max(.75,_Pack.x));
    float seed=hash2(cell.yx+floor(i.focus.zx*.17)+5.31);
    float nearBay=1-smoothstep(62,190,dist);
    float blind=1-.53*nearBay*smoothstep(.44,.52,seed)*(1-smoothstep(.24,.31,bay.y+.19*seed));
    float curtain=1-.27*nearBay*(1-smoothstep(.047,.097,abs(bay.x-.6+.37*seed)));
    float movement=1-.32*step(.79,seed)*smoothstep(.81,.97,sin(_R08Clock*.28+choice*97));
    float3 glass=lerp(color,color.bgr*float3(.75,.95,1.05),smoothstep(.84,.94,choice)*.65);
    return display8(air8(glass*(.92+fr*.23)*emit*blind*curtain*movement+.046*fr,p,view,dist),1);
   }
   if(role==6){
    float4 wave=WEATHER(float2(p.x*.024+p.z*.049,p.y*.006+_R08Clock*.018));
    return display8(air8(lerp(float3(.035,.265,.51),float3(.59,.91,1.04),wave.a*wave.a)*(.4+.7*saturate((p.y-55)/120)),p,view,dist),1);
   }
   if(_Opt.y>0){
    float3 base=SAMPLE_TEXTURE2D(_Base,sampler_Base,uv).rgb;
    float lum=dot(base,float3(.26,.67,.07));
    float4 rm=SAMPLE_TEXTURE2D(_Mask,sampler_Mask,uv);
    albedo=tint*clamp(lerp(base,lum.xxx,_Opt.z)*_Opt.y,.25,2.41);
    float2 slope=(rm.ag*2-1)*_Pack.y;
    float3 hN=slope.x*t+slope.y*b;
    if(role==1){
     // Mip-filtered distant aggregate. Dampen specular scintillation at grazing incidence.
     hN*=.44;
    }
    n=normalize(n+(hN-n*dot(n,hN))*saturate(1-dist/(_Pack.x*175+1)));
    rough=clamp(rough+(.95*rm.r-.54)*.68,.145,.965);
   }
   if(role==2 || role==3){
    // Large erosion variation, followed by slope- and height-dependent accumulation.
    float2 grid=float2(p.x+p.z*.48,p.y-p.z*.68);
    float4 w=WEATHER(grid/499);
    float4 d=WEATHER(grid/125.8+float2(.2,.23)*w.a);
    float3 rock=albedo*lerp(.43,1.61,w.a*.63+d.a*.37);
    if(role==2){
     float2 su=grid/80;
     float4 snow=SAMPLE_TEXTURE2D(_R08Snow,sampler_R08Snow,su);
     float4 nr=SAMPLE_TEXTURE2D(_R08SnowNR,sampler_R08SnowNR,su);
     float2 microUV=coord/2;
     float3 surface=SAMPLE_TEXTURE2D(_R08Ice,sampler_R08Ice,microUV).rgb;
     float4 iceNR=SAMPLE_TEXTURE2D(_R08IceNR,sampler_R08IceNR,microUV);
     float nearSnow=saturate(1-dist*.003);
     float slope=saturate(n.y);
     float snowEdge=smoothstep(117,531,p.y+(w.a-.53)*182);
     float mask=smoothstep(.50,.73,slope+.38*snowEdge+.25*(d.a-.47)+.19*(snow.g-.23))*smoothstep(109,256,p.y);
     mask=saturate(mask+.58*smoothstep(593,796,p.y));
     float3 ice=float3(.69,.81,.97)*clamp(lerp(snow.g*3.88,surface.r*2.5,nearSnow),.41,1.36);
     albedo=lerp(rock,ice,mask);
     float2 bump=lerp(nr.ag,iceNR.ag,nearSnow)*2-1;
     n=normalize(n+mask*.41*float3(.85*bump.x,bump.y,-.66*bump.x));
     rough=lerp(.73,.52+.29*nr.r,mask);
    }else{
     float depth=saturate((i.focus.y-p.y)/96);
     albedo=rock*lerp(1,.43,depth);
     albedo=lerp(albedo,float3(.055,.159,.14),smoothstep(.39,.68,w.a)*saturate(n.y-.11)*.68);
    }
   }
   float occlusion=role==8?1:shade(p,n,role);
   float3 lit=ambient(albedo,n,view,rough,metal)*(.66+.34*occlusion);
   if(role==1||role==10)lit*=.135;
   float3 L=MoonDir;
   float3 moon=sunlit(albedo,n,view,L,rough,metal)*float3(.96,1.68,2.54);
   float rim=saturate(1-dot(n,view));rim*=rim*rim;
   float3 moonEdge=rim*float3(.082,.204,.386)*saturate(dot(n,L)+.22);
   lit+=(moon+moonEdge)*(.14+.86*occlusion);
   if(role==1){
    float grit=dot(albedo,float3(3,7,1));
    float2 coords=p.xz;
    float l=WEATHER(coords*.047).b;
    float dark=WEATHER(coords*.018).a;
    float retro=saturate((.18+grit*.73)*.61+l*.19+dark*.31);
    float3 N=normalize(n+float3(.00,.06,.0));

    float sheen=lerp(.26,.74,saturate(.62-rough*.67+dark*.66));
    float3 night=albedo*float3(.15,.215,.285)+float3(.013,.024,.052)*sheen;
    float3 header=reflect(-view,N);
    float silver=pow(saturate(dot(header,normalize(float3(-.47,.16,.89)))),23);
    night+=float3(.043,.084,.144)*sheen*silver;
    float variation=lerp(.46,1.27,retro)+.14*dark;
    lit=night*variation*(.41+.59*occlusion);
   }
   if(role==10)lit=albedo*float3(.19,.31,.48)+moon*.21;

   if(role==2){
    float glow=saturate(dot(n,normalize(float3(.83,.39,-.21))));lit*=lerp(.74,1,smoothstep(410,673,p.y));
    lit+=float3(.268,.368,.527)*albedo*glow;
    lit+=float3(.51,.266,.166)*albedo*glow*glow*smoothstep(300,740,p.y);
   }
   if(role==1||role==7||role==10){
    float3 v2=p-eye;float gap=length(v2.xz);
    float spot=exp2(-gap*.058);
    float beam=spot*spot;
    if(_R159Response.w>.5){
     float3 worldNormal=_R08WorldToRoute[3][3]>.5?mul(n,(float3x3)_R08WorldToRoute):n;
     lit=R159Pavement(lit,i.ws,worldNormal,albedo,.23);
     if(worldNormal.y<.65)lit=R160Receiver(lit,i.ws,worldNormal,albedo);
    }else lit+=beam*(albedo*float3(.71,.84,.97)+.001);
    if(role==7)lit=lit*.45+float3(.06,.09,.13);
    if(role==1){
     if(i.ws.x < -8687.2)lit=R160Joint(lit,-i.ws.x-8687.2,83,fwidth(i.ws.x));
     float wav=WEATHER(p.xz*.037).a;
     float3 ref=reflect(-view,n);
     float streak=pow(saturate(dot(ref,normalize(float3(-.48,.018,.85)))),34);
     lit+=float3(.022,.048,.076)*streak*wav;
     lit+=float3(.097,.044,.021)*day*(.15+.85*pow(saturate(abs(p.x-529.53)/12),3))*wav;
    }
    if(role==10){
     float join=frac((p.z+p.x)*.19);
     float weld=.71+.29*smoothstep(0,.025,min(join,1-join));

     lit=lit*weld+float3(.002,.006,.009)+float3(.04,.015,.005)*day;
     if(abs(n.y)<.52 && p.z>2945 && !(p.z<3278 && abs(p.x-529.534)>11.3)){
      float y=p.y-126;
      float u=frac((p.z-2945)/6);
      float marker=(1-smoothstep(.024,.048,abs(y-.88)))*smoothstep(.09,.115,u)*(1-smoothstep(.34,.371,u));
      lit+=lerp(float3(.078,.494,.632),float3(.81,.242,.023),day)*marker;
     }
    }
   }
   if(role==11){
    float3 reflection=reflect(-view,n);
    float3 clear=fres(float3(.046,.046,.046),dot(n,view));
    float angle=dot(reflection,normalize(float3(-.31,.53,.79)));
    float strip=exp2(-abs(reflection.y-.24)*27);
    float hot=pow(abs(angle),96);
    float3 coat=albedo*(.32+.6*saturate(n.y)+.52*saturate(dot(n,L)));
    coat+=clear*(.51*lerp(float3(.02,.03,.06),float3(.41,.57,.89),saturate(reflection.y+.15))+float3(2.23,2.61,3.04)*strip+float3(6,6.7,8)*hot);
    coat+=float3(.23,.117,.054)*day*pow(saturate(1-abs(reflection.y+.08)),13);
    float4 e = _R09Environment;
    float3 env = lerp(float3(1,1,1), float3(.32,.64,.79), e.x);
    env = lerp(env, float3(.39,.49,.68), e.y);
    env = lerp(env, float3(.68,.53,.81), e.z);
    float rim = saturate(1-dot(view,n));
    coat = coat*env + (rim*rim)*(.022+.107*strip) *
        (e.x*float3(.03,.88,1.0) + e.y*float3(.42,.56,1) + (e.w+.48*e.z)*float3(1,.39,.115));
    coat=R160Receiver(coat,i.ws,_R08WorldToRoute[3][3]>.5?mul(n,(float3x3)_R08WorldToRoute):n,albedo);
    return display8(air8(coat+emit,p,view,dist),1);
   }
   if(role==8){
    lit=R160Receiver(lit,i.ws,_R08WorldToRoute[3][3]>.5?mul(n,(float3x3)_R08WorldToRoute):n,albedo);
    // The 812 shares one atlas slot between headlights, tail lenses and plate.
    if(_R09LensCenter.w>.5){
     float3 q=p-route(_R09LensCenter.xyz);
     float lateral=abs(dot(q,dir8(_R09LensSide.xyz)));
     float fore=dot(q,dir8(_R09LensAxis.xyz));
     if(fore>0)return display8(float3(.37,.43,.55)+lit*.16,1);
     if(lateral<.41)return display8(float3(.054,.067,.093),1);
    }
    lit=lit*.38+float3(.055,.082,.153)*albedo+float3(.003,.011,.022)*saturate(n.y)+float3(.012,.004,.002)*day*(1-saturate(n.y));
    return display8(lit+emit,1);
   }
   // Pools of lamplight at 24 m dock bays; no individual shadow maps per luminaire.
   // Feather the harbour fill and specular edge across the entire merge.
   float dock=smoothstep(3670,3698,p.z)*(1-smoothstep(3920,3950,p.z))*
       (1-smoothstep(63,71,abs(p.x-529.53)))*(1-smoothstep(165,176,p.y));
   if(dock>0){
    float3 q=float3(abs(p.x-529.534)-38,p.y-130.31,frac((p.z-3756.376)/24+.5)*24-12);
    float3 ray=float3(q.x*sign(p.x-529.534),q.y,q.z);
    float lamp=saturate(1-length(ray)/19);lamp*=lamp*dock;
    lit+=sunlit(albedo,n,view,normalize(-ray+.0001),rough,metal)*float3(9.7,5.6,2.6)*lamp+albedo*float3(.174,.086,.031)*lamp;
   }
   float skyline=smoothstep(3150,3350,p.z)*smoothstep(114,124,p.y)*(1-dock);
   if(skyline>0){
     float3 beforeHarbour=lit;
     float band=WEATHER((p.xz+p.y*float2(.11,.86))/295).a;
     float3 spill=float3(.32,.143,.039)*saturate(.32+band)*(.44+.42*saturate(-n.y));
     if(role==3){
       float under=saturate((i.focus.y-p.y)*.017);
       lit+=float3(.008,.037,.067)*under*(.26+.86*band)+float3(.07,.068,.131)*rim;
       lit=lerp(lit,float3(.106,.157,.32),.22*under*band);
     }else{
       lit+=spill*albedo;
       lit+=float3(.046,.143,.193)*rim*(role==1?.46:1);
     }
     lit=lerp(beforeHarbour,lit,skyline);
    }
   if(role==9)lit+=float3(.069,.035,.013)*albedo;
   if(role==3||role==2){
    float cloud=WEATHER(p.xz*.0024+float2(.00072,-.00028)*_R08Clock).a;
    float band=saturate((126+cloud*118-p.y)/108);
    lit=lerp(lit,float3(.131,.194,.352),band*.53*cloud);
   }
   if(role==0 && p.y<122 && p.z>2670){
    float bank=WEATHER(p.xz*.004+float2(0,.00032*_R08Clock)).a;lit=lerp(lit,float3(.152,.221,.383),saturate((118+39*bank-p.y)/72)*.98);
   }
   return display8(air8(lit+emit,p,view,dist),1);
  }
  ENDHLSL
  }
 }
}
