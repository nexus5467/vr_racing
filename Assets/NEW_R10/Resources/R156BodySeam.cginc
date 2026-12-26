#ifndef VRR_R156_812_SEAM
#define VRR_R156_812_SEAM
// Signed distance in the closed chassis frame, identical on the stationary
// and hinged copies. The two folds share the 812 cut in R148Door.hlsl.
// Body-local coordinates are essential here: world axes move with the hinge.
float3 R156DoorFold(float3 lit, float3 q)
{
    float low=q.y-.223;
    float h=saturate((q.y-.844)/.206);
    float front=min(.304-q.z-.067*h-.075*saturate(1-low*5),
                    .291-q.z-.122*smoothstep(.864,.952,q.y));
    float rear=q.z+1.01-.17*saturate(1-low*2.25)-.048*h;
    float seam=min(low,min(front,rear));
    // Filter the signed distance before folding at the centre, to keep a
    // narrow shut-line stable under oblique viewing and stereo disparity.
    float footprint=max(.00015,fwidth(seam));
    float d=abs(seam);
    float core=saturate((.00165+.5*footprint-d)/footprint)
              -saturate((-.00165+.5*footprint-d)/footprint);
    float lip=saturate(1-abs(d-.00245)/(.00145+.4*footprint));
    float coverage=smoothstep(.774,.836,abs(q.x))*(1-smoothstep(.862,.905,q.y));
    float edge=lip*min(1,.002/footprint)*(seam>0?.115:-.21);
    return lit*(1+coverage*(edge*(1-core)-.91*core));
}
#endif
