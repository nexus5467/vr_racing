// NEW R14.32 ray query. The last triangle is a calibration target at x=10.
[[vk::binding(0,0)]] RaytracingAccelerationStructure world;
[[vk::binding(1,0)]] RWStructuredBuffer<uint4> outData;
[numthreads(8,8,1)]
void main(uint3 id:SV_DispatchThreadID){
    uint k=id.y*640+id.x;
    float2 xy=(float2(id.xy)+.5-float2(320,180))/180;
    float3 eye=float3(4.15,1.87,5.35);
    float3 f=normalize(float3(0,.45,0)-eye);
    float3 x=normalize(cross(f,float3(0,1,0)));
    float3 y=cross(x,f);
    RayDesc r;
    r.Origin=eye;
    r.Direction=normalize(f+.34*(x*xy.x-y*xy.y));
    r.TMin=.001;r.TMax=30;
    // Explicit calibration triangle centre, outside, range-limited miss.
    if(k<3){
        r.Origin=float3(k==1?12:10,0,0);
        r.Direction=float3(0,0,1);
        if(k==2)r.TMax=3;
    }
    RayQuery<RAY_FLAG_FORCE_OPAQUE> q;
    q.TraceRayInline(world,RAY_FLAG_NONE,0xff,r);
    while(q.Proceed()){}
    bool hit=q.CommittedStatus()==COMMITTED_TRIANGLE_HIT;
    float2 bary=0;float t=0;uint index=0xffffffff;
    if(hit){
        index=q.CommittedPrimitiveIndex();
        t=q.CommittedRayT();
        bary=q.CommittedTriangleBarycentrics();
    }
    outData[k]=uint4(index,asuint(t),asuint(bary));
}
