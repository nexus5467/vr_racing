#ifndef VRR_R156_812_SEAM
#define VRR_R156_812_SEAM
// Equal left and right shut-lines in original panel coordinates, evaluated
// before the moving leaf is clipped. All distances are in metres.
float R174Shut(float3 p,out float3 gradient){
    float y=p.y-.223;
    float slope=saturate((p.y-.844)/.206);
    float u=saturate((p.y-.864)/.088);
    float leading=.304-p.z-.067*slope-.075*saturate(1-y*5);
    float top=.291-p.z-.122*u*u*(3-2*u);
    float trailing=p.z+1.01-.17*saturate(1-y*2.25)-.048*slope;
    float dy=leading<top?(.375*step(y,.20)-.3252*step(.844,p.y)):(-8.31818*u*(1-u));
    float3 a=normalize(float3(0,dy,-1));
    float3 b=normalize(float3(0,.3825*step(y,.4444)-.233*step(.844,p.y),1));
    float s=min(leading,top)*abs(a.z);
    float t=trailing*b.z;
    gradient=s<t?a:b;
    if(y<min(s,t))gradient=float3(0,1,0);
    return min(y,min(s,t));
}
float R174Reveal(float3 p){
    return smoothstep(.767,.827,abs(p.x))*(1-smoothstep(.854,.909,p.y));
}
float3 R174FoldNormal(float3 worldN,float3 panel){
    float3 axis;
    float sd=R174Shut(panel,axis);
    float footprint=max(.0002,fwidth(sd));
    float roll=saturate(1-abs(abs(sd)-.00235)/(.00205+.39*footprint));
    float slope=sign(sd)*roll*min(1,.0029/footprint)*R174Reveal(panel);
    float3 tangent=TransformObjectToWorldDir(axis);
    return SafeNormalize(worldN-.49*slope*(tangent-dot(tangent,worldN)*worldN));
}
float3 R156DoorFold(float3 lit,float3 p){
    float3 unused;
    float sd=R174Shut(p,unused);
    float width=max(.00015,fwidth(sd));
    float band=abs(sd);
    float core=saturate((.00168+.5*width-band)/width)-saturate((-.00168+.5*width-band)/width);
    float bevel=saturate(1-abs(band-.00284)/(.0019+.46*width))*min(1,.0029/width);
    float3 edge=lit*(1+bevel*(sd>0?.065:-.145));
    float3 rubber=.032*lit+float3(.0029,.0038,.0050);
    return lerp(lit,lerp(edge,rubber,core),R174Reveal(p));
}
#endif
