Shader "VRRacing/R162/Rival" {
 Properties{
  _Pigment("Original livery",Color)=(.3,.34,.4,1)
  _FrontHub("Front half-track, axle Z, radius, lift",Vector)=(.83,1.358,.36,.036)
  _RearHub("Rear half-track, axle Z, radius, lift",Vector)=(.85,-1.353,.36,.036)
  _Model("Vehicle slot",Float)=0
  _Gear("Spin, steer, brake, suspension",Vector)=(0,0,0,0)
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
   #include "../Shaders/Light.hlsl"
   #include "../Shaders/R160Light.hlsl"
   CBUFFER_START(UnityPerMaterial)
    float4 _Pigment,_Gear,_FrontHub,_RearHub;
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
     }
     if(front){q.xz=turn(q.xz,-_Gear.y);n.xz=turn(n.xz,-_Gear.y);}
     p=hub+q;local=q;
    }else p.y+=_Gear.w;
    o.p=TransformObjectToWorld(p);o.n=TransformObjectToWorldNormal(n);
    o.local=float4(local,tag);
    o.clip=TransformWorldToHClip(o.p);return o;
   }
   half4 frag(B i):SV_Target{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    float3 eye=GetCameraPositionWS()-i.p;float dist=max(.01,length(eye));
    float3 v=eye/dist,n=SafeNormalize(i.n);if(dot(n,v)<0)n=-n;
    float3 r=reflect(-v,n);float fres=1-saturate(dot(n,v));fres=fres*fres*fres;
    int k=(int)round(i.local.w);float3 p=i.local.xyz;
    float3 lunar=normalize(float3(.54,.62,-.56));
    float key=saturate(dot(n,lunar));float3 sky=R10Env(r,k==0?1.76:2.44);
    float3 base=k==0?_Pigment.rgb:k==2?float3(.036,.025,.019):float3(.014,.019,.027);
    float metal=.09;
    float3 glow=0;
    if(k==0){
     metal=.26;
     if(_Model>4){
      // Deep-blue lower rally livery, with an amber pinstripe wrapping the sill.
      float height=p.y-.046*p.z;
      float mask=smoothstep(.56,.84,abs(p.x))*(1-smoothstep(.34,.365,height));
      base=lerp(base,float3(.017,.093,.40),mask);
      base=lerp(base,float3(.96,.26,.016),mask*smoothstep(.28,.31,height));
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
     metal=rim?.158:.013;
    }
    if(k>=18&&k<22){base=_Model<3?float3(.82,.046,.014):float3(.9,.27,.012);metal=.21;}
    if(k==22){base=float3(.80,.83,.85);metal=.23;}
    if(k==23){base=float3(.085,.12,.165);metal=.235;}
    if(k==24){base=float3(.018,.11,.49);metal=.25;}
    if(_Model==1&&(k==23||k==0||k==1)&&abs(p.z)<1.25){
     // A continuous anodized sill across the outer skirt and its returns.
     float sill=smoothstep(.65,.79,abs(p.x))*(1-smoothstep(.281,.303,p.y));
     base=lerp(base,float3(.026,.037,.052),sill);
     metal=lerp(metal,.123,sill);
    }
    float3 lit=base*(float3(.24,.30,.44)+key*float3(.61,.69,.81)+.19*max(0,n.y));
    float ridge=r.y-.19;
    float streak=exp2(-ridge*ridge*32);
    float reflectivity=(k>=10&&k<22)?.21:k==3?.62:k==23?.60:1;
    lit+=reflectivity*(sky*(metal*.37+fres*.16)+float3(.45,.62,.84)*metal*(streak*.29+.19*fres));
    lit+=reflectivity*metal*pow(saturate(dot(r,lunar)),40)*.23;
    lit=lerp(lit,R160Receiver(lit,i.p,n,base),k==0?.53:.32);
    lit=lit/(1+.38*lit)+glow;
    lit=lerp(lit,float3(.065,.106,.19),.32*smoothstep(55,225,dist));
    return half4(lit,1);
   }
   ENDHLSL
  }
 }
}
