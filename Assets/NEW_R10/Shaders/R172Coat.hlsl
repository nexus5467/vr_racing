#ifndef VRR_R172_COAT
#define VRR_R172_COAT
// The R171 scene buffers contain a ranked prefix of 10 static lights,
// followed by seven opponents. Exclude all six emitters on our own body.
float4 _R171P[30],_R171C[30];
float4 _R172Optical; // local valid, fixed lights, traffic emitters, Ultra
float3 _R172Right,_R172Up,_R172Axis,_R172Origin;
TEXTURE2D(_R172LocalMap);
SAMPLER(sampler_R172LocalMap);

// Project a finite point along the reflected ray. Retaining the survey
// basis for the life of the image keeps the street anchored between updates.
float3 R172Local(float3 previous,float3 p,float3 ray,float mip,float lip){
    [branch] if(_R172Optical.x>.5){
        float3 delta=p-_R172Origin;
        float3 d=ray*17+delta;
        float z=dot(d,_R172Axis);
        float2 uv=.5+float2(dot(d,_R172Right),dot(d,_R172Up))/max(.2,z);
        float2 band=abs(uv-.5);
        float weight=(1-smoothstep(.34,.49,max(band.x,band.y)))*smoothstep(1,5,z);
        weight*=1-smoothstep(20,106,dot(delta,delta));
        [branch] if(weight>.001){
            float3 scene=SAMPLE_TEXTURE2D_LOD(_R172LocalMap,sampler_R172LocalMap,uv,clamp(mip+.19,.69,4.75)).rgb;
            // Keep the high range of the route map under local LDR details.
            float gain=1.08+1.32*smoothstep(.07,.72,dot(scene,float3(.218,.706,.076)));
            previous=lerp(previous,scene*gain,weight*(.76-.42*lip));
        }
    }
    return previous;
}
float3 R172Emitter(int index,float3 ws,float3 ray,float blur){
    float4 light=_R171C[index];
    float4 p=_R171P[index];
    float3 d=p.xyz-ws;
    float dist=dot(d,d)+.06;
    float along=dot(ray,d);
    float3 miss=d-ray*along;
    // Lamps reflect as area lights. Shop signs have a long horizontal
    // aperture; passing brake lamps are compact, with a soft second lobe.
    float shop=step(1.5,p.w)*(1-step(5.5,p.w));
    float car=step(5.5,p.w);
    float scale=lerp(.36,.125,car);
    float2 tangent=float2(1-.81*shop,1+.45*shop);
    float radius=scale+dist*blur;
    float d2=dot(miss.xz,miss.xz)*tangent.x+miss.y*miss.y*tangent.y;
    float spec=radius/(radius+d2);
    float tail=radius/(radius+.088*d2);
    float k=light.w*saturate(along)*scale/radius;
    return light.rgb*k*(spec*spec*(4.1+car*1.9)+tail*tail*.19);
}
float3 R172Lights(float3 p,float3 ray,float spread){
    float3 s=0;
    [branch] if(_R172Optical.y+_R172Optical.z>.5){
        float blur=clamp(.00165+spread*.16,.00165,.025);
        [loop] for(int j=0;j<(int)_R172Optical.y;j++)s+=R172Emitter(j,p,ray,blur);
        [loop] for(int i=0;i<(int)_R172Optical.z;i++)s+=R172Emitter(10+i,p,ray,blur);
    }
    return s;
}
#endif
