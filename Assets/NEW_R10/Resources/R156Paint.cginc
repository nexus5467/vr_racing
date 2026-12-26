#ifndef VRR_R156_PAINT
#define VRR_R156_PAINT
// The red and alpha channels of the existing linear 512² grain are nearly
// isotropic. Keep the brushed and wood channels out of the clear layer.
// Fade as the surface footprint approaches 4 mm. No camera-space dithering.
float3 R156Peel(float2 grain,float2 dx,float2 dy){
    float footprint=max(dot(dx,dx),dot(dy,dy));
    float amount=1-smoothstep(.000001,.000016,footprint);
    float2 slope=grain*float2(.015,.012)*amount;
    return float3(slope,.72*slope.x-.81*slope.y);
}
// Undercoat receives less sky near the sill. On pearl and silver most of
// the facing reflection is still the environment, not a white additive rim.
float3 R156Base(float3 dye,float3 light,float3 beam,float3 ambient,
                float metal,float clear,float edge,float key,float scatter,
                float flake,float height,float ny){
    float pearl=smoothstep(.25,.67,min(dye.r,min(dye.g,dye.b)));
    float grazing=edge*edge*edge*edge*edge;
    float exposure=smoothstep(.18,.94,height+.22*ny);
    float shelter=lerp(.70,1.025,exposure);
    float transmission=1-clear*(.081+.178*pearl+(.71-.095*pearl)*grazing);
    float3 layer=dye*light*(1-.34*metal)*transmission;
    layer*=lerp(1,.75+.25*key*key,clear*(1-.76*pearl));
    float3 broad=beam*scatter;
    float3 mica=ambient*(.047+.063*metal)+broad*(.13+.22*metal);
    layer+=clear*dye*((.15+.33*metal)*broad+.017*(1-pearl)*(1-key)*ambient+flake*mica);
    return max(0,layer)*shelter;
}
float3 R156Reflection(float3 env,float3 dye,float metal,float coat,float clear,float edge){
    float e2=edge*edge;
    float f=.044+.87*e2*e2*edge;
    // Slightly broader coloured return beneath a neutral dielectric film.
    float3 tinted=(.026+.088*metal)*dye*(1-f);
    return env*(.28*coat+.81*clear)*(f+tinted);
}
float3 R156Shoulder(float3 spec){
    return spec/(1+.49*max(spec.x,max(spec.y,spec.z)));
}
#endif
