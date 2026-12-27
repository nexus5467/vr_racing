#ifndef VR_R144_MIRROR_INCLUDED
#define VR_R144_MIRROR_INCLUDED
float4 _R144Sky;
float4 _R144Bounce;
TEXTURE2D(_View);SAMPLER(sampler_View);

// One common rear camera. The per-eye direction change is relative to
// the seated view used at calibration. It only adjusts the visible crop.
float2 R156Shift(float3 p,float3 eye,float3 rest,float side){
    float3 a=SafeNormalize(eye-p),b=SafeNormalize(rest-p);
    float2 delta=float2(a.x-b.x,b.y-a.y);
    float2 bend=delta*lerp(float2(.39,.88),float2(.33,.67),side);
    return clamp(bend,float2(-.067,-.106),float2(.067,.106));
}
half4 R144Mirror(float2 uv,float border,float side,float live,float2 shift,float3 ws,float3 normal){
    float aa=clamp(.62*fwidth(border),.001,.074);
    float gasket=1-smoothstep(.009-aa,.035+aa,border);
    float bevel=1-smoothstep(.001,.021+aa,abs(border-.045));
    float3 eye=GetWorldSpaceNormalizeViewDir(ws);
    float3 ray=reflect(-eye,SafeNormalize(normal));
    float3 image;
    [branch] if(live>.5){
        float2 center=float2(side>.5?(uv.x>.5?.75:.25):.5,side>.5?.54:.57);
        // Preserve the existing mirror convention. Convex outer lenses give
        // the neighbouring lane more coverage towards their perimeter.
        float fall=1-saturate(border);
        float2 q=uv+(uv-center)*(side*.047*fall*fall);
        q+=shift*saturate(min(q,1-q)*float2(14,8));
        q=clamp(q,.002,.998);
        float3 rear=SAMPLE_TEXTURE2D(_View,sampler_View,q).rgb;
        // Highlight bleed stays in lens space. Use the rear texture only,
        // never the scene colour of the front-facing camera.
        [branch] if(_R171Night.x>.001){
            float2 spread=float2(.0028,.0014);
            float3 h0=SAMPLE_TEXTURE2D_LOD(_View,sampler_View,q+spread,0).rgb;
            float3 h1=SAMPLE_TEXTURE2D_LOD(_View,sampler_View,q-spread,0).rgb;
            rear+=max(0,(h0+h1)*.5-.31)*(_R171Night.x*.22);
        }
        float top=max(rear.r,max(rear.g,rear.b));
        float low=saturate(_R144Sky.w);
        float gain=(1.025+.085*low+.028*(1-saturate(_R144Bounce.w)))/(1+.43*max(0,top-.63));
        image=rear*gain;
        // Keep road markings in dark scenes without bleaching bright lights.
        image+=.045*low*sqrt(saturate(rear))*(1-saturate(rear*2));
    }else{
        image=R10Env(ray,1.33)+_R144Sky.rgb*(.032+.117*saturate(ray.y));
    }
    float3 tint=lerp(float3(.958,.968,.956),float3(.849,.925,.958),side);
    float ambient=saturate(_R144Bounce.w);
    float3 coat=float3(.003,.005,.007)*(.48+.52*ambient)+.038*_R144Bounce.rgb;
    float3 c=image*tint+coat*(.51+.49*saturate(uv.y));
    float3 steel=float3(.064,.088,.103)*(.24+.76*ambient);
    float rim=1-smoothstep(.002,.044+aa,abs(border-.083));
    c=c*(1-.092*rim)+steel*bevel*(.55+.45*saturate(ray.y+.4));
    return half4(lerp(c,float3(.006,.009,.013)+.28*coat,.97*gasket),1);
}
#endif
