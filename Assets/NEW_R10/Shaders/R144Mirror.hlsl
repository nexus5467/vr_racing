#ifndef VR_R144_MIRROR_INCLUDED
#define VR_R144_MIRROR_INCLUDED
// One shared, linear rear camera sample per pixel. The road has already
// received the main lighting, so only tint the glass and its cut edge.
float4 _R144Sky;
float4 _R144Bounce;
TEXTURE2D(_View);SAMPLER(sampler_View);

half4 R144Mirror(float2 uv,float border,float side,float live){
    half3 rear=SAMPLE_TEXTURE2D(_View,sampler_View,saturate(uv)).rgb;
    float tunnel=saturate(_R144Sky.w);
    float sky=saturate(_R144Bounce.w);
    float3 tint=lerp(float3(.907,.926,.939),float3(.79,.858,.89),side);
    // Preserve road contrast and roll off the brightest parts of the sky.
    float peak=max(rear.r,max(rear.g,rear.b));
    float exposure=(1+.11*tunnel+.046*(1-sky))/(1+.34*max(0,peak-.65));
    float3 color=rear*tint*exposure;
    float3 wash=float3(.003,.005,.007)*(.45+.55*sky)+.062*_R144Bounce.rgb;
    color+=wash*(.35+.85*uv.y);
    float aa=clamp(.54*fwidth(border),.002,.085);
    float gasket=1-smoothstep(.011-aa,.043+aa,border);
    float bevel=1-smoothstep(.0,.024+aa,abs(border-.052));
    float3 edgeLight=float3(.033,.044,.049)*(.34+.66*sky)*saturate(.42+uv.y);
    color=lerp(color+bevel*edgeLight,float3(.008,.012,.016)+.29*wash,.86*gasket);
    float3 off=float3(.014,.023,.038)*(1-.46*gasket);
    return half4(lerp(off,color,live),1);
}
#endif
