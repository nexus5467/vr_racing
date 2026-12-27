#ifndef VR_R176_ROOM_INCLUDED
#define VR_R176_ROOM_INCLUDED
TEXTURE2D_ARRAY(_R176Atlas); SAMPLER(sampler_R176Atlas);
float4 _R176Anchor;
float R176Weight(float2 bay){
    return _R176Anchor.w*(1-smoothstep(.08,.35,length(_R176Anchor.xz-bay)));
}
// Intersect the reflected ray with the room rather than centring a dome
// on the observer. All six faces include a guard band for roughness mips.
float3 R176Room(float3 p,float3 ray,float blur){
    float3 den=max(abs(ray),.0001);
    float3 bounds=lerp(float3(-10.17,.02,-8.8),float3(10.17,6.6,36.6),step(0,ray));
    float3 lengths=abs(bounds-p)/den;
    float travel=min(min(lengths.x,lengths.y),lengths.z);
    float3 q=p-_R176Anchor.xyz+ray*travel;
    float3 a=abs(q);
    float face;float2 uv;
    if(a.x>a.y && a.x>a.z){face=q.x<0?1:0;uv=q.zy/max(.001,a.x);}
    else if(a.y>a.z){face=q.y<0?3:2;uv=q.xz/max(.001,a.y);}
    else{face=q.z<0?5:4;uv=q.xy/max(.001,a.z);}
    return SAMPLE_TEXTURE2D_ARRAY_LOD(_R176Atlas,sampler_R176Atlas,.5+.436*uv,face,clamp(blur,0.42,3.75)).rgb;
}
#endif
