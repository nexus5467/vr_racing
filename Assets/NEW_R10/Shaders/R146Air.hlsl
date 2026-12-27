#ifndef VRR_R146_AIR
#define VRR_R146_AIR
#ifndef R171_STATE
#define R171_STATE
float4 _R171Night;
#endif
TEXTURE2D(_R146Sun);
float4 _R146Atlas; // sun ray slope in xz, 0 off / 1 eco / 2 normal, rain

// Manual comparison before interpolation avoids light leaks between the street and a roof.
float R146Shade(float3 p,float3 n){
    float shade=0;
    float2 q=p.xz-p.y*_R146Atlas.xy;
    bool city=p.x>950;
    float2 t=city?(q-float2(1080,96))*float2(2048./768.,1536./576.):
                   (q+float2(1640,450))*float2(2048./2440.,2048./1900.);
    float2 span=float2(2048,city?1536:2048);
    float2 edge=min(t,span-t);
    float fade=saturate((min(edge.x,edge.y)-2)*.024);
    [branch] if(_R146Atlas.z>.5 && fade>0 && p.x>=-1640){
        t.y+=city?0:1536;
        float bias=(city?.28:.86)*(1.0+1.7*(1-abs(n.y)));
        float threshold=p.y+100+bias;
        float strength=fade*(1-.68*_R146Atlas.w);
        [branch] if(_R146Atlas.z<1.5){
            float height=LOAD_TEXTURE2D(_R146Sun,int2(t)).r*(65535./54.);
            shade=saturate((height-threshold)*.68)*strength;
        }else{
            t-=.5;
            int2 a=(int2)t;
            float2 f=frac(t);
            float4 h=float4(LOAD_TEXTURE2D(_R146Sun,a).r,LOAD_TEXTURE2D(_R146Sun,a+int2(1,0)).r,
                            LOAD_TEXTURE2D(_R146Sun,a+int2(0,1)).r,LOAD_TEXTURE2D(_R146Sun,a+1).r);
            float4 occ=saturate((h*(65535./54.)-threshold)*(city?1.35:.58));
            shade=lerp(lerp(occ.x,occ.y,f.x),lerp(occ.z,occ.w,f.x),f.y)*strength;
        }
    }
    return shade;
}

// Keep neutrals in the light, blue skylight in occlusion and warm points of interest.
float3 R146Day(float3 c,float3 p,float3 n,float d,float weight){
    if(_R146Atlas.z<.5)return c;
    float dark=R146Shade(p,n);
    float3 key=lerp(float3(1.045,1.012,.951),float3(.81,.89,.99),_R146Atlas.w);
    float3 fill=lerp(float3(.38,.49,.65),float3(.53,.64,.76),saturate(1-n.y));
    float3 outRGB=c*lerp(key,fill,dark*weight);
    float valley=1-smoothstep(32,520,p.y);
    float air=smoothstep(65,790,d)*(.24+.14*valley);
    // NEW R14.30. Shorter, cooler aerial perspective beyond the braking zone.
    float veil=_R146Atlas.w*smoothstep(38,307,d);
    float3 haze=lerp(float3(.238,.351,.471),float3(.243,.295,.351),_R146Atlas.w);
    float3 day=lerp(outRGB,haze,air+(1-air)*veil*.47);
    float3 night=lerp(c*float3(.093,.161,.31),float3(.026,.052,.109),smoothstep(38,246,d)*.78);
    return lerp(day,night,_R171Night.x);
}
float R146Hash(float2 p){
    float3 v=frac(p.xyx*float3(.1031,.1030,.0973));
    v+=dot(v,v.yzx+33.33);
    return frac((v.x+v.y)*v.z);
}
float R146Noise(float2 p){
    float2 a=floor(p),f=frac(p); f=f*f*(3-2*f);
    return lerp(lerp(R146Hash(a),R146Hash(a+float2(1,0)),f.x),
                lerp(R146Hash(a+float2(0,1)),R146Hash(a+1),f.x),f.y);
}
#endif
