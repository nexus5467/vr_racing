// R14.33 local polished stone, linear radiance masks, in world coordinates.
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
 float lit=saturate(.43+.35*n.y-.16*n.x+.12*n.z);
 float m=a.p.w;
 float coat=m<.5;
 float metal=m>1.5&&m<2.5;
 float tyre=m>2.5;
 float shine=(.025+edge*.75+.15*fresnel+.06*max(0,R.y))*(tyre?.045:metal?1.:coat?.82:.25);
 return float4(coat*(.17+.78*lit),shine,metal?lit*.64:tyre?.02:.08,1);
}
[numthreads(8,8,1)]
void main(uint3 p:SV_DispatchThreadID){
 uint i=p.y*320+p.x;
 if(scene.ground.w<.5){
   float2 xz=scene.ground.xy+((p.xy+.5)/float2(320,256)-.5)*float2(7.6,6.4);
   float3 O=float3(xz.x,scene.ground.z,xz.y);
   float3 D=reflect(normalize(O-scene.eye.xyz),float3(0,1,0));
   uint h=hash(i+asuint(scene.eye.w)*8191);
   float2 noise=(float2(h&65535,h>>16)-32767.5)/32768.;
   float4 v=0;
   [unroll]for(int t=0;t<2;t++){
     float2 r=(t==0?noise:float2(-noise.y,noise.x));
     v+=trace(O+float3(r.x,0,r.y)*.009,normalize(D+float3(r.x,0,r.y)*.049));
   }
   raw[i]=encode(.5*v);
 }else{
   // Edge-aware filter, soft coverage at the outline and short EMA only on a stationary view.
   float4 mid=decode(raw[i]),sum=0;float weight=0;
   for(int y=-2;y<=2;y++)for(int x=-2;x<=2;x++){
     int2 a=clamp(int2(p.xy)+int2(x,y),int2(0,0),int2(319,255));
     float4 v=decode(raw[a.y*320+a.x]);
     float w=exp2(-.36*(x*x+y*y)-.85*abs(mid.w-v.w)-.47*abs(mid.x-v.x));
     sum+=w*v;weight+=w;
   }
   float4 v=sum/weight;
   if(scene.ground.w>1.01){
     float4 old=decode(filtered[i]);
     float f=min(.80,1-rcp(scene.ground.w));
     v=lerp(v,clamp(old,v-.23,v+.23),f);
   }
   filtered[i]=encode(v);
 }
}
