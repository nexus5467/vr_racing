#ifndef VR_RACING_166_SCAR
#define VR_RACING_166_SCAR
// Six body-attached projector frames shared by the race. No extra decals,
// camera or texture. _R166Origin.w is the car id, or -1 for the player.
float _R166Count;
float4 _R166Rail[6],_R166Face[6],_R166Origin[6];
float3 R166Score(float3 rgb,float3 pos,float3 norm,float tag){
    float3 viewDelta=pos-GetCameraPositionWS();
    float3 wx=ddx(pos),wy=ddy(pos);
    [branch] if(_R166Count>0&&dot(viewDelta,viewDelta)<=900.0){
    float3 normal=norm*rsqrt(max(1e-6,dot(norm,norm)));
    [loop] for(int m=0;m<min(6,(int)_R166Count);m++){
        float4 rail=_R166Rail[m];
        float3 d=pos-_R166Origin[m].xyz;
        if(_R166Origin[m].w!=tag||dot(d,d)>1.56)continue;
        float3 axis=_R166Face[m].xyz;
        float depth=dot(d,axis);
        float facing=dot(axis,normal);
        if(abs(depth)>.53||abs(facing)<.42)continue;
        float t=dot(d,rail.xyz)/max(.1,abs(rail.w));
        float3 up=cross(axis,rail.xyz);
        float h=dot(d,up)*9.2;
        float fwidthM=min(.13,4.6*(abs(dot(wx,up))+abs(dot(wy,up))));
        float grain=sin(t*126+h*89)*.015+sin(t*28+2*h)*.021;
        float edge=h+grain+.05*t;
        float wear=saturate(2*abs(facing)-.74)*saturate((.53-abs(depth))*5)*_R166Face[m].w;
        float groove=0;
        // Uneven chips along the contact path. Each gouge forks and
        // terminates independently, with a fine dark rub around exposed metal.
        [unroll] for(int k=0;k<4;k++){
            float centre=k==0?.02:k==1?-.165:k==2?.37:-.62;
            float offset=k==0?-.09:k==1?.18:k==2?-.30:.27;
            float span=k==0?.91:k==1?.73:k==2?.58:.39;
            float fade=saturate((span-abs(t-offset))*6.7);
            float width=(k==0?.095:k==1?.039:k==2?.053:.062)*fade;
            float dy=abs(edge-centre+t*(k*.049-.062)+.055*sin(t*6+k*2));
            groove=max(groove,fade*(1-smoothstep(max(0,width-fwidthM),width+fwidthM+.014,dy))*saturate(.53+width*6));
        }
        float band=saturate(1-abs(edge+.03)*1.75)*saturate((.84-abs(t)) * 4.4);
        float grit=sin(t*67+floor(h*61)*1.843)*.5+.5;
        float chip=saturate((grit+.23)*groove+.12*grit*band);
        float visibility=saturate((900-dot(viewDelta,viewDelta))/600);
        // Signed rail width separates a permanent crease from a light rub.
        // Narrow pinching and a broad occluded flank read on sparse LODs too.
        if(rail.w<0){
            float y=.43*(h-.14*t+.17*t*t);
            float bowl=saturate(1-.84*t*t-y*y);
            float pressure=wear*visibility*bowl*bowl;
            float fold=.37*y+.17*t*t-.06*t;
            float lip=saturate(1-abs(fold-.104)*16);
            float valley=saturate(1-abs(fold+.11)*5);
            rgb*=1-pressure*(.25+.30*valley);
            rgb+=pressure*lip*lip*(.29*rgb+float3(.026,.034,.047));
        }
        float3 cut=lerp(rgb*.29,float3(.33,.304,.275),chip);
        rgb=lerp(rgb,cut,wear*visibility*saturate(.61*band+.96*groove));
    }
    }
    return rgb;
}
float3 R166Scuff(float3 rgb,float3 p,float3 n,float id){return R166Score(rgb,p,n,id);}
#endif
