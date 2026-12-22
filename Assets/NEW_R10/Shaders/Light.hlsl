#ifndef VRR_R10_LIGHT
#define VRR_R10_LIGHT
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
TEXTURE2D_ARRAY(_R10Panorama);
SAMPLER(sampler_R10Panorama);
float4 _R10Capture; // first and second slice offset, blend, mip offset
float4 _R09Environment;
float3 R10Env(float3 d, float mip){
    float3 a=abs(d);
    float face;
    float2 c;
    if(a.x>=max(a.y,a.z)){
       face=d.x>0?0:1;
       c=float2(d.x>0?-d.z:d.z,d.y)/max(.0001,a.x);
    }else if(a.y>a.z){
       face=d.y>0?2:3;
       c=float2(d.x,d.y>0?-d.z:d.z)/max(.0001,a.y);
    }else{
       face=d.z>0?4:5;
       c=float2(d.z>0?d.x:-d.x,d.y)/max(.0001,a.z);
    }
    float2 uv=c*.466258+.5;
    float level=mip+_R10Capture.w;
    half3 x=SAMPLE_TEXTURE2D_ARRAY_LOD(_R10Panorama,sampler_R10Panorama,uv,face+_R10Capture.x,level).rgb;
    half3 y=SAMPLE_TEXTURE2D_ARRAY_LOD(_R10Panorama,sampler_R10Panorama,uv,face+_R10Capture.y,level).rgb;
    return lerp(x,y,_R10Capture.z);
}
float3 R10Night(){
    return lerp(lerp(lerp(float3(1,1,1),float3(.63,.52,.70),_R09Environment.z),
       float3(.13,.31,.44),_R09Environment.x),float3(.31,.43,.63),_R09Environment.y);
}
struct R10Vertex{
 float4 p:POSITION;float3 normal:NORMAL;float2 uv:TEXCOORD0;
 UNITY_VERTEX_INPUT_INSTANCE_ID
};
struct R10Data{
 float4 clip:SV_POSITION;float3 ws:TEXCOORD0;float3 n:TEXCOORD1;
 float3 local:TEXCOORD2;float2 uv:TEXCOORD3;
 UNITY_VERTEX_OUTPUT_STEREO
};
R10Data R10Vert(R10Vertex i){
 R10Data o; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
 o.ws=TransformObjectToWorld(i.p.xyz);o.clip=TransformWorldToHClip(o.ws);
 o.n=TransformObjectToWorldNormal(i.normal);o.local=i.p.xyz;o.uv=i.uv;
 return o;
}
#endif
