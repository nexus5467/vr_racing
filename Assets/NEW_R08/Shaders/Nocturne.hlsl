#ifndef R08_NOCTURNE
#define R08_NOCTURNE
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
// Local spatial frame in metres, Y up and Z positive along the final straight.
float4x4 _R08WorldToRoute;
float _R08Clock;
float _R08Lean;
TEXTURE2D(_R08Weather); SAMPLER(sampler_R08Weather);
#define WEATHER(p) SAMPLE_TEXTURE2D(_R08Weather,sampler_R08Weather,p)
static const float3 MoonDir=float3(-.46146398,.53680503,.70632241);
static const float3 SkyDisc=normalize(float3(-.578,.456,.789));
float3 route(float3 p){return _R08WorldToRoute[3][3]>.5?mul(_R08WorldToRoute,float4(p,1)).xyz:p;}
float3 dir8(float3 n){return _R08WorldToRoute[3][3]>.5?mul((float3x3)_R08WorldToRoute,n):n;}
float hash2(float2 p){float3 q=frac(p.xyx*float3(.1031,.1030,.0973));q+=dot(q,q.yzx+33.33);return frac((q.x+q.y)*q.z);}
float3 horizon8(float3 d){
 float m=saturate(dot(d,SkyDisc));
 float east=saturate(dot(d,normalize(float3(.32,.02,1))));
 return lerp(float3(.054,.124,.231),float3(.233,.148,.258),east*east*east)+float3(.096,.19,.23)*m*m*m;
}
float3 air8(float3 c,float3 p,float3 d,float dist){
 float city=smoothstep(2840,3770,p.z);
 float h=saturate((176-p.y)/191);
 float mist=lerp(.000215,.00038,city)*lerp(.59,1.05,h)+.00072*h*h;
 float e=saturate(1-exp2(-dist*mist));
 float3 a=horizon8(-d)*lerp(.43,.98,h);
 return lerp(c,a,e);
}
half4 display8(float3 c,float a){
 #ifdef UNITY_COLORSPACE_GAMMA
 c=LinearToSRGB(max(0,c));
 #endif
 return half4(max(c,0.0),a);
}
#endif
