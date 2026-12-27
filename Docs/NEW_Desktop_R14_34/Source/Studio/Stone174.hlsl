// R14.34 local polished stone, linear radiance masks, in world coordinates.
// RGB encodes paint, specular and ambient. Alpha encodes covered solid angle.
[[vk::binding(0,0)]] RaytracingAccelerationStructure exhibit;
struct Vertex { float4 p; float4 n; };
[[vk::binding(1,0)]] StructuredBuffer<Vertex> vertices;
[[vk::binding(2,0)]] StructuredBuffer<uint> indices;
[[vk::binding(3,0)]] RWStructuredBuffer<uint> raw;
[[vk::binding(4,0)]] RWStructuredBuffer<uint> filtered;
struct Camera { float4 eye; float4 ground; };
[[vk::push_constant]] ConstantBuffer<Camera> scene;
uint hash(uint h){h=(h^(h>>16))*0x7feb352du;h=(h^(h>>15))*0x846ca68bu;return h^(h>>16);}
uint encode(float4 v){uint4 a=(uint4)round(saturate(v)*255);return a.x|(a.y<<8)|(a.z<<16)|(a.w<<24);}
float4 decode(uint v){return float4(v&255,(v>>8)&255,(v>>16)&255,v>>24)*(1./255);}
float4 trace(float3 p,float3 D){
 RayDesc ray; ray.Origin=p;ray.Direction=D;ray.TMin=.004;ray.TMax=8.;
 RayQuery<RAY_FLAG_FORCE_OPAQUE> q;
 q.TraceRayInline(exhibit,RAY_FLAG_NONE,0xff,ray);
 while(q.Proceed()){}
 if(q.CommittedStatus()!=COMMITTED_TRIANGLE_HIT)return 0;
 uint k=q.CommittedPrimitiveIndex()*3;
 Vertex a=vertices[indices[k]],b=vertices[indices[k+1]],c=vertices[indices[k+2]];
 float2 uv=q.CommittedTriangleBarycentrics();
 float3 n=normalize(a.n.xyz*(1-uv.x-uv.y)+b.n.xyz*uv.x+c.n.xyz*uv.y+1e-8);
 n=dot(n,D)>0?-n:n;
 float3 R=reflect(D,n);
 float3 position=p+D*q.CommittedRayT();
 float2 light=position.xz+R.xz*(3.55-position.y)/max(.08,R.y)-scene.ground.xy;
 float edge=exp2(-abs(length(light*float2(.43,.63))-1)*8)*smoothstep(.02,.3,R.y);
 float fresnel=pow(1-saturate(-dot(D,n)),4);
 float lit=saturate(.42+.42*n.y-.12*n.x+.07*n.z);
 float3 H=reflect(D,n);
 float axial=saturate(1-abs(H.y-.37)*2);
 float horizon=exp2(-11*abs(H.y-.31))*saturate(.6-H.x);
 float falloff=rcp(1+.09*q.CommittedRayT()*q.CommittedRayT());
 float m=a.p.w;
 float coat=m<.5;
 float metal=m>1.5&&m<2.5;
 float tyre=m>2.5;
 float shine=(.014+edge*.72+.083*fresnel+.041*max(0,R.y)+.26*horizon+.038*axial)*(tyre?.045:metal?1.:coat?.82:.25);
 return float4(coat*(.12+.72*lit)*falloff,shine*falloff,(metal?lit*.64:tyre?.012:.052)*falloff,1);
}
[numthreads(8,8,1)]
void main(uint3 p:SV_DispatchThreadID){
 uint i=p.y*400+p.x;
 if(scene.ground.w<.5){
   float2 xz=scene.ground.xy+((p.xy+.5)/float2(400,320)-.5)*float2(7.6,6.4);
   float3 O=float3(xz.x,scene.ground.z,xz.y);
   float3 D=reflect(normalize(O-scene.eye.xyz),float3(0,1,0));
   // Cranley-Patterson rotation and an opposed pair keep the mean direction
   // centred. Less angular spread at a tyre's point of contact.
   uint h=hash(i*131+17);
   float2 u=frac(float2(h&65535,h>>16)/65536.+scene.eye.w*float2(.754877666,.569840296));
   float2 tangent=normalize(float2(D.z,-D.x)+.00001);
   float2 noise=(u-.5)*2;
   float2 jitter=(noise.x*tangent+noise.y*float2(tangent.y,-tangent.x)*.76)*.028;
   float3 delta=float3(jitter.x,0,jitter.y);
   float3 offset=float3(noise.x,0,noise.y)*.0075;
   float4 v=trace(O+offset,normalize(D+delta))+trace(O-offset,normalize(D-delta));
   raw[i]=encode(.5*v);
 }else{
   // Reconstruct at current world coordinates. Filter discontinuities in
   // coverage and reflectance less aggressively than noise on the same panel.
   float4 mid=decode(raw[i]),sum=0,lo=mid,hi=mid;
   float weight=0;
   [unroll]for(int y=-1;y<=1;y++)[unroll]for(int x=-1;x<=1;x++){
     int2 a=clamp(int2(p.xy)+int2(x,y),int2(0,0),int2(399,319));
     float4 v=decode(raw[a.y*400+a.x]);
     lo=min(lo,v);hi=max(hi,v);
     float w=exp2(-.68*(x*x+y*y)-1.65*abs(mid.a-v.a)-1.1*abs(mid.r-v.r));
     sum+=w*v;weight+=w;
   }
   float4 v=sum/weight;
   if(scene.ground.w>1.01){
     float4 old=decode(filtered[i]);
     float stable=1-smoothstep(.18,.56,abs(old.a-v.a)+.56*abs(old.r-v.r));
     float f=min(.885,1-rcp(scene.ground.w))*stable;
     float4 clipWidth=.016+.22*(hi-lo);
     v=lerp(v,clamp(old,lo-clipWidth,hi+clipWidth),f);
   }
   filtered[i]=encode(v);
 }
}
