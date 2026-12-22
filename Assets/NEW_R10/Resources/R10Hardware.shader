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
    if(id==8){
       float f0=.05+.89*pow(1-nv,5);
       float3 lensEnv=R10Env(ray,.68);
       float pupil=smoothstep(.48,.99,nv);
       float3 base=float3(.009,.026,.046)+.23*lensEnv*float3(.59,.83,1);
       float deep=max(_R09Environment.x,_R09Environment.y);
       base+=float3(.2,.58,1)*pow(pupil,4)*(.066+deep*.66);
       return half4(base+f0*lensEnv+pow(saturate(dot(sun.direction,ray)),144)*.75,1);
    }
    if(id==9){
       float a=.63+.18*max(_R09Environment.x,_R09Environment.y);
       return half4(float3(.73,.886,1)*a+sky*.075,1);
    }
    if(id==10){paint=float3(.003,.014,.022);metal=.28;}
    if(id==11){paint=float3(.73,.72,.66);metal=.07;}
    if(id==12){paint=float3(.33,.222,.08);metal=.51;}
    if(id==13){paint=float3(.022,.026,.035);metal=.23;}
    return half4(paint*(.43+.25*n.y+.55*nl)*f+(metal+.29*pow(1-nv,5))*sky,1);
   }
   ENDHLSL
  }
 }
}
