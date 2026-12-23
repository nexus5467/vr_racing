#ifndef VR_R13_LIGHT
#define VR_R13_LIGHT
TEXTURE3D(_R13Field);SAMPLER(sampler_R13Field);
float4x4 _R13Local;
float4 _R13Volume;
float4 _R13Glow;
// A low frequency contact field lets trim cast into the surrounding fascia.
// The fine component is stored on the current kit's vertices.
float3 R13Seat(float3 ws){
 return mul(_R13Local,float4(ws,1)).xyz-_R13Volume.xyz;
}
float R13Occlusion(float3 ws,float3 normal){
 if(_R13Volume.w<.5)return 1;
 // Raster samples in the bake are centred at lo + k * voxelSize. Offset
 // after the world-to-cabin transform, including on distant route segments.
 float3 localN=mul((float3x3)_R13Local,normal);
 float3 uv=(R13Seat(ws)+localN*.012)/float3(1.98,1.116,1.32)+.5/float3(120,72,88);
 float3 edge=saturate(min(uv,1-uv)*25);
 float occ=SAMPLE_TEXTURE3D_LOD(_R13Field,sampler_R13Field,saturate(uv),0).r;
 // Keep open panels bright and reserve the deep end for joints.
 float shadow=occ*(.42+.21*occ);
 return 1-shadow*min(edge.x,min(edge.y,edge.z));
}
float3 R13Cabin(float3 ws,float3 n,float3 v,float surfaceAO){
 float occ=R13Occlusion(ws,n);
 // R14.3 shifts the sampled volume up 85 mm towards the visor.
 // Keep the footwell falloff and instrument pool at their original height.
 float3 p=R13Seat(ws)+float3(0,.085,0);
 float3 localN=mul((float3x3)_R13Local,n);
 float sky=saturate(.36+.51*localN.y+.16*abs(localN.x)-.07*localN.z);
 float key=saturate(dot(GetMainLight().direction,n)*.5+.5);
 float foot=smoothstep(.14,.81,p.y);
 float side=smoothstep(.35,.95,abs(p.x-.99));
 float3 light=lerp(float3(.51,.57,.66),float3(1.10,1.075,1.014),sky*.76+key*.24);
 light*=.56+.44*foot+.16*side;
 float3 diff=p-float3(.99,.662,.892);
 float pool=exp2(-dot(diff,diff)*10);
 float night=max(_R09Environment.x,_R09Environment.y);
 float3 panel=float3(.074,.103,.129)*(.52+night*.64)+float3(.15,.049,.017)*(_R13Glow.x+.55*_R13Glow.w);
 float facing=1-abs(dot(v,n));
 float contact=saturate(surfaceAO);
 float visibility=occ*(1-contact*(.53+.23*contact));
 // Keep a small amount of indirect fill in tight corners.
 return (light+panel*pool+.036*facing*facing)*max(.16,visibility);
}
#endif
