#ifndef R159_ROAD_LIGHT
#define R159_ROAD_LIGHT
float4x4 _R159Frame;
float4 _R160Car; // nearest visible opponent in vehicle coordinates
float4 _R159Beam;       // low, high, running lights, brake
float4 _R159Response;   // enclosed, adapted, reverse, live
float4 _R159Aim;        // half spacing, projector z, taillight z, projector y

// Two overlapping, soft-edged reflector patterns. Squared weights keep
// grazing transitions stable without a projected texture or a shadow pass.
float R159Pair(float x,float centre,float radius){
    float2 d=(x+float2(centre,-centre))/radius;
    float2 lobe=saturate(1-d*d);
    lobe*=lobe;
    return max(lobe.x,lobe.y)+.24*min(lobe.x,lobe.y);
}
float3 R159Pavement(float3 color,float3 ws,float3 normalWS,float3 albedo,float wet){
    if(_R159Response.w<.5)return color;
    float3 p=mul(_R159Frame,float4(ws,1)).xyz;
    float d=p.z-_R159Aim.y;
    float r=_R159Aim.z-p.z;
    float x=abs(p.x);
    float h=p.y-_R159Aim.w;
    if(x>21 || d>95 || r>8 || abs(h)>8)return color;
    float nearCar=1-smoothstep(25,69,max(abs(p.z),x*3));
    color*=1+nearCar*(-.19*_R159Response.x+.14*_R159Response.y);
    float3 paint=min(.28,albedo);
    float3 n=mul((float3x3)_R159Frame,normalWS);
    float floorWeight=smoothstep(.20,.67,n.y);
    float bounce=.93+.33*_R159Response.x+.12*_R159Response.y;
    UNITY_BRANCH if(d>0 && _R159Beam.z>.001){
        // Horizontal main cutoff with a slight rise toward the right verge.
        float shoulder=saturate(p.x/(.9+.14*d));
        float lower= smoothstep(-3.1,-.87,h+.077*d);
        float low=1-smoothstep(-.43,.36,h+(.009-.007*shoulder)*d);
        // A little diffuse return on rising pavement past the cut-off.
        low=max(low,.29*saturate(n.y)*(1-smoothstep(.14,1.05,h)));
        float high=1-smoothstep(-.22,.88,h-.036*d);
        float wide=R159Pair(x,_R159Aim.x+.043*d,.69+.302*d);
        float core=R159Pair(x,_R159Aim.x+.005*d,.61+.126*d);
        float dipped=wide*low*(1-smoothstep(17,44,d))/(1+.0017*d*d);
        float main=core*high*(1-smoothstep(47,94,d))/(1+.00052*d*d);
        float pool=dipped*(_R159Beam.x+.78*_R159Beam.y)+main*_R159Beam.y*1.26;
        float face=saturate(.29+.76*n.y-.62*n.z);
        float energy=floorWeight*pool*face*lower*smoothstep(.14,2.65,d)*bounce;
        // Concentrate throw beyond the hood. Keep the near field and
        // reflective markings under control when high beams overlap.
        float throwGain=smoothstep(4,15,d)*(1-smoothstep(33,62,d));
        energy*=1+throwGain*(.76*_R159Beam.x+.29*_R159Beam.y);
        UNITY_BRANCH if(_R160Car.w>.5 && p.z>_R160Car.y-2.2){
            float spread=max(0,p.z-_R160Car.y);
            float ratio=saturate((_R160Car.y-_R159Aim.y)/max(.2,d));
            float abeam=abs(p.x*ratio-_R160Car.x);
            float softness=.09+.47*(1-ratio);
            float mask=1-smoothstep(_R160Car.z-softness,_R160Car.z+softness,abeam);
            float behind=smoothstep(-2.2,-1.63,p.z-_R160Car.y)*(1-smoothstep(4,29,spread));
            energy*=1-.91*mask*behind;
        }
        float sheen=wet*core*saturate(n.y);
        color+=float3(.91,.979,1.07)*(.043+1.24*paint+.021*sheen)*energy;
    }else if(r>-.38){
        float t=max(0,r);
        float shape=R159Pair(x,_R159Aim.x,.48+.36*t);
        float fall=shape*smoothstep(-.38,.37,r)*(1-smoothstep(1,7.6,t))/(1+.28*t*t);
        float vertical=smoothstep(-2,-.92,h)*(1-smoothstep(-.02,.8,h));
        float face=saturate(.27+.76*n.y+.56*n.z);
        float red=.31*_R159Beam.z+1.54*_R159Beam.w;
        float3 radiance=red*float3(1,.025,.009)+_R159Response.z*float3(.45,.50,.56);
        color+=radiance*(.054+paint*.82)*fall*floorWeight*face*vertical*bounce*(1+.28*wet);
    }
    return color;
}
#endif
