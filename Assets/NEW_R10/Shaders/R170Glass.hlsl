#ifndef VR_RACING_R170_GLASS
#define VR_RACING_R170_GLASS
// NEW R14.30. Measurements are in the source pane tangent plane, in metres.
// Motor phase, current & last periods, time the blade spent parked in between.
float4 _R170Wipe;
// Water held on glass, relative airspeed, integrated runoff clock, driver view.
float4 _R170Film;
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
// Set per camera. Main desktop view can reuse URP's opaque colour. Each
// other camera, economy and stereo use a bent ray into the local capture.
float4 _R171Pane;
float3 R170Cell(float2 uv)
{
    float3 h=frac(uv.xyx*float3(.1031,.103,.0973));
    h+=dot(h,h.yzx+33.33);
    return frac((h.xxy+h.yzz)*h.zyx);
}

// Angular linkage with symmetric acceleration on each half stroke.
// Derive the exact last passage on the outward OR return leg. Intermittent
// pauses and the first stroke have no fictitious, always-clean sector.
void R170Sweep(float2 p,float reach,float span,float rest,float gauge,float2 dir,
               inout float water,inout float blade,inout float glint,inout float residue)
{
    float phase=_R170Wipe.x;
    // R178. Uniform blade directions arrive from the pane vertices.
    float along=dot(p,dir);
    float z=dot(p,float2(dir.y,-dir.x));
    float aa=clamp(.62*fwidth(z),.00052,.005);
    float radius=length(p);
    float radialAA=fwidth(radius);
    // Outside the wipe annulus, avoid both sweep histories. Take derivatives
    // before the branch. The knuckle and rubber stay within these margins.
    [branch] if(radius>reach+.036 || (p.y<0 && abs(z)>.024))return;
    // p.y >= 0 in the wiping sector. Fast atan on the first quadrant.
    float2 ap=abs(p);
    float t=min(ap.x,ap.y)/max(.00001,max(ap.x,ap.y));
    float theta=t*(.999866+t*t*(-.3302995+t*t*(.180141+t*t*(-.085133+.0208351*t*t))));
    if(ap.y>ap.x)theta=1.57079633-theta;
    if(p.x>0)theta=3.14159265-theta;
    float u=(theta-rest)/span;
    float halfCross=sqrt(.125*saturate(min(u,1-u)));
    float crossing=u<.5?halfCross:.5-halfCross;
    float elapsed=phase*_R170Wipe.y;
    elapsed+=phase>=1-crossing?(crossing-1)*_R170Wipe.y:
             phase>=crossing?-crossing*_R170Wipe.y:_R170Wipe.w+crossing*_R170Wipe.z;
    float r=radius/reach;
    float inside=smoothstep(.125,.143,r)*(1-smoothstep(.99,1,r))*step(0,p.y)*
                 smoothstep(-.006,.006,u)*(1-smoothstep(.994,1.006,u));
    // Use min for overlapping arms so their ages never multiply.
    float recovered=smoothstep(.054,lerp(2.21,.91,_R170Film.x),elapsed);
    water=min(water,_R170Film.x*lerp(1,.022+.978*recovered,inside));

    // A pair of narrow water fronts at either end of the lip, and finer
    // radial streaks. Their age is measured since the actual last crossing.
    float lengthM=radius;
    float fade=exp2(-elapsed*2.78)*inside*_R170Film.x;
    float streak=.5+.5*sin(lengthM*294+1.91*sin(lengthM*65));
    float bands=streak*streak*(1-smoothstep(.006,.017,radialAA));
    float edge=1-smoothstep(.002,.01,reach*min(abs(r-.974),abs(r-.153)));
    float front=(1-smoothstep(.0015,.0055+aa,abs(abs(z)-.010)))*
        step(0,along)*step(.001,phase);
    residue=max(residue,fade*(.16*bands+.50*edge+.56*front));
    [branch] if(_R171Pane.y>.5||abs(z)>.024||along<0)return;
    float s=along/reach;
    float lip=.0058+.0015*gauge;
    float rubber=smoothstep(.124,.14,s)*(1-smoothstep(.986,1,s))*
                 (1-smoothstep(lip-aa,lip+aa,abs(z)));
    float offset=.016*sin(saturate(s/.565)*3.141593);
    float arm=step(0,s)*step(s,.565);
    float steel=arm*(1-smoothstep(.004-aa,.006+aa,abs(z-offset)));
    float joint=1-smoothstep(.010-aa,.014+aa,length(float2(z,along-.559*reach)));
    float highlight=steel*(1-smoothstep(.0005,.0014+aa,abs(z-offset-.002)))+
                    rubber*(1-smoothstep(.0006,.0013+aa,abs(z+lip*.61)));
    glint=max(glint,highlight);
    blade=max(blade,max(rubber,max(steel,joint)));
}

// Side jets descend while the wind carries them aft along local -Z.
// The elongated wake follows each head and fades before the next one forms.
float R170Runoff(float2 p,float air,float clock)
{
    p.x-=p.y*(.11+1.42*air);
    float lane=p.x*22;
    float3 h=R170Cell(float2(floor(lane),19.3));
    float k=frac(p.y*3.7+clock*(.22+.37*h.y)+h.z);
    float dx=(frac(lane)-.5)+(h.x-.5)*.52+.052*sin(p.y*47+h.z*37+clock*.74);
    float width=.019+.022*h.y;
    float aa=clamp(.55*fwidth(dx),.009,.05);
    float head=1-smoothstep(width-aa,width+aa,length(float2(dx,(k-.116)*2.86)));
    float trail=(1-smoothstep(.006,.014+aa,abs(dx)))*smoothstep(.108,.123,k)*(1-smoothstep(.13,.76,k));
    return (head*.66+trail*.34)*smoothstep(.17,.75,h.x+.22*_R170Film.x);
}

void R170WetPane(float2 p,bool side,float water,float blade,float glint,
                 float3 light,float3 env,bool economy,float residue,float2 pixel,float3 eyeWS,
#ifdef R193_812_PANE
                 float3 paneOS, float3 rightOS, float3 upOS,
#endif
                 inout float3 rgb,inout float alpha)
{
    float air=_R170Film.y;
    float clock=_R170Film.z;
    float flow=0;
    // Under the lowest quality tier only the thin wakes are omitted.
    if(side&&!economy)flow=R170Runoff(p,air,clock);
    float2 grid=p*(side?float2(48,44):float2(54,50));
    float3 seed=R170Cell(floor(grid));
    float age=frac(clock*(.24+.21*seed.x)+seed.z);
    float2 off=frac(grid)-.5-(seed.xy-.5)*.49;
    off.y+=(side?.23:.09)*(age-.5);
    if(side)off.x+=air*(age-.5)*.19;
    off.y*=side?.72:.88;
    float radius=(.058+.139*seed.y)*lerp(.76,1,saturate(water*2));
    float aa=clamp(.55*max(fwidth(grid.x),fwidth(grid.y)),.023,.204);
    float disk=(1-smoothstep(radius-aa,radius+aa,length(off)))*
               smoothstep(0,.075,age)*(1-smoothstep(.84,1,age));
    float opacity=disk*(.31+.38*seed.z)*smoothstep(.04,.38,water+.22-seed.x*.32);
    opacity=saturate((opacity+flow)*water);
    float arc=smoothstep(-.025,.097,off.y-.56*off.x);
    float3 bead=lerp(float3(.018,.039,.061),float3(.82,.91,1),arc)*light;
    bead+=env*(.19+.31*arc)+flow*light*.59;
    // Unit-sphere cap in the tangent frame of the current eye. Bend
    // incident light using air/water eta. Clamp to a small relative
    // displacement so distant lights remain legible on the driver's axis.
    // All coverage below is alpha composite. Skip the no-op divisions in
    // a completely dry part of a sweep, after the derivative instructions.
    [branch] if(residue==0 && opacity==0 && blade==0)return;
    float trace=saturate(.28*residue);
    float wetAlpha=trace+(1-trace)*alpha;
    rgb=(rgb*alpha*(1-trace)+(.076*light+.56*env)*trace)/max(.001,wetAlpha);
    alpha=wetAlpha;
    [branch] if(opacity>.003){
        float2 cap=off/max(.046,radius);
        cap*=rsqrt(max(1,dot(cap,cap)*1.19));
#ifdef R193_812_PANE
        // NEW R14.53. Trace from the eye through two locally parallel
        // sheets and a drop on the far surface. Parallel interfaces
        // cancel in angle. Only the cap can steer an exiting ray.
        float3 baseWS=TransformObjectToWorldDir(paneOS);
        float3 toward=-eyeWS;
        float cos0=dot(toward,baseWS);
        baseWS*=cos0<0?-1:1;
        cos0=saturate(abs(cos0));
        float3 waterRay=toward*.75188+
           baseWS*(sqrt(.43467647+.56532353*cos0*cos0)-.75188*cos0);
        float cap2=dot(cap,cap);
        float relief193=lerp(.22,.39,seed.y)*saturate(1.18-2.45*aa);
        float3 slopeWS=TransformObjectToWorldDir(rightOS*cap.x+upOS*cap.y,false);
        float3 wetNormal=normalize(baseWS+slopeWS*relief193);
        float cos1=saturate(dot(waterRay,wetNormal));
        float disc193=1.-1.768901*(1.-cos1*cos1);
        float3 exitRay=1.33*waterRay+(sqrt(saturate(disc193))-1.33*cos1)*wetNormal;
        // The transmitted sample fades smoothly into the existing reflected
        // lobe at the critical angle. No abrupt TIR discontinuity.
        float transmitted=smoothstep(.002,.11,disc193);
        float3 deltaWS=exitRay-toward;
        deltaWS*=transmitted*rsqrt(1.+22.*dot(deltaWS,deltaWS));
        float3 through;
        [branch] if(_R171Pane.x>.5){
            float2 uv=GetNormalizedScreenSpaceUV(pixel);
            float2 bend=mul((float3x3)UNITY_MATRIX_V,deltaWS).xy;
            float2 deltaUV=bend*float2(1,-1)*min(35.,_ScaledScreenParams.y*.024)*rcp(_ScaledScreenParams.xy);
            through=SampleSceneColor(clamp(uv+deltaUV,.001,.999));
        }else{
            // Each stereo eye sees a different angle, but both rays land
            // on the same physical bead. Bound the departure for comfort.
            through=R10Env(toward+.52*deltaWS,1.38+aa)*(.23+.74*light);
        }
        float rim=smoothstep(.34,.84,cap2);
        float2 spark=cap-float2(-.26,.45);
        float highlight=(1-smoothstep(.048,.17+aa*.4,dot(spark,spark)))*saturate(1.11-aa*3.6);
        float3 waterLight=lerp(bead*.65+.14*env,through,transmitted);
        bead=waterLight*(.95-.38*rim)+bead*(.17+.19*rim)+(.34*light+.032)*highlight;
        opacity=min(.84,opacity*(1.23-.26*aa));
#else
        float3 tangent=float3(cap,sqrt(max(.04,1-dot(cap,cap))));
        float3 bend=refract(float3(0,0,-1),tangent,.75188);
        float3 through;
        [branch] if(_R171Pane.x>.5){
            float2 sampleUV=GetNormalizedScreenSpaceUV(pixel);
            float2 shift=bend.xy*float2(1,-1)*min(14.0,_ScaledScreenParams.y*.014)*rcp(_ScaledScreenParams.xy);
            through=SampleSceneColor(clamp(sampleUV+shift,.001,.999));
        }else{
            float3 viewOffset=mul((float3x3)UNITY_MATRIX_I_V,float3(bend.xy*.47,0));
            through=R10Env(-eyeWS+viewOffset,1.38)*(.23+.74*light);
        }
        float rim=smoothstep(.34,.84,dot(cap,cap));
        float highlight=1-smoothstep(.048,.17,dot(cap-float2(-.26,.45),cap-float2(-.26,.45)));
        bead=through*(.94-.42*rim)+bead*(.18+.24*rim)+(.37*light+.037)*highlight;
        opacity=min(.88,opacity*1.26);
#endif
    }
    float outA=opacity+(1-opacity)*alpha;
    rgb=(alpha*rgb*(1-opacity)+bead*opacity)/max(.001,outA);
    alpha=outA;
    rgb=lerp(rgb,float3(.006,.012,.019)+(.062*glint)*light,blade);
    alpha=lerp(alpha,.997,blade);
}
#endif
