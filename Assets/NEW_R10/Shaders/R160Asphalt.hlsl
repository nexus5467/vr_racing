#ifndef R160_ASPHALT
#define R160_ASPHALT
// NEW R14.20. Distance in metres, aligned with R158Road.JointCell for each axle.
// Steel edge bands flank a recessed elastomer strip. Integrate over the footprint
// so an unresolved joint in either eye can't turn into a flickering black row.
float R160Strip(float d,float radius,float aa)
{
    return saturate((radius-d)/aa+.5)*saturate(2*radius/aa);
}
float3 R160Joint(float3 c,float station,float pitch,float width)
{
    float d=abs(frac(station/pitch+.5)-.5)*pitch;
    float aa=max(.002,width);
    float gap=R160Strip(d,.056,aa);
    float plate=R160Strip(d,.125,aa);
    float lip=R160Strip(abs(d-.080),.013,aa);
    return lerp(c,c*(1-.26*plate-.48*gap)+float3(.051,.063,.075)*lip,1-smoothstep(.13,.46,aa));
}
#endif
#ifdef R160_PAVED
#ifndef R160_WEAR
#define R160_WEAR
// Existing road coordinates unwrap the curves. Use two scales of bitumen,
// polishing in wheel paths, and a short drain in the existing shoulder.
void R160Binder(inout half3 col,inout half3 n,inout half gloss,float2 at,float across,
    float shoulder,float rubber,float wear,float chips,float kerb)
{
    float2 w=max(.001,fwidth(at));
    float foot=max(w.x,w.y);
    float proximity=1-smoothstep(.07,.36,foot);
    float edge=min(across,1-across)*21-kerb*21;
    float drift=.12*(wear-.5)+.025*(chips-.5);
    float run=abs(frac((at.x+drift)*.25+.22)-.5)*4;
    float ridge=R160Strip(run,.017,w.x+.004);
    float bay=floor((at.y+2.2)*.077);
    float r=R146Hash(float2(bay,floor((at.x+drift)*.25+.22)));
    float inside=abs(frac((at.y+2.2)*.077)-.5)*12.987;
    float repair=max(run-(.52+.65*r),inside-2.46-r*2)+.14*(chips-.5);
    float patch=smoothstep(.712,.79,r)*(1-smoothstep(-.06,.06+foot,repair));
    float cured=patch*(.11+.12*chips)+.17*ridge*proximity;
    col*=1-cured;
    col+=half3(.008,.006,.003)*shoulder*wear;
    gloss+=.084*rubber+.077*patch+.041*wear;
    if(_R160Quality<.5 || proximity<.001)return;
    float grain=R146Noise(at*18.4);
    float flake=R146Hash(floor(at*float2(167,133)));
    float flakeAA=1-smoothstep(.003,.018,foot);
    float seed=(grain-.5)*(1-smoothstep(.028,.089,foot));
    float scatter=(flake-.5)*flakeAA;
    col*=1+.245*seed+.29*scatter;
    gloss+=.083*seed+.098*scatter;
    n.xy+=float2(seed,scatter)*.062;
    if(_R160Quality>1.5){
        float raw=R146Noise(at*float2(1.6,4.72));
        float split=abs(repair+.045*(raw-.5));
        float filler=R160Strip(split,.015,foot)*smoothstep(.712,.79,r);
        col*=1-.37*filler*proximity;
        gloss+=.037*filler;
    }
    float border=R160Strip(abs(edge-.047),.032,w.x);
    float grate=abs(frac((at.y+3.7)*.05)-.5)*20;
    float limit=max(abs(edge-.29)-.18,grate-.51);
    float frame=1-smoothstep(-.015,.014+foot,limit);
    float slot=R160Strip(abs(frac(at.y*10)-.5)*.1,.029,w.y);
    float vent=slot*(1-smoothstep(-.055,-.032+foot,limit))*(1-smoothstep(.043,.094,w.y));
    col=lerp(col*(1-.39*border*proximity),half3(.044,.049,.054)*(1-.89*vent),frame*proximity);
    gloss=lerp(gloss,.38-.29*vent,frame*proximity);
}
#endif
#endif
