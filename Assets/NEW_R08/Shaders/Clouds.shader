Shader "VRRacing/NewR08/Clouds" {
 Properties{_Vapour("Cloud density",3D)="white"{} _Layer("Layer height",Float)=0}
 SubShader{
 Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Transparent-410" "RenderType"="Transparent"}
 Pass{
 Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Off
 HLSLPROGRAM
 #pragma target 3.5
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_instancing
 #include "Nocturne.hlsl"
 TEXTURE3D(_Vapour);SAMPLER(sampler_Vapour);
 CBUFFER_START(UnityPerMaterial)
 float _Layer;
 CBUFFER_END
 struct App {float4 v:POSITION;float3 normal:NORMAL;UNITY_VERTEX_INPUT_INSTANCE_ID};
 struct Vis {float4 p:SV_POSITION;float3 world:TEXCOORD0;float3 n:TEXCOORD1;UNITY_VERTEX_OUTPUT_STEREO};
 Vis vert(App i){
  Vis o;UNITY_SETUP_INSTANCE_ID(i);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
  float3 v=i.v.xyz;v.y+=_Layer;
  o.world=TransformObjectToWorld(v);o.n=i.normal;
  o.p=TransformWorldToHClip(o.world);
  return o;
 }
 half4 frag(Vis i):SV_Target{
  UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
  float3 p=route(i.world);float3 d=route(GetCameraPositionWS())-p;float dist=length(d);d/=max(.1,dist);
  if(_Layer>1){
   // A bounded, 9-sample column of cloud density, drawn over the deep cloud sheet.
   float3 walk=p;
   float2 drift=float2(.00083,-.00025)*_R08Clock;
   float trans=1.0;float3 sum=0;
   float3 advance=d*6.65;
   float3 axis=float3(.0031,.0064,.0031);
   float3 offset=float3(drift.x,.00044*_R08Clock,drift.y);
   float3 probe=walk+advance*7;
   [unroll(9)] for(int step=0;step<9;step++){
    float3 uvw=probe*axis+offset;
    float4 field=SAMPLE_TEXTURE3D_LOD(_Vapour,sampler_Vapour,uvw,0);
    field.rgb=sqrt(saturate(field.rgb));float density=field.a*1.43-.764+(68-probe.y)*.0051;
    float w=saturate(density*1.37);
    float silver=saturate(field.g*.92+.45*field.r+.28*field.b-.253);
    float3 scatter=lerp(float3(.042,.084,.187),float3(.40,.544,.71),silver*silver);
    scatter+=float3(.056,.025,.038)*smoothstep(3140,3850,probe.z);
    sum+=scatter*trans*w;trans*=1-w;probe-=advance;
   }
   float atten=saturate(1-abs(p.x-490)/1900)*smoothstep(2250,2580,p.z)*saturate((6040-p.z)/510);
   return display8(sum/max(1-trans,.01),atten*(1-trans)*.72);
  }
  float2 at=p.xz*float2(.00168,.00231)+float2(.00083,-.00025)*_R08Clock;
  float4 a=WEATHER(at);float4 b=WEATHER(at*2.7+.075*(a.rg-.5));
  float4 g=WEATHER(at*8.1+.09*b.rg);
  float dens=.57*a.a+.31*b.a+.12*g.a;
  float hard=saturate(dens*3.6-.985);
  float3 grad=normalize(float3(.95-a.r-b.r*.85,.69,1.02-a.g-b.g*.97)+float3(.05,0,.05));
  float back=saturate(dot(-d,SkyDisc));float3 n=normalize((i.n.y<0?-i.n:i.n)*.64+grad*.9);
  float lam=saturate(dot(n,MoonDir)*.72+.36);
  float ch=WEATHER(at+float2(-.062,.084)).a;
  float soft=saturate((dens-ch)*3.26+.55);
  float3 base=lerp(float3(.007,.018,.068),float3(.145,.212,.386),saturate(.21+hard*.31+lam*.52+soft*.22-.2));
  base+=float3(.142,.176,.208)*saturate(soft*lam)*(.3+pow(back,6)+.36*hard);
  base+=float3(.097,.041,.04)*smoothstep(3060,3940,p.z)*soft*hard;
  float alpha=_Layer<1?1:smoothstep(.495,.713,dens+g.g*.071)*.83;
  alpha*=smoothstep(2300,2480,p.z)*saturate((6200-p.z)/630)*saturate((1830-abs(p.x-500))/570);
  return display8(lerp(base,horizon8(-d),smoothstep(340,2210,dist)*.82),alpha);
 }
 ENDHLSL
 }
 }
}
