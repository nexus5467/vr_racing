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
#ifdef VRR_R10_LIGHT
// NEW R14.40. Average a strip over the local pixel. Use the unfurled
// coordinate for the footprint so adjacent digits do not broaden at seams.
float R180Stroke(float d,float halfWidth,float footprint){
    float w=max(.014,footprint*.53);
    return min(saturate((halfWidth+w-d)/ (2*w)),halfWidth/w);
}
float R180Glyph(float d,float2 footprint){
    float fw=clamp(max(footprint.x*.71,footprint.y),.046,.262);
    return R180Stroke(d,.081+.031*fw,fw);
}
// The period is measured in ticks per screen pixel. Minor marks approach
// their mean duty while long marks remain anchored to the actual angles.
float R180Scale(float phase,float pitch,float duty){
    float d=abs(frac(phase+.5)-.5);
    float resolved=R180Stroke(d,duty*.5,clamp(pitch,.04,.55));
    return lerp(resolved,duty,smoothstep(.42,.86,pitch));
}
float R180Ticks(float sweep,float divs,float majors,float radius,float footprint,float span){
    float coverage=footprint/max(.46,radius)/span;
    float fine=R180Scale(sweep*divs,coverage*divs,.204);
    float thick=R180Scale(sweep*majors,coverage*majors,.083);
    float fade=smoothstep(-coverage,coverage,sweep)*(1-smoothstep(1-coverage,1+coverage,sweep));
    float outer=1-smoothstep(.898-footprint*.53,.898+footprint*.53,radius);
    float minor=fine*smoothstep(.788-footprint*.53,.788+footprint*.53,radius);
    float major=thick*smoothstep(.667-footprint*.53,.667+footprint*.53,radius);
    return max(minor,major)*fade*outer;
}
// _R144Source.w already follows the cabin's time-filtered tunnel, ocean,
// twilight and roof lighting. Its value is identical for left and right eyes.
float R180Dark(float dark){
    return smoothstep(.09,.966,saturate(dark));
}
float3 R180Light(float3 rgb,float dark){
    // Preserve warning hues. Dim luminous white more than dark markings.
    float peak=max(rgb.r,max(rgb.g,rgb.b));
    float dim=.17+.23*smoothstep(.12,.79,peak);
    #if defined(UNITY_STEREO_INSTANCING_ENABLED) || defined(UNITY_STEREO_MULTIVIEW_ENABLED)
        dim+=.038;
    #endif
    return rgb*(1-dim*dark);
}
// Single layer optical approximation. Bevel and gasket are tied to lens
// coordinates. The reflection depends on the current eye in world space.
float3 R178Lens(float3 ink,float2 uv,float3 ws,float3 normal,bool roundFace,float darkness,float power){
    float dark=R180Dark(darkness);
    float3 v=GetWorldSpaceNormalizeViewDir(ws);
    float3 n=SafeNormalize(normal);
    float2 q=uv*2-1;
    float2 a=abs(q);
    float2 b=a-.802;
    float radius=roundFace?length(q):length(max(0,b))+min(max(b.x,b.y),0)+.802;
    float fw=clamp(fwidth(radius),.012,.18);
    float edge=smoothstep(.763,.998,radius);
    float lip=R180Stroke(abs(radius-.943),.017,fw);
    float gasket=R180Stroke(abs(radius-.883),.022,fw);
    float grazing=Pow4(1-saturate(abs(dot(n,v))));
    float3 ray=reflect(-v,n);
    float3 env=min(R10Env(ray,2.34+fw*3),1.12);
    float3 sky=R10Night()*lerp(1,.19,dark);
    float bow=.074*q.x*q.x+.12*q.y-.042*q.x;
    float strip=abs(.31-ray.y-.18*ray.x-.24*q.y+bow);
    float veil=1-smoothstep(.012,.213,strip);
    float glint=R180Stroke(abs(strip-.15),.012,fw);
    float3 glass=env*(.012+.071*grazing+.016*edge);
    glass+=float3(.74,.92,1)*sky*(.021*veil+.009*glint+.065*lip+.004*edge);
    float value=max(ink.x,max(ink.y,ink.z));
    float protect=smoothstep(.028,.375,value);
    float shadow=(.29*edge+.42*gasket)*(1-.92*protect);
    // Edge-lit diffuser, powered only with the instruments. Never bloom
    // into other panels or onto the windscreen.
    float spill=(.004+.026*smoothstep(.21,.935,radius))*(1-smoothstep(.90,.98,radius));
    float3 lit=R180Light(ink,dark)*(1-shadow);
    lit+=float3(.36,.65,.87)*power*dark*spill*(1-protect);
    return lit+glass*(1-.92*protect);
}
#endif
#endif
