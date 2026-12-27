#ifndef VRR_R178_CABIN
#define VRR_R178_CABIN
// R14.38. Reuse metre-space vertex data and existing reflections. No
// screen-space textures, transparency, per-eye offsets or additional pass.
float3 R178Binding(float3 hide,float3 thread,float3 p,float code,int model){
    float gap=(.40625-code)*32;
    float3 fw=fwidth(p);
    float footprint=max(.045,max(fw.x,max(fw.y,fw.z))*281);
    [branch] if(gap<4.8 && footprint<2.4){
        bool classic=model==1||model==9||model==17;
        bool sport=model==4||model==7||model==10||model==13||model==15;
        // An integer number of stitches round the closed grip avoids a join
        // at the bottom. Fade the pitch to its duty cycle under minification.
        float turn=atan2(p.x,p.y)*.15915494;
        float stitch=abs(frac(turn*(classic?144:sport?160:168)+.16*gap)-.5);
        float visible=1-smoothstep(.22,.82,footprint);
        float w=max(.065,.44*footprint);
        float radius=classic?1.38:sport?1.02:1.26;
        float crown=1-smoothstep(.07,.25+w,abs(gap-radius));
        float breakUp=lerp(.69,1-smoothstep(.285,.434,stitch),visible);
        float trench=1-smoothstep(.03,.45+w,gap);
        float border=1-smoothstep(.07,.49+w,abs(gap-radius));
        float mask=1-smoothstep(.55,2.4,footprint);
        float3 yarn=lerp(thread,classic?float3(.57,.387,.197):float3(.245,.271,.294),classic?.6:.26);
        hide*=1-mask*(.43*trench+.29*border);
        hide+=mask*breakUp*crown*yarn*(sport?.42:.32)*saturate(.34/w);
    }
    return hide;
}
// The lens keeps its environment when the electrics are switched off.
// Reflected energy is limited over the indicia, including the shift lamps.
#ifdef VRR_R10_LIGHT
float3 R178Lens(float3 ink,float2 uv,float3 ws,float3 normal,bool roundFace){
    float3 v=GetWorldSpaceNormalizeViewDir(ws);
    float3 n=SafeNormalize(normal);
    float2 q=uv*2-1;
    float radius=roundFace?length(q):max(abs(q.x),abs(q.y));
    float edge=smoothstep(.714,.997,radius);
    float lip=1-smoothstep(.008,.046,abs(radius-.904));
    float grazing=Pow4(1-saturate(abs(dot(n,v))));
    float3 ray=reflect(-v,n);
    float strip=abs(.31-ray.y-.18*ray.x-.34*q.y+.057*q.x);
    float falloff=1-smoothstep(.012,.212,strip);
    float3 env=min(R10Env(ray,2.28),1.28);
    float3 daylight=R10Night()*lerp(1,.16,_R171Night.x);
    float3 glass=env*(.014+.036*grazing+.012*edge);
    glass+=float3(.76,.92,1)*daylight*(.014*falloff+.045*lip+.004*edge);
    return ink*(1-.18*edge)+glass*(1-.78*saturate(max(ink.x,max(ink.y,ink.z))));
}
#endif
#endif
