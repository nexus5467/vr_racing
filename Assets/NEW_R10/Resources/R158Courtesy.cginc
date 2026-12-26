#ifndef R158_COURTESY_INCLUDED
#define R158_COURTESY_INCLUDED
// Shared with the stone floor. The marker moves with the actual leaf. The sill
// centre and footwell stay in the closed chassis coordinate frame.
float4 _R158Guest, _R158Foot, _R158Sill, _R158Seat, _R158Marker;
half3 R158Interior(float3 p,float3 n,half3 dye,half metal,float side){
    float3 foot=p-_R158Foot.xyz;
    float3 seat=p-_R158Seat.xyz;
    float2 axis=localAxes(p.xz-_R158Sill.xz,side);
    float3 sill=float3(axis.x,p.y-_R158Sill.y,axis.y);
    float3 box=foot*float3(3.48,3.2,2.61);
    float3 cushion=seat*float3(2.18,2.32,1.92);
    // Screen the footwell source at knee height. A wider reading light falls
    // across the cushion, then the leather at the base of the instrument panel.
    half pedals=exp2(-dot(box,box))*_R158Foot.w*(1-smoothstep(.21,.42,foot.y));
    half reading=exp2(-dot(cushion,cushion))*_R158Seat.w;
    half up=saturate(.54+.46*n.y);
    half3 reflectance=(.018+min(dye,.28)*.76)*(1-.42*metal);
    half3 add=reflectance*(half3(1,.62,.32)*pedals*(1.24+1.46*up)
        +half3(1,.774,.535)*reading*(.67+.98*up));
    [branch] if(_R158Guest.w>.0005){
        float reach=max(0,abs(sill.z)-_R158Marker.w*.42);
        float3 base=float3(sill.xy,reach)*float3(4.65,5.2,3.6);
        half wash=exp2(-dot(base,base));
        // Keep a softly illuminated reveal around the fixed strike and seals.
        half jamb=exp2(-sill.x*sill.x*22-abs(sill.y-.19)*3.05-sill.z*sill.z*1.9);
        add+=(half3(.026,.043,.052)*wash+reflectance*jamb*half3(.67,.59,.46))*_R158Sill.w;
        // The physical brushed scuff insert is 48 mm wide. A small frosted
        // centre strip stays inside its top face, with a rounded end at each end.
        float2 uv=float2(sill.x,max(abs(sill.z)-_R158Marker.w*.43,0));
        float d2=dot(uv,uv);
        half slit=(1-smoothstep(.000028,.000104,d2))*(1-smoothstep(.0015,.0042,abs(sill.y)));
        add+=half3(.27,.525,.58)*slit*_R158Sill.w*saturate(n.y*1.6);
        // Light the existing marker and its surroundings in world space.
        float3 marker=p-_R158Marker.xyz;
        float m2=dot(marker,marker);
        half red=(1-smoothstep(.042,.099,length(marker)))*smoothstep(.11,.37,dye.r-dye.g);
        add+=_R158Guest.w*(half3(.42,.043,.007)*red+half3(.041,.007,.002)*exp2(-m2*65));
        // Under-armrest bounce along the swinging leaf, fading into the jamb.
        float3 corridor=p-lerp(_R158Foot.xyz,_R158Marker.xyz,.61);
        add+=reflectance*half3(.36,.50,.65)*exp2(-dot(corridor,corridor)*4.5)*_R158Guest.w;
    }
    return add/(1+.40*max(max(add.x,add.y),add.z));
}
#endif
