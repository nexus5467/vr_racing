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
// Interpolate light on fixed surfaces, retaining instrument and LED emissions.
float4 _R144Sky, _R144Bounce, _R144Source, _R144Edges, _R144Beam, _R144Water;
float4 _R145Wake, _R145Scatter;
float3 R144Trim(){
 return lerp(R10Night(),1.0.xxx,_R144Edges.w*_R13Volume.w);
}
float3 R144Incident(float3 p,float3 n,float3 worldN,float3 view){
 // p is relative to the driver's eye in vehicle axes. The analytically
 // softened window edges follow the car, the sun and moon stay world locked.
 float3 d=_R144Beam.xyz;
 float door=lerp(_R144Edges.x,_R144Edges.y,smoothstep(-.42,.42,p.x));
 float3 ceilingHit=p+d*(max(.02,.17-p.y)/max(.18,d.y));
 float throughSide=smoothstep(.56,.77,abs(ceilingHit.x));
 float throughFront=smoothstep(.23,.49,ceilingHit.z);
 float open=max(_R144Edges.z,max(throughFront,throughSide));
 float facing=saturate(dot(d,n));
 float head=saturate(.48+.59*n.y);
 float side=smoothstep(.26,.76,abs(p.x));
 float reach=smoothstep(-.86,-.27,p.y);
 float entrance=lerp(.26,1,open);
 float shade=lerp(.76,1.09,door);
 float3 light=_R144Sky.rgb*shade*lerp(.74,1.02,head);
 float3 beam=_R144Source.rgb;
 float pane=lerp(.22,1,facing);
 float3 cabin=light+beam*(entrance*pane*reach);
 float rim=1-saturate(abs(dot(worldN,view)));
 float spill=reach*(.42+side*.76+head*.71+rim*rim);
 // Scatter off the sill and lower fascia, preserving instrument emission.
 cabin+=_R144Bounce.rgb*(2.42*spill+.23+.25*saturate(-n.y));
 cabin+=_R144Sky.rgb*reach*(.035+.057*saturate(n.y));
 // Non-flashing refracted bands, fixed to the water rather than the camera.
 // Per-vehicle phase is calculated once on CPU to avoid long-route precision loss.
 [branch] if(_R144Water.z>.003 && _R144Beam.w>.5){
    float2 w=sin(float2(dot(p,float3(6,2,4)),dot(p,float3(-2,5,7)))+_R144Water.xy);
    float caustic=saturate(1-abs(w.x*.59+w.y*.52)*2.2);
    // One soft pool sweeps across real car-space normals. The beam passes
    // overhead without tinting the instrument emission or changing exposure.
    float3 delta=p-float3(_R145Wake.x*.78,-.19,.53+_R145Wake.z*.36);
    float pool=saturate(1-dot(delta,delta)*.91);
    float response=.34+.66*saturate(dot(_R145Wake.xyz,n));
    cabin+=_R145Scatter.rgb*reach*response*(.43+1.87*pool*pool+side*.36);
    cabin+=float3(.042,.293,.321)*caustic*caustic*head*reach*_R144Water.z;
 }
 return lerp(1.0.xxx,cabin,_R144Edges.w*_R13Volume.w);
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
 float night=max(_R144Source.w,max(_R09Environment.x,_R09Environment.y));
 light*=R144Incident(p-float3(.99,.946,.355),localN,n,v);
 float3 panel=float3(.074,.103,.129)*(.52+night*.64)+float3(.15,.049,.017)*(_R13Glow.x+.55*_R13Glow.w);
 float facing=1-abs(dot(v,n));
 float contact=saturate(surfaceAO);
 float visibility=occ*(1-contact*(.53+.23*contact));
 // Keep a small amount of indirect fill in tight corners.
 panel+=night*(.042+.068*_R13Glow.x)*float3(.76,.27,.12);
 // NEW R14.46. A local broad window reflection rides over the curved
 // trim. Use the same sky and door bounce as the diffuse illumination.
 // Occlusion remains downstream so seams cannot emit a bright border.
 float3 ray186=mul((float3x3)_R13Local,reflect(-v,n));
 float overhead=saturate(.25+.77*ray186.y+.23*max(0,ray186.z));
 float pane=saturate(.73*abs(ray186.x)+.28*side+.32*overhead);
 float3 tint=lerp(1.0.xxx,_R144Sky.rgb,_R144Edges.w*.72);
 float3 reflected=tint*(.018+.025*pane)*facing*facing;
 reflected+=_R144Bounce.rgb*(.027*side*foot*pane*_R144Edges.w);
 return (light+panel*pool+reflected)*max(.16,visibility);
}
#endif
