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
    float4 texel=SAMPLE_TEXTURE2D_ARRAY_LOD(_R176Atlas,sampler_R176Atlas,.5+.436*uv,face,clamp(blur,.42,3.75));
    // Architecture writes unit alpha. The low-detail car meshes encode
    // their distance in alpha. Only nearby reflections require a second tap.
    [branch] if(texel.a<.93 && blur<2.74){
        float3 delta=p-_R176Anchor.xyz;
        float distanceToCar=max(3.,texel.a*42);
        float along=dot(delta,ray);
        float t=max(1.,sqrt(max(1.,distanceToCar*distanceToCar-dot(delta,delta)+along*along))-along);
        float3 d=delta+t*ray;
        float3 w=abs(d);
        float f;float2 st;
        if(w.x>w.y&&w.x>w.z){f=d.x<0?1:0;st=d.zy/max(.001,w.x);}
        else if(w.y>w.z){f=d.y<0?3:2;st=d.xz/max(.001,w.y);}
        else{f=d.z<0?5:4;st=d.xy/max(.001,w.z);}
        float4 tap=SAMPLE_TEXTURE2D_ARRAY_LOD(_R176Atlas,sampler_R176Atlas,.5+.436*st,f,clamp(blur,.42,3.75));
        float confidence=(1-smoothstep(.05,.23,abs(tap.a-texel.a)))*(1-smoothstep(.74,.93,texel.a));
        float blurFade=1-smoothstep(2.22,2.74,blur);
        texel.rgb=lerp(texel.rgb,tap.rgb,confidence*.86*blurFade);
    }
    return texel.rgb;
}
#endif
