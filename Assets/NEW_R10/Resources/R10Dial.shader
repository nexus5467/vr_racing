Shader "VRRacing/NewR10/Cluster"{
 Properties{_Data("Speed / rev fraction",Vector)=(0,0,0,0)
 _Shift("Wheel strip",Vector)=(0,0,0,0)}
 SubShader{
  Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Geometry+40"}
  Pass{
   Cull Off ZWrite On
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex R10Vert
   #pragma fragment frag
   #include "../Shaders/Light.hlsl"
   CBUFFER_START(UnityPerMaterial)
    float4 _Data,_Shift;
   CBUFFER_END
   float lineSeg(float2 p,float2 a,float2 b){
    float2 d=b-a;
    return length(p-a-saturate(dot(p-a,d)/dot(d,d))*d);
   }
   float digit(float2 p,int val){
    int mask=val==0?63:val==1?6:val==2?91:val==3?79:val==4?102:val==5?109:val==6?125:val==7?7:val==8?127:111;
    float d=1;
    if(mask&1)d=min(d,lineSeg(p,float2(.21,.92),float2(.79,.92)));
    if(mask&2)d=min(d,lineSeg(p,float2(.84,.55),float2(.84,.86)));
    if(mask&4)d=min(d,lineSeg(p,float2(.84,.14),float2(.84,.44)));
    if(mask&8)d=min(d,lineSeg(p,float2(.21,.08),float2(.79,.08)));
    if(mask&16)d=min(d,lineSeg(p,float2(.16,.14),float2(.16,.44)));
    if(mask&32)d=min(d,lineSeg(p,float2(.16,.55),float2(.16,.86)));
    if(mask&64)d=min(d,lineSeg(p,float2(.21,.50),float2(.79,.50)));
    return 1-smoothstep(.043,.098,d);
   }
   half4 frag(R10Data i):SV_Target{
    if(_Shift.x>.5){
     float x=saturate((i.local.x-_Shift.y)*_Shift.z);
     float f=saturate((_Data.y-.26)/.69);
     float3 on=x>.75?float3(.22,.78,1):float3(.99,.09,.008);
     return half4(x+.008<f?on:float3(.015,.019,.026),1);
    }
    float2 uv=i.uv;
    if(uv.x<1.1){
     float2 p=(uv-.5)*2;
     float t=3.93-_Data.y*4.76;
     float2 a=float2(cos(t),sin(t));
     float d=lineSeg(p,-.17*a,.856*a);
     clip(max(.034-d,.09-length(p)));
     return half4(1,.155,.026,1);
    }
    uv.x-=2;
    float2 p=float2((uv.x-.064)*3.44,(uv.y-.115)*1.31);
    int k=(int)floor(p.x);
    int value=(int)round(_Data.x);
    int n=k==0?(value/100)%10:k==1?(value/10)%10:value%10;
    float d=k>=0&&k<3?digit(float2(frac(p.x),p.y),n):0;
    if((k==0&&value<100)||(k==1&&value<10))d=0;
    return half4(lerp(float3(.006,.01,.014),float3(.65,.86,.96),d),1);
   }
   ENDHLSL
  }
 }
}
