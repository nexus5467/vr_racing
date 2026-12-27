#ifndef VR_R176_HIDE_INCLUDED
#define VR_R176_HIDE_INCLUDED
TEXTURE2D(_R176Hide);SAMPLER(sampler_R176Hide);
float _R176HideReady;
// Shared orientation in object metres. The same pore pattern stays fixed
// relative to a turned steering wheel and a moving door, in both eyes.
float4 R176Emboss(float3 p,float2 du,float2 dv,float amount){
    float footprint=max(dot(du,du),dot(dv,dv));
    float w=amount*_R176HideReady*(1-smoothstep(.000001,.000016,footprint));
    float4 emboss=0;
    [branch] if(w>.002){
        float2 uv=p.xy+float2(.66,-.71)*p.z;
        float4 v=SAMPLE_TEXTURE2D_GRAD(_R176Hide,sampler_R176Hide,uv*6.493506,du*6.493506,dv*6.493506);
        emboss=(v-float4(.5,.5,.5,.54))*w;
    }
    return emboss;
}
float3 R176PoreNormal(float3 n,float2 gradient){
    float3 t=TransformObjectToWorldDir(float3(gradient,.66*gradient.x-.71*gradient.y),false);
    float3 a=t*min(1000.,length(gradient)/max(.000001,length(t)));
    return SafeNormalize(n+.145*(a-n*dot(n,a)));
}
#endif
