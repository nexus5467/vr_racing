#ifndef R160_LIGHT_INCLUDED
#define R160_LIGHT_INCLUDED
#include "R159RoadLight.hlsl"
#ifndef R160_QUALITY_DEFINED
#define R160_QUALITY_DEFINED
float _R160Quality;
#endif

// Local vehicle coordinates, independent of the rendering camera. Receiver
// normals may be two-sided, notably on the inner wall of the glass canopy.
float3 R160Receiver(float3 color,float3 ws,float3 normalWS,float3 albedo){
    if(_R159Response.w<.5 || _R159Beam.z+_R159Beam.w+_R159Response.z<.001)return color;
    float3 p=mul(_R159Frame,float4(ws,1)).xyz;
    float x=abs(p.x),d=p.z-_R159Aim.y,r=_R159Aim.z-p.z;
    float y=p.y-_R159Aim.w;
    if(x>22 || d>94 || r>8 || abs(y)>8)return color;
    float3 n=mul((float3x3)_R159Frame,normalWS);
    float3 base=clamp(albedo,.018,.62);
    float gain=.90+.21*_R159Response.x;
    UNITY_BRANCH if(d>.025 && _R159Beam.z>.001){
        if(x>1.8+.58*d || y>1.95+.118*d)return color;
        float3 source=float3(clamp(p.x,-_R159Aim.x,_R159Aim.x)-p.x,-y,-d);
        float incidence=abs(dot(n,source))*rsqrt(max(.03,dot(source,source)));
        float receiver=.22+.78*saturate(incidence);
        float side=saturate(p.x/(1+.18*d));
        float lower=smoothstep(-2.3-.065*d,-.7-.065*d,y);
        float cut=1-smoothstep(-.16,.58,y+(.008-.012*side)*d);
        float halo=1-smoothstep(.07+.009*d,1.45+.047*d,y);
        float wide=R159Pair(x,_R159Aim.x+.085*d,.93+.47*d);
        float narrow=R159Pair(x,_R159Aim.x+.036*d,.89+.235*d);
        float dip=(.72*cut+.28*halo)*wide*(1-smoothstep(23,47,d))/(1+.00147*d*d);
        float beam=(1-smoothstep(.28+.021*d,1.89+.09*d,y))*(1-smoothstep(50,94,d))/(1+.00046*d*d);
        float main=beam*(.78*narrow+.4*wide);
        float pool=(_R159Beam.x+.69*_R159Beam.y)*dip+_R159Beam.y*main;
        float returnLight=pool*lower*receiver*smoothstep(.025,.73,d)*gain;
        float3 response=.090+base*.76;
        if(_R160Quality>.5){
            // Denser microfacets on pale, high incidence reflectors.
            float retro=incidence*incidence;
            response+=retro*retro*(.047+base*.13);
            if(_R160Quality>1.5)response+=.024*halo*wide*(1-receiver);
        }
        color+=returnLight*response*float3(.907,.981,1.08);
    }else if(r>.025){
        float side=R159Pair(x,_R159Aim.x,.76+.72*r);
        float height=1-smoothstep(.29+.05*r,1.14+.17*r,abs(y-.09));
        float e=height*side*gain*smoothstep(.025,.51,r)*(1-smoothstep(3,8,r))/(1+.32*r*r);
        color+=e*(.096+.69*base)*(float3(1,.021,.008)*(.24*_R159Beam.z+1.47*_R159Beam.w)+
                float3(.47,.54,.63)*_R159Response.z);
    }
    return color;
}
#endif
