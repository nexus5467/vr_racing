Shader "VRRacing/R162/Rival" {
 Properties{
  _Pigment("Original livery",Color)=(.3,.34,.4,1)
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
    float4 _Pigment,_Gear;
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
    if(tag>=10){
     int corner=(tag-10)>>1;
     bool front=corner<2;
     float3 hub=float3(((corner&1)==0?-1:1)*(front?.83:.85),.324,front?1.358:-1.353);
     float3 q=p-hub;
     q.yz=turn(q.yz,_Gear.x);
     n.yz=turn(n.yz,_Gear.x);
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
    float key=saturate(dot(n,lunar));float3 sky=R10Env(r,k==0?.78:1.76);
    float3 base=k==0?_Pigment.rgb:k==2?float3(.036,.025,.019):float3(.014,.019,.027);
    float metal=.09;
    float3 glow=0;
    if(k==0){
     metal=.31;
     base*=.56+.48*saturate(n.y+.34);
    }
    if(k==3){base=float3(.012,.034,.045);metal=.46;}
    if(k==4||k==6||k==7){
     base=float3(.079,.003,.007);metal=.31;
     float3 glass=float3(1,.016,.008);
     float ring=k==6?1.15:k==7?.27:.02;
     glow=glass*ring*(.78+1.68*_Gear.z);
     glow+=float3(.084,.016,.008)*key;
    }
    if(k==5||k==8||k==9){
     metal=.4;
     float focus=pow(saturate(dot(n,v)),5);
     if(k==8)glow=float3(.68,.86,1)*(.84+.38*focus);
     if(k==9)glow=float3(.98,.31,.032);
    }
    if(k>=10){
     float radius=length(p.yz);
     bool rim=(k&1)==0;
     base=rim?lerp(float3(.08,.102,.135),float3(.244,.277,.305),smoothstep(.045,.118,abs(p.x))):
              float3(.011,.013,.018);
     if(rim&&radius>.25)base+=.195;
     metal=rim?.31:.025;
    }
    float3 lit=base*(float3(.24,.30,.44)+key*float3(.61,.69,.81)+.19*max(0,n.y));
    float streak=pow(saturate(1-abs(r.y-.19)),28);
    lit+=sky*(metal*.53+fres*.39)+float3(.45,.62,.84)*metal*(streak*.93+.37*fres);
    lit+=metal*pow(saturate(dot(r,lunar)),68)*.9;
    lit=lerp(lit,R160Receiver(lit,i.p,n,base),k==0?.53:.32);
    lit=lit/(1+.38*lit)+glow;
    lit=lerp(lit,float3(.065,.106,.19),.32*smoothstep(55,225,dist));
    return half4(lit,1);
   }
   ENDHLSL
  }
 }
}
