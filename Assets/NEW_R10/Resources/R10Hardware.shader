Shader "VRRacing/NewR10/Fittings" {
 Properties{_Brake("Brake",Float)=0}
 SubShader{
  Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
  Pass{
   Cull Off ZWrite On
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex R10Vert
   #pragma fragment frag
   #pragma multi_compile_instancing
   #include "../Shaders/Light.hlsl"
   CBUFFER_START(UnityPerMaterial)
   float _Brake;
   CBUFFER_END
   half4 frag(R10Data i):SV_Target{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    int id=(int)round(i.uv.x);
    float3 n=normalize(i.n),view=normalize(GetCameraPositionWS()-i.ws);
    float nv=abs(dot(n,view));
    Light sun=GetMainLight();
    float3 ray=reflect(-view,n);
    float nl=saturate(dot(sun.direction,n));
    float3 sky=R10Env(ray,(id==1||id==2)?1.7:2.44);
    float3 f=R10Night();
    float3 paint=float3(.008,.011,.017);
    float metal=.065;
    if(id==1){paint=float3(.125,.142,.17);metal=.42;}
    if(id==2){paint=float3(.205,.225,.234);metal=.55;}
    if(id==3){
        float r=length(i.local.yz);
        float rings=sin(r*1960)*saturate(1-fwidth(r)*362);
        paint=float3(.078,.085,.095)*(1+.21*rings);metal=.22;
    }
    if(id==4){paint=float3(.96,.41,.014);metal=.14;}
    if(id==5){paint=float3(.59,.006,.003);metal=.08;}
    if(id==6){paint=float3(.158,.001,.003);metal=.09;}
    if(id==7)return half4(float3(.68,.008,.003)*(1+_Brake*1.75)+float3(.22,.04,.01)*_Brake+sky*.06,1);
    if(id==8)return half4(.185+sky.r*.38,.265+sky.g*.37,.33+sky.b*.44,1);
    if(id==9)return half4(.53,.69,.78,1);
    if(id==10){paint=float3(.003,.014,.022);metal=.28;}
    if(id==11){paint=float3(.73,.72,.66);metal=.07;}
    if(id==12){paint=float3(.33,.222,.08);metal=.51;}
    if(id==13){paint=float3(.035,.041,.053);metal=.37;}
    return half4(paint*(.43+.25*n.y+.55*nl)*f+(metal+.29*pow(1-nv,5))*sky,1);
   }
   ENDHLSL
  }
 }
}
