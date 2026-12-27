#ifndef VRR_R10_LIGHT
#define VRR_R10_LIGHT
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
TEXTURE2D_ARRAY(_R10Panorama);
SAMPLER(sampler_R10Panorama);
float4 _R10Capture; // first and second slice offset, blend, mip offset
float4 _R09Environment;
float4 _R146Journey;
#ifndef R171_STATE
#define R171_STATE
float4 _R171Night;
#endif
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
    // R14.28. All fragments in this draw share the pair of route probes.
    // At a station or with only one contributing probe, skip the other fetch.
    half3 result=x;
    [branch] if(_R10Capture.z>0 && _R10Capture.x!=_R10Capture.y){
        half3 y=SAMPLE_TEXTURE2D_ARRAY_LOD(_R10Panorama,sampler_R10Panorama,uv,face+_R10Capture.y,level).rgb;
        result=lerp(x,y,_R10Capture.z);
    }
    return result*lerp(1,float3(.083,.129,.213),_R171Night.x);
}
float3 R10Night(){
    float3 c=lerp(float3(1.012,1,.974),float3(.598,.535,.688),_R146Journey.x);
    c=lerp(c,float3(.13,.31,.44),_R146Journey.y);
    c=lerp(c,float3(.31,.43,.63),_R146Journey.z);
    return lerp(c,float3(.436,.448,.522),_R146Journey.w);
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
