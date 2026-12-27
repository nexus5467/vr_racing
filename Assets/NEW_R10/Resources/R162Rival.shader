Shader "VRRacing/R162/Rival" {
 Properties{
  _Pigment("Original livery",Color)=(.3,.34,.4,1)
  _FrontHub("Front half-track, axle Z, radius, lift",Vector)=(.83,1.358,.36,.036)
  _RearHub("Rear half-track, axle Z, radius, lift",Vector)=(.85,-1.353,.36,.036)
  _Model("Vehicle slot",Float)=0
  _Entry("Door number and team",Vector)=(1,2,0,0)
  _Gear("Spin, steer, brake, suspension",Vector)=(0,0,0,0)
 }
 SubShader{
  Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry-5"}
  Pass{
   Tags{"LightMode"="SRPDefaultUnlit"}
   Cull Off ZWrite On
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_instancing
   #include "../Shaders/Light.hlsl"
   #include "../Shaders/R160Light.hlsl"
   #include "../Shaders/R166Marks.hlsl"
   #include "../Shaders/R167Panel.hlsl"
   CBUFFER_START(UnityPerMaterial)
    float4 _Pigment,_Gear,_FrontHub,_RearHub,_Entry;
    float _Model;
   CBUFFER_END
   struct A { float4 p:POSITION;float3 n:NORMAL;float2 uv:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID };
   struct B { float4 clip:SV_POSITION;float3 p:TEXCOORD0;float3 n:TEXCOORD1;float4 local:TEXCOORD2;UNITY_VERTEX_OUTPUT_STEREO };
   float2 turn(float2 v,float a){
    float s,c;sincos(a,s,c);
    return float2(c*v.x-s*v.y,s*v.x+c*v.y);
   }
   B vert(A i){
    B o;UNITY_SETUP_INSTANCE_ID(i);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    float3 p=i.p.xyz,n=i.n;int tag=(int)round(i.uv.x);
    float3 local=p;
    p.y+=_FrontHub.w;
    if(tag>=10&&tag<22){
     bool fixedPart=tag>=18;
     int corner=fixedPart?(tag-18):((tag-10)>>1);
     bool front=corner<2;
     float4 a=front?_FrontHub:_RearHub;
     float3 hub=float3(((corner&1)==0?-1:1)*a.x,a.z,a.y);
     float3 q=p-hub;
     if(!fixedPart){
      // The old 812 decimator left a few displaced tread corners.
      // Limit them to the actual tyre circumference before rotation.
      if(_Model<.5&&(tag&1)==1){
       float radius=length(q.yz);
       q.yz*=lerp(1,a.z/max(.01,radius),smoothstep(.300,.344,radius));
      }
      float spin=_Gear.x*(.5*(_FrontHub.z+_RearHub.z)/a.z);
      q.yz=turn(q.yz,spin);
      n.yz=turn(n.yz,spin);
      if((tag&1)==1){
       // R14.35. Rivals have no wheel colliders. Limit decimated tyre
       // vertices to their own support plane and soften the lower sidewall.
       float shoulder=smoothstep(.871,.985,-q.y/a.z);
       q.y=max(q.y,-a.z);
       q.x+=sign(q.x)*.0023*shoulder;
       n.y=lerp(n.y,-1,shoulder*.23);
      }
     }
     if(front){q.xz=turn(q.xz,-_Gear.y);n.xz=turn(n.xz,-_Gear.y);}
     p=hub+q;local=q;
    }else p.y+=_Gear.w;
    o.p=TransformObjectToWorld(p);o.n=TransformObjectToWorldNormal(n);
    if(tag<10&&tag!=3){
     float3 ride=TransformObjectToWorldDir(float3(0,_Gear.w,0),false);
     o.p-=ride;R167Bend(o.p,o.n,(int)_Entry.z);o.p+=ride;
    }
    o.local=float4(local,tag);
    o.clip=TransformWorldToHClip(o.p);return o;
   }
   // Opaque door paint. A seven-stroke figure uses local body coordinates,
   // so the same livery survives LOD changes and both stereo projections.
   float digit(float2 q,int n,float aa){
    int bits=n==1?6:n==2?91:n==3?79:n==4?102:n==5?109:n==6?125:n==7?7:n==8?127:111;
    float2 t=abs(q);
    float h=max(t.x-.048,min(t.y,abs(t.y-.102))-.014);
    float v=max(abs(t.x-.054)-.014,abs(t.y-.051)-.044);
    int mid=t.y<.05?64:q.y>0?1:8;
    int side=q.x<0?(q.y>0?32:16):(q.y>0?2:4);
    float edge=min((bits&mid)!=0?h:.2,(bits&side)!=0?v:.2);
    return 1-smoothstep(-aa,aa,edge);
   }
   float4 _R178Key,_R144Source,_R144Sky,_R144Bounce;
   half4 frag(B i):SV_Target{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    float3 eye=GetCameraPositionWS()-i.p;float dist=max(.01,length(eye));
    float3 v=eye/dist,n=SafeNormalize(i.n);if(dot(n,v)<0)n=-n;
    float3 r=reflect(-v,n);float fres=1-saturate(dot(n,v));fres=fres*fres*fres;
    int k=(int)round(i.local.w);float3 p=i.local.xyz;
    // Key and ambient are filtered by route, once for both eyes.
    float3 lunar=lerp(normalize(float3(.54,.62,-.56)),_R178Key.xyz,_R178Key.w);
    float key=saturate(dot(n,lunar));float3 sky=R10Env(r,k==0?1.76:2.44);
    float3 base=k==0?_Pigment.rgb:k==2?float3(.036,.025,.019):float3(.014,.019,.027);
    float metal=.09;
    float3 glow=0;
    if(k==0){
     metal=.26;
     if(_Model==5){
      // Deep-blue lower rally livery, with an amber pinstripe wrapping the sill.
      float height=p.y-.046*p.z;
      float mask=smoothstep(.56,.84,abs(p.x))*(1-smoothstep(.34,.365,height));
      base=lerp(base,float3(.017,.093,.40),mask);
      base=lerp(base,float3(.96,.26,.016),mask*smoothstep(.28,.31,height));
     }
     float aa=clamp(.0012*dist,.002,.023);
     [branch] if(_Model==9){
      // 28: dark belt, red lower doors and twin vermilion bonnet threads.
      float height=p.y+.018*p.z;
      float sill=1-smoothstep(.423-aa,.423+aa,height);
      float belt=1-smoothstep(.019-aa,.019+aa,abs(height-.447));
      float nose=smoothstep(.78,.94,p.z)*smoothstep(.5,.64,p.y);
      float stripes=1-smoothstep(.021-aa,.021+aa,abs(abs(p.x+.237)-.046));
      float3 red=float3(.916,.048,.019);
      base=lerp(base,red,max(sill,nose*stripes));
      base=lerp(base,float3(.014,.019,.027),max(belt,1-smoothstep(.234,.255,p.y)));
     }else if(_Model==10){
      // 73: twin swept silver flanks, broad rear-quarter accent.
      float flank=smoothstep(.668,.779,abs(p.x));
      float shape=p.y+.197*p.z;
      float lower=1-smoothstep(.098-aa,.098+aa,abs(shape-.341));
      float blade=1-smoothstep(.018-aa,.018+aa,abs(shape-.493));
      float3 ice=float3(.645,.777,.887);
      base=lerp(base,ice,max(lower,blade)*flank*(1-smoothstep(.89,.975,p.y)));
      base=lerp(base,float3(.016,.018,.038),1-smoothstep(.197,.224,p.y));
      if(p.y>1.04&&p.z< -1.97)base=float3(.044,.023,.078);
     }
     if(_Entry.w>.5){
      float edge=abs(p.x+.30)-.123;
      float ribbon=1-smoothstep(-aa,aa,edge);
      float side=abs(p.x)>.68?1-smoothstep(-aa,aa,abs(p.y-.05*p.z-.36)-.066):0;
      base=lerp(base,float3(.014,.024,.043),max(ribbon,side));
      base=lerp(base,float3(.94,.88,.67),1-smoothstep(.004,.007+aa,abs(edge-.030)));
     }
     if(dist<53&&abs(p.x)>.66&&abs(p.z)<.68){
      float2 panel=float2(sign(p.x)*(p.z-.09),p.y-(_Model<.5?.57:_Model<3?.59:_Model==9?.593:.64));
      panel.x-=.087*panel.y;
      float edge=length(panel)-.225;
      float outer=1-smoothstep(-aa,aa,edge);
      float inner=1-smoothstep(-aa,aa,edge+.018);
      float ink=digit(panel+float2(.085,0),(int)_Entry.x,aa)+digit(panel-float2(.085,0),(int)_Entry.y,aa);
      float3 cream=float3(.93,.91,.82);
      float3 number=lerp(float3(.012,.018,.026),cream,inner*(1-saturate(ink)));
      base=lerp(base,number,outer*(1-smoothstep(34,53,dist)));
      metal=lerp(metal,.12,outer);
     }
     base*=.56+.48*saturate(n.y+.34);
    }
    if(k==3){base=float3(.010,.026,.041);metal=.27;}
    if(k==4||k==6||k==7){
     base=float3(.079,.003,.007);metal=.31;
     float3 glass=float3(1,.016,.008);
     float ring=k==6?1.15:k==7?.27:_Model>.5?.15:.02;
     glow=glass*ring*(.62+1.38*_Gear.z);
     glow+=float3(.084,.016,.008)*key;
    }
    if(k==5||k==8||k==9){
     metal=.4;
     float focus=pow(saturate(dot(n,v)),5);
     if(k==8)glow=(_Model==1?float3(1,.82,.53):float3(.68,.86,1))*(.84+.38*focus);
     if(k==9)glow=float3(.98,.31,.032);
    }
    if(k>=10&&k<18){
     float radius=length(p.yz);
     bool rim=(k&1)==0;
     base=rim?lerp(float3(.08,.102,.135),float3(.244,.277,.305),smoothstep(.045,.118,abs(p.x))):
              float3(.011,.013,.018);
     if(rim){
      float face=smoothstep(.072,.123,abs(p.x));
      base=lerp(float3(.031,.042,.060),float3(.146,.166,.188),face);
      float lip=1-smoothstep(.007,.014,abs(radius-(_Model<.5?.245:_Model<3?.246:.235)));
      base+=lip*face*.088;
     }
     if(rim&&_Model>4)base*=float3(1.51,1.39,1.25);
     if(!rim&&_Model>.5){
      float rad=(k<14?_FrontHub.z:_RearHub.z);
      float stripe=1-smoothstep(.002,.007+fwidth(radius),abs(radius-rad*.847));
      base+=stripe*.022;
     }
     // Close cars reuse the same environment sample as the body.
     // No hero-wheel texture fetches or extra per-opponent materials.
     float proximity=1-smoothstep(6,18,dist);
     if(rim){
      float brush=exp2(-27*abs(abs(r.y+.12*r.z)-.34));
      float side=smoothstep(.042,.11,abs(p.x));
      base+=proximity*side*(.046+.13*brush)*float3(.72,.82,.98);
      metal=.162+.069*proximity;
     }else{
      float wheelRadius=k<14?_FrontHub.z:_RearHub.z;
      float contact=1-smoothstep(.006,.061,p.y+wheelRadius);
      float bevel=1-smoothstep(.003,.008,abs(radius-wheelRadius*.896));
      base*=1-.36*contact;
      base+=proximity*bevel*.007;
      metal=.013;
     }
    }
    if(k>=18&&k<22){base=_Model<3?float3(.82,.046,.014):float3(.9,.27,.012);metal=.21;}
    if(k==22){base=_Entry.w>.5?float3(.017,.026,.044):float3(.80,.83,.85);metal=.23;}
    if(k==23){base=float3(.085,.12,.165);metal=.235;}
    if(k==24){base=float3(.018,.11,.49);metal=.25;}
    if(_Model==10&&k==6){
     // Preserve a dark centre in both pairs of factory tail rings.
     float2 centres=abs(abs(p.x)-float2(.677,.475));
     float2 r2=centres*centres+pow(abs(p.y-float2(.870,.84)),2);
     glow*=.46+.54*smoothstep(.0015,.005,min(r2.x,r2.y));
    }
    if(_Model==1&&(k==23||k==0||k==1)&&abs(p.z)<1.25){
     // A continuous anodized sill across the outer skirt and its returns.
     float sill=smoothstep(.65,.79,abs(p.x))*(1-smoothstep(.281,.303,p.y));
     base=lerp(base,float3(.026,.037,.052),sill);
     metal=lerp(metal,.123,sill);
    }
    float share=_R178Key.w*(1-_R171Night.x);
    float3 route178=_R144Sky.rgb*(.405+.21*saturate(n.y))+
        _R144Source.rgb*(key*.79)+_R144Bounce.rgb*.64;
    float3 lit=base*lerp(float3(.24,.30,.44)+key*float3(.61,.69,.81)+.19*max(0,n.y),route178,share);
    float3 rim178=lerp(float3(.45,.62,.84),.83*_R144Sky.rgb+.35*_R144Bounce.rgb,share);
    sky*=1-.61*share*_R144Sky.w;
    float ridge=r.y-.19;
    float streak=exp2(-ridge*ridge*32);
    float reflectivity=(k>=10&&k<22)?.21:k==3?.62:k==23?.60:1;
    lit+=reflectivity*(sky*(metal*.37+fres*.16)+rim178*metal*(streak*.29+.19*fres));
    lit+=reflectivity*metal*pow(saturate(dot(r,lunar)),40)*.23*lerp(1.0.xxx,_R144Source.rgb,share);
    [branch] if(_R171Night.x>0){
      float3 cool=lit*float3(.122,.178,.291);
      float roof=smoothstep(-.12,.72,n.y);
      float streakPhase=dot(i.p.xz,float2(.139,.084))+r.x*5+r.z*3;
      float3 ribbon=lerp(float3(.036,.63,.88),float3(1,.31,.074),smoothstep(-.13,.47,sin(streakPhase*.53)));
      float band=exp2(-26*abs(frac(streakPhase*.368)-.5));
      cool+=ribbon*(metal*.89+fres*.19)*band*(.25+.61*roof);
      lit=lerp(lit,cool+base*_R144Bounce.rgb*.56,_R171Night.x);
      glow*=1+_R171Night.x*.73;
    }
    lit=lerp(lit,R160Receiver(lit,i.p,n,base),k==0?.53:.32);
    lit=lit/(1+.38*lit)+glow;
    [branch] if(k==0){
     float3 ride=TransformObjectToWorldDir(float3(0,_Gear.w,0),false);
     lit=R166Scuff(lit,i.p-ride,i.n,_Entry.z);
    }
    [branch] if(k>=4&&k<=9){
     float3 ride=TransformObjectToWorldDir(float3(0,_Gear.w,0),false);
     lit=R167Cracked(lit,i.p-ride,(int)_Entry.z);
    }
    lit=lerp(lit,float3(.065,.106,.19),.32*smoothstep(55,225,dist));
    return half4(lit,1);
   }
   ENDHLSL
  }
  // R14.32. Only the wet-field command buffer asks for this pass.
  // The existing material, wheel channels, livery and suspension are shared.
  Pass{
   Name "R172Road"
   Tags{"LightMode"="R172Road"}
   Cull Off ZWrite On ZTest LEqual
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex roadVert
   #pragma fragment roadFrag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   CBUFFER_START(UnityPerMaterial)
    float4 _Pigment,_Gear,_FrontHub,_RearHub,_Entry;
    float _Model;
   CBUFFER_END
   float4x4 _R172RoadVP;
   float4 _R172RoadEye,_R172RoadAxis;
   struct InputR{float4 pos:POSITION;float3 normal:NORMAL;float2 uv:TEXCOORD0;};
   struct ImageR{float4 clip:SV_POSITION;half4 rgb:TEXCOORD0;float height:TEXCOORD1;};
   float2 spinR(float2 v,float phi){
    float s,c;sincos(phi,s,c);
    return float2(c*v.x-s*v.y,s*v.x+c*v.y);
   }
   ImageR roadVert(InputR i){
    ImageR o;
    float3 p=i.pos.xyz;
    int tag=(int)round(i.uv.x);
    bool wheel=tag>=10&&tag<22;
    p.y+=_FrontHub.w;
    if(wheel){
        bool fixedPart=tag>=18;
        int corner=fixedPart?(tag-18):((tag-10)>>1);
        bool front=corner<2;
        float4 a=front?_FrontHub:_RearHub;
        float3 hub=float3(((corner&1)==0?-1:1)*a.x,a.z,a.y);
        float3 q=p-hub;
        if(!fixedPart){
            bool tyre=(tag&1)==1;
            if(tyre&&_Model<.5){
                float radius=length(q.yz);
                q.yz*=lerp(1,a.z/max(.01,radius),smoothstep(.300,.344,radius));
            }
            q.yz=spinR(q.yz,_Gear.x*(.5*(_FrontHub.z+_RearHub.z)/a.z));
            if(tyre){
                float shoulder=smoothstep(.871,.985,-q.y/a.z);
                q.y=max(q.y,-a.z);
                q.x+=sign(q.x)*.0023*shoulder;
            }
        }
        if(front)q.xz=spinR(q.xz,-_Gear.y);
        p=hub+q;
    }else p.y+=_Gear.w;
    float3 shade=tag==0?_Pigment.rgb:tag==3?float3(.092,.156,.225):float3(.019,.024,.038);
    if(tag==0){
        if(_Model==5&&p.y<.59)shade=float3(.024,.094,.40);
        if(_Model==9&&p.y<.45)shade=float3(.916,.048,.019);
        if(_Model==10&&abs(p.y+.197*p.z-.34)<.085)shade=float3(.645,.777,.887);
        if(_Entry.w>.5&&abs(p.x+.30)<.12)shade=float3(.014,.024,.043);
    }
    if(wheel&&(tag&1)==0)shade=float3(.15,.18,.22);
    float3 n=TransformObjectToWorldNormal(i.normal);
    float3 world=TransformObjectToWorld(p);
    float3 dir=SafeNormalize(_R172RoadEye.xyz-world);
    float rim=1-saturate(abs(dot(n,dir)));
    shade=shade*(.54+.45*saturate(n.y))+.095*rim*rim;
    shade*=lerp(float3(.84,.89,.99),float3(.30,.38,.56),_R172RoadEye.w);
    if(tag==4||tag==6||tag==7)shade=float3(1,.021,.013)*(.52+.48*_Gear.z);
    if(tag==5||tag==8||tag==9)shade=tag==9?float3(.94,.42,.078):float3(.69,.84,.97);
    // Local y=0 is the tyre plane of each racing model, including bank and grade.
    o.height=p.y;
    p.y=-p.y;
    o.clip=mul(_R172RoadVP,float4(TransformObjectToWorld(p),1));
    // R14.33. Fade before leaving the car selection volume, at mesh level.
    float3 delta=TransformObjectToWorld(float3(0,0,0))-_R172RoadEye.xyz;
    float limit=_R172RoadAxis.w;
    float fade=1-smoothstep(limit*.76,limit,length(delta));
    fade*=smoothstep(-2,1.4,dot(delta,_R172RoadAxis.xyz));
    o.rgb=half4(shade,1)*fade;
    return o;
   }
   half4 roadFrag(ImageR i):SV_Target{
    clip(i.height+.008);
    return i.rgb;
   }
   ENDHLSL
  }
 }
}
