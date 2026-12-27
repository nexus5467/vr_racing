Shader "VRRacing/NewR10/Cluster"{
 Properties{_R179Signals("Bank, gas, brake, handbrake",Vector)=(0,0,0,0)
 _Data("Speed / rev fraction / gear",Vector)=(0,0,0,0)
 _Shift("Wheel strip",Vector)=(0,0,0,0)}
 SubShader{
  Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Geometry+40"}
  Pass{
   Cull Off ZWrite On
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex R10Vert
   #pragma fragment frag
   #pragma multi_compile_instancing
   #include "../Shaders/Light.hlsl"
   #include "R178Cabin.cginc"
   CBUFFER_START(UnityPerMaterial)
    float4 _Data,_Shift,_R179Signals;
   CBUFFER_END
   float _R148Unlit;
   float4 _R144Source;
   float lineSeg(float2 p,float2 a,float2 b){
    float2 d=b-a;
    return length(p-a-saturate(dot(p-a,d)/dot(d,d))*d);
   }
   float digit(float2 p,int val,float2 fw){
    int mask=val==0?63:val==1?6:val==2?91:val==3?79:val==4?102:val==5?109:val==6?125:val==7?7:val==8?127:111;
    float d=1;
    if(mask&1)d=min(d,lineSeg(p,float2(.21,.92),float2(.79,.92)));
    if(mask&2)d=min(d,lineSeg(p,float2(.84,.55),float2(.84,.86)));
    if(mask&4)d=min(d,lineSeg(p,float2(.84,.14),float2(.84,.44)));
    if(mask&8)d=min(d,lineSeg(p,float2(.21,.08),float2(.79,.08)));
    if(mask&16)d=min(d,lineSeg(p,float2(.16,.14),float2(.16,.44)));
    if(mask&32)d=min(d,lineSeg(p,float2(.16,.55),float2(.16,.86)));
    if(mask&64)d=min(d,lineSeg(p,float2(.21,.50),float2(.79,.50)));
    return R180Glyph(d,fw);
   }
   float gearGlyph(float2 p,int gear){
    float2 fw=fwidth(p);
    if(gear>0)return digit(p,gear,fw);
    float d=lineSeg(p,float2(.18,.1),float2(.18,.9));
    if(gear==0){
     d=min(d,lineSeg(p,float2(.82,.1),float2(.82,.9)));
     d=min(d,lineSeg(p,float2(.18,.9),float2(.82,.1)));
    }else{
     d=min(d,lineSeg(p,float2(.18,.9),float2(.81,.9)));
     d=min(d,lineSeg(p,float2(.81,.9),float2(.81,.52)));
     d=min(d,lineSeg(p,float2(.18,.52),float2(.81,.52)));
     d=min(d,lineSeg(p,float2(.31,.52),float2(.85,.1)));
    }
    return R180Glyph(d,fw);
   }
   float speedUnit(float2 uv){
    float2 p=(uv-float2(.264,.116))*float2(16.5,7.8);
    float2 fw=fwidth(p);
    int letter=(int)floor(p.x);
    if(letter<0||letter>3||p.y<0||p.y>1)return 0;
    p.x=frac(p.x);
    float2 bl=float2(.19,.13),tl=float2(.19,.87),br=float2(.81,.13),tr=float2(.81,.87);
    float d=1;
    if(letter==0){
     d=min(lineSeg(p,bl,tl),lineSeg(p,float2(.19,.48),tr));
     d=min(d,lineSeg(p,float2(.35,.58),br));
    }else if(letter==1){
     d=min(lineSeg(p,bl,tl),lineSeg(p,br,tr));
     d=min(d,lineSeg(p,tl,float2(.5,.46)));
     d=min(d,lineSeg(p,float2(.5,.46),tr));
    }else if(letter==2){
     d=lineSeg(p,bl,tr);
    }else{
     d=min(lineSeg(p,bl,tl),lineSeg(p,br,tr));
     d=min(d,lineSeg(p,float2(.19,.5),float2(.81,.5)));
    }
    return R180Stroke(d,.131,clamp(max(.67*fw.x,fw.y),.075,.32));
   }
   half4 speedFace(float2 uv){
    float2 edge=abs((uv-.5)*float2(2.30,1))-float2(1.035,.377);
    float bezel=length(max(edge,0))+min(max(edge.x,edge.y),0)-.075;
    float glass=1-smoothstep(-.039,-.013,bezel);
    float3 housing=lerp(float3(.018,.021,.023),float3(.047,.052,.056),uv.y);
    float3 background=lerp(housing,float3(.006,.009,.012)+.009*uv.y*uv.y,glass);

    int value=(int)clamp(round(_Data.x),0,999);
    int columns=value>=100?3:value>=10?2:1;
    float2 p=float2((uv.x-.075)/.204-(3-columns)*.5,(uv.y-.267)/.596);
    float2 fw=fwidth(p);
    int place=(int)floor(p.x);
    float numeral=0;
    if(place>=0&&place<columns){
     int remaining=columns-1-place;
     int divisor=remaining==2?100:remaining==1?10:1;
     numeral=digit(float2(frac(p.x),p.y),((uint)value/(uint)divisor)%10u,fw);
    }
    float unitInk=speedUnit(uv);
    float split=(1-smoothstep(.004,.012,abs(uv.x-.717)))
     *smoothstep(.16,.23,uv.y)*(1-smoothstep(.77,.84,uv.y));
    float gear=gearGlyph((uv-float2(.759,.305))/float2(.158,.445),(int)_Data.z);
    float3 colour=lerp(background,float3(.77,.88,.94),numeral);
    colour=lerp(colour,float3(.28,.38,.43),unitInk);
    colour=lerp(colour,float3(.073,.095,.109),split);
    // 812. The gear aperture has a rev crown and separate pedal witnesses.
    float2 q=(uv-float2(.84,.828))/float2(.179,.075);
    float cell=saturate(q.x+.5)*5;
    float lens=1-smoothstep(.26,.50,length(float2(frac(cell)-.5,q.y)));
    float lit=smoothstep(.03,.15,5*_R179Signals.x-floor(cell));
    colour=lerp(colour,(cell<4?float3(1,.43,.06):float3(.29,.81,1))*(.068+.83*lit),
       lens*step(abs(q.x),.5));
    float2 feet=(uv-float2(.755,.15))/float2(.171,.10);
    float foot=feet.y>.5?_R179Signals.y:_R179Signals.z;
    float band=step(0,feet.x)*step(feet.x,1)*step(0,feet.y)*step(feet.y,1)*
        (1-smoothstep(.13,.24,abs(frac(feet.y*2)-.5)));
    colour=lerp(colour,(feet.y>.5?float3(.22,.86,.66):float3(.98,.11,.04))*
        (.09+.79*smoothstep(-.02,.02,foot-feet.x)),band);
    // Graduated repeater above the speed, showing calibrated needle travel.
    float u=(uv.x-.105)/.555;
    float du=max(.0005,fwidth(u));
    float stepMark=R180Scale(u*10,du*10,.22);
    float top=R180Stroke(abs(uv.y-.887),.015,fwidth(uv.y));
    float arc=top*stepMark*step(0,u)*step(u,1);
    float power=1-smoothstep(_Data.y-du,_Data.y+du,u);
    colour=lerp(colour,lerp(float3(.135,.152,.164),float3(.88,.438,.087),power),arc);
    float3 accent=lerp(float3(.98,.46,.12),float3(1,.14,.05),smoothstep(.86,1,_R179Signals.x));
    return half4(lerp(colour,accent,gear),1);
   }
   half4 frag(R10Data i):SV_Target{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    if(_Shift.x>.5){
     float x=saturate((i.local.x-_Shift.y)*_Shift.z);
     float f=saturate(_Data.y);
     float3 on=x>.75?float3(.22,.78,1):float3(.99,.09,.008);
     float3 offColour=float3(.015,.019,.026);
     return half4(lerp(f>0&&x<=f?R180Light(on,R180Dark(_R144Source.w)):offColour,offColour,_R148Unlit),1);
    }
    float2 uv=i.uv;
    if(uv.x<1.1){
     float2 p=(uv-.5)*2;
     float t=3.93-_Data.y*4.76;
     float2 a=float2(cos(t),sin(t));
     float along=dot(p,a);
     float d=lineSeg(p,-.17*a,.856*a);
     float r=length(p);
     float width=lerp(.046,.019,saturate(along*1.17));
     float px=clamp(length(fwidth(p))*.71,.005,.093);
     width=max(width,px*.48);
     clip(max(width-d,.115-r));
     float3 hand=lerp(float3(1,.155,.026),float3(1,.65,.31),1-smoothstep(.002,.010,d));
     float3 hub=lerp(.038.xxx,.29.xxx,saturate(.36+4*p.y));
     hub*=1-.8*smoothstep(.081,.099,r);
     return half4(lerp(R180Light(r<.115?hub:hand,R180Dark(_R144Source.w)),float3(.018,.008,.005),_R148Unlit),1);
    }
    if(uv.x<3.1){
     float3 display=speedFace(uv-float2(2,0)).rgb;
     return half4(R178Lens(lerp(display,float3(.006,.009,.012),_R148Unlit),uv-float2(2,0),i.ws,i.n,false,_R144Source.w,1-_R148Unlit),1);
    }
    float3 casing=float3(.022,.024,.026)*(.78+.28*saturate(i.n.y));
    return half4(casing,1);
   }
   ENDHLSL
  }
 }
}
