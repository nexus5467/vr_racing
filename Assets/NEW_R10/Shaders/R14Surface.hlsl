#ifndef VR_R14_SURFACE_INCLUDED
#define VR_R14_SURFACE_INCLUDED
// R08 assets pack linear roughness in R, tangent slope in A and G.
TEXTURE2D(_R14HideNR);SAMPLER(sampler_R14HideNR);
TEXTURE2D(_R14MetalNR);
TEXTURE2D(_R14RubberNR);
float _R14MapsReady;

struct R14Detail {
    float3 normal;
    float grain;
    float rough;
};

// Coordinates are object-space metres. Gradients are taken before the material
// branch so adjacent small keys and bezels cannot force each other's mip level.
R14Detail R14Read(float3 p,float3 n,int family,float amount){
    R14Detail d=(R14Detail)0;
    d.normal=n;
    float2 flat=float2(p.x+.47*p.z,p.y-.82*p.z);
    float2 ux=ddx(flat),uy=ddy(flat);
    float footprint=max(length(ddx(p)),length(ddy(p)));
    float detail=(1-smoothstep(.0018,.007,footprint))*amount;
    [branch] if(_R14MapsReady>=.5 && _R10Capture.w<=.1 && detail>=.01){
        float2 scale=family==1?float2(1.77,4.13):(family==2?3.1:2.04).xx;
        float2 uv=flat*scale;
        float4 mask=float4(.55,.5,0,.5);
        [branch] if(family==1)
            mask=SAMPLE_TEXTURE2D_GRAD(_R14MetalNR,sampler_R14HideNR,uv,ux*scale,uy*scale);
        else if(family==2)
            mask=SAMPLE_TEXTURE2D_GRAD(_R14RubberNR,sampler_R14HideNR,uv,ux*scale,uy*scale);
        else {
            // A small, smooth bend breaks periodicity on wide panels. It stays
            // attached to the hide. Max derivative change is below 12%.
            uv+=.018*sin(float2(dot(p,float3(4.8,7.1,-6.7)),dot(p,float3(-8.4,3.6,5.1))));
            mask=SAMPLE_TEXTURE2D_GRAD(_R14HideNR,sampler_R14HideNR,uv,ux*scale,uy*scale);
        }
        // Neutral values measured from the project's BC3 hide. Uncorrected,
        // the A-channel bias produces a tilted highlight on large panels.
        float2 center=family==0?float2(.475,.495):float2(.5,.5);
        float2 slope=clamp((mask.ag-center)*2,-.72,.72);
        float3 local=float3(slope.x,slope.y,.47*slope.x-.82*slope.y);
        float3 delta=TransformObjectToWorldDir(local,false);
        delta*=length(local)/max(.000001,length(delta));
        delta-=n*dot(delta,n);
        float strength=family==1?.13:(family==2?.29:.57);
        d.normal=normalize(n+delta*(strength*detail));
        d.rough=(family==0?(mask.r-.616)*2.45:mask.r-.55)*detail;
        d.grain=clamp((dot(slope,float2(-.52,.73))+.19*(mask.r-.51))*detail,-.43,.43);
        if(family==0)d.grain=clamp(d.grain*1.18-.51*d.rough,-.23,.23);
    }
    return d;
}

float R14Weave(float2 uv){
    float2 thread=float2(uv.x+uv.y,uv.y-uv.x)*233;
    float visible=1-smoothstep(.30,.97,length(fwidth(thread)));
    float2 groove=cos(6.283185*thread);
    float warp=step(.5,frac((floor(thread.x)-floor(thread.y))*.25));
    return visible*lerp(groove.x,groove.y,warp);
}
float3 R14Soft(float3 base,float3 n,float3 v,float nap,float3 light){
    float nv=saturate(abs(dot(n,v)));
    float rim=(1-nv)*(1-nv);
    float window=saturate(n.y*.58+.33+.18*dot(GetMainLight().direction,n));
    // NEW R14.46. Broad leather shoulder with a smaller, feathered
    // return from the window. The softer cloth keeps its grazing nap.
    float elevation=reflect(-v,n).y;
    float sky=saturate(.5+.5*elevation);
    float band=saturate(1-abs(elevation-.38)*1.68);
    float sheen=(.008+.025*nap)*rim*(.19+.81*window);
    // Broad sky reflection across the roll of padded leather, softer on cloth.
    float roll=(1-.86*nap)*(.003+.010*rim)*sky*sky;
    roll+=band*band*(.0041+.0087*rim)*window*(1-.94*nap);
    return base+float3(.86,.92,1)*(sheen+roll)*light;
}
#endif
