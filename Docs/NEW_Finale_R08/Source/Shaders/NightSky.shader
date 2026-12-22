Shader "VRRacing/NewR08/NightSky"
{
 Properties{_Galactic("Star catalogue",2D)="black"{} _Lunar("Lunar albedo",2D)="white"{}}
 SubShader{
 Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Transparent-480" "RenderType"="Transparent" "DisableBatching"="True"}
 Pass{
  ZWrite Off ZTest LEqual Cull Off
  HLSLPROGRAM
  #pragma target 3.5
  #pragma vertex vert
  #pragma fragment frag
  #pragma multi_compile_instancing
  #include "Nocturne.hlsl"
  TEXTURE2D(_Galactic);SAMPLER(sampler_Galactic);
  TEXTURE2D(_Lunar);SAMPLER(sampler_Lunar);
  struct IN {float4 v:POSITION;UNITY_VERTEX_INPUT_INSTANCE_ID};
  struct V {float4 clip:SV_POSITION;float3 dir:TEXCOORD0;UNITY_VERTEX_OUTPUT_STEREO};
  V vert(IN i){
   V o;UNITY_SETUP_INSTANCE_ID(i);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
   float3 worldShape=mul((float3x3)unity_ObjectToWorld,i.v.xyz);
   o.clip=mul(UNITY_MATRIX_P,float4(mul((float3x3)UNITY_MATRIX_V,worldShape),1));
   #if UNITY_REVERSED_Z
    o.clip.z=0.000001;
   #else
    o.clip.z=o.clip.w*.999999;
   #endif
   o.dir=i.v.xyz;return o;
  }
  half4 frag(V i):SV_Target{
   UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
   float3 v=normalize(i.dir);
   float3 cam=route(GetCameraPositionWS());
   clip(min(min(cam.z+110,cam.y+200),min(4700-cam.z,1800-abs(cam.x))));
   float h=max(0,v.y);
   float3 deep=float3(.0017,.0045,.025);
   float3 c=lerp(horizon8(v),float3(.013,.042,.117),smoothstep(0,.235,h));
   c=lerp(c,deep,smoothstep(.12,.67,h));
   float3 axis=normalize(float3(-.35,.875,-.35));
   float3 gx=normalize(cross(axis,float3(0,0,1)));
   float3 gz=cross(gx,axis);
   float2 uv=float2(atan2(dot(v,gx),dot(v,gz))*.159155+.527,asin(clamp(dot(v,axis),-.9999,.9999))*.31831+.5);
   float4 st=SAMPLE_TEXTURE2D_LOD(_Galactic,sampler_Galactic,uv,.45);
   float3 milky=st.rgb*st.rgb;
   c+=milky*float3(.33,.43,.78)*smoothstep(.022,.35,h);
   float3 sunx=normalize(cross(float3(0,1,0),SkyDisc));float3 suny=cross(SkyDisc,sunx);
   float r=distance(v,SkyDisc);
   c+=float3(.172,.293,.415)*exp(-r*7.8)+float3(.19,.34,.47)*exp(-r*20);
   float2 q=float2(dot(v,sunx),dot(v,suny))/.056;
   float z=sqrt(saturate(1-dot(q,q)));
   float2 lo=float2(atan2(q.x,z+1e-5)*.159155+.50,asin(clamp(q.y,-1,1))*.31831+.5);
   float tex=SAMPLE_TEXTURE2D_LOD(_Lunar,sampler_Lunar,lo,1).r;
   float light=dot(float3(q,z),normalize(float3(-.86,.47,-.32)));
   float mask=1-smoothstep(.0551,.0568,r);
   c=lerp(c,float3(.08,.145,.247)*(.44+tex)+float3(1.42,1.58,1.64)*max(.05,1.7*tex-.22)*smoothstep(-.085,.075,light)*(.54+.61*saturate(light)),mask);
   // Thin, distant torn cirrus with an optically thicker horizon.
   float2 uvC=v.xz/(h+.062)*float2(.058,.145)+float2(.357,.178)+_R08Clock*float2(.00014,.00007);
   float4 wh=WEATHER(uvC);
   float cirrus=smoothstep(.569,.797,wh.a+.071*wh.b)*saturate(1.12-h*2.28);
   c=lerp(c,c*.76+float3(.089,.113,.155)*(.18+wh.g),cirrus*.72);
   float belt=smoothstep(.29,.68,wh.a)*(1-smoothstep(.005,.071,h));
   c+=belt*float3(.032,.036,.048);
   if(v.y<.001){
    float2 center=v.xz/(max(-v.y,.011)+.011)*.093+cam.xz/1452;
    float4 co=WEATHER(center);
    float ripple=WEATHER(center*4.26).a;
    c=lerp(c,float3(.114,.187,.318)*(.45+co.a*.97+ripple*.45)+float3(.062,.037,.054)*co.r,smoothstep(0,.098,-v.y));
   }
   return display8(c,1);
  }
  ENDHLSL
 }
 }
}
