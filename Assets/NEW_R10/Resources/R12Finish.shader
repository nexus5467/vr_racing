Shader "VRRacing/R12/CabinFinish"
{
 Properties{
  _Accent("Lacquer",Color)=(.8,.23,.14,1)
  _Trim("Dyed hide",Color)=(.25,.18,.16,1)
 }
 SubShader{
  Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry-20" "DisableBatching"="True"}
  Pass{
   Cull Back ZWrite On
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex R159Vert
   #pragma fragment frag
   #pragma multi_compile_instancing
   #include "../Shaders/Light.hlsl"
   #include "R178Cabin.cginc"
   #include "../Shaders/R13Light.hlsl"
   #include "../Shaders/R14Surface.hlsl"
   #include "R176Hide.cginc"
   TEXTURE2D(_R12Grain);SAMPLER(sampler_R12Grain);
   CBUFFER_START(UnityPerMaterial)
   float4 _Accent,_Trim;
   float4 _R13Pivots[15];
   float4 _R13Inputs,_R13Motion,_R13Selector;
   CBUFFER_END
   float _R148Unlit;
   #include "../Shaders/R13Motion.hlsl"
   #include "R159Stitch.cginc"
   R10Data R159Vert(R10Vertex v,uint vertexID:SV_VertexID){
    int model=(int)round(_R13Selector.x);
    int channel=(int)floor(v.uv.y);
    float3 rest=v.p.xyz;
    // CAB3 vertices 288..549 are the fixed cowl slab, rim, return and
    // accent line on both short-paddle cars. R12Coach keeps source order.
    // Recess only the driver's end. Neither blade nor its axle is offset.
    if((model==10 || model==4) && channel==0 && v.uv.x<32 &&
       vertexID>=288u && vertexID<550u){
     float slope=model==10?.068:.031;
     v.p.z+=((model==10?.560:.502)-rest.x)*slope;
     v.normal.x+=slope*v.normal.z;
    }
    // The 93 and 134 mm shafts are long unsegmented cylinders. Both
    // end rings must follow one rigid transform around their actual pin.
    if(channel==3 && (model==6 || model==7 || model==12)){
     float3 pivot=_R13Pivots[3].xyz;
     float3 q=rest-pivot;
     float2 travel=_R13Motion.xy*_R13Selector.yz;
     float r2=dot(travel,travel);
     float invLen=rsqrt(max(1.e-12,r2));
     float3 axis=float3(travel.y,0,-travel.x)*invLen;
     float angle=r2*invLen*(model==6?8.45:5.64);
     // Only the bellows and their two piped seams flex. The upper
     // socket and cuff seat on the shaft, the bottom bead stays fixed.
     bool flexible=v.uv.x==13 || v.uv.x==25;
     float weight=flexible?smoothstep(.0062,.0496,q.y):1;
     v.p.xyz=pivot+lerp(q,R13Rotate(q,axis,angle),weight);
     v.normal=lerp(v.normal,R13Rotate(v.normal,axis,angle),weight);
     R10Data hinged=R10Vert(v);
     hinged.local=rest;
     return hinged;
    }
    R10Data o=R13Vert(v);
    o.local=rest;
    return o;
   }
   half4 frag(R10Data i):SV_Target{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    float3 view=normalize(GetCameraPositionWS()-i.ws);
    float3 n=normalize(i.n);
    float2 uv=(i.local.xy+i.local.z*float2(.763,-.583));
    float4 micro=SAMPLE_TEXTURE2D(_R12Grain,sampler_R12Grain,uv*4.5)-.5;
    float4 wide=SAMPLE_TEXTURE2D(_R12Grain,sampler_R12Grain,uv*float2(1.53,3.7))-.5;
    float2 holes=uv*208;
    float fade=1-smoothstep(.39,1.04,length(fwidth(holes)));
    float st=(i.local.x+.62*i.local.y+i.local.z)*158;
    float seam=lerp(.71,smoothstep(.12,.24,abs(frac(st)-.5)),1-smoothstep(.2,.85,fwidth(st)));
    int k=(int)round(i.uv.x);
    bool wheel=k>=32;
    if(wheel)k-=32;
    float3 base=_Trim.rgb*(.72+.23*micro.r);
    float rough=.54-.18*micro.r;
    float metal=0;
    float3 emission=0;
    if(k==1||k==13){base=float3(.018,.021,.026)*(1+.31*micro.r);rough=k==1?.52:.72;}
    if(k==2){base=_Accent.rgb*.70;rough=.32;}
    if(k==3||k==4||k==18){
       base=(k==3?float3(.42,.46,.5):k==4?float3(.082,.095,.111):float3(.59,.36,.146))*(1+.18*micro.g);
       metal=1;rough=(k==4?.405:.285)+.10*micro.g;
    }
    if(k==5){base=float3(.004,.005,.008);rough=.87;}
    if(k==6){base=_Trim.rgb*(1.4+.25*micro.r);rough=.45;}
    if(k==7){base=lerp(_Accent.rgb,.45.xxx,.22)*(.1+.72*seam);rough=.76;}
    if(k==8){base=float3(.022,.027,.036)*(1+.67*micro.a);rough=.27+.14*micro.a;}
    if(k==9||k==10||k==11){
     float3 ink=k==9?float3(.75,.88,1):k==10?float3(.97,.037,.009):float3(.06,.44,1);
     emission=ink*(k==9?.62:.34);base=ink*.30;
    }
    if(k==12){base=lerp(float3(.134,.049,.012),_Trim.rgb,.32)*(1+.95*wide.b);rough=.30+.06*wide.b;}
    if(k==14){base=float3(.54,.57,.61);rough=.44;}
    if(k==15||k==16){
     float hole=1-smoothstep(.20,.29,length(frac(holes)-.5));
     base=(k==15?_Trim.rgb:float3(.05,.059,.066))*(.81+.26*micro.r)*(1-.78*lerp(.19,hole,fade));
     rough=.58;
    }
    if(k==17){base=float3(.009,.018,.026);rough=.20;}
    if(k==19){base=float3(.019,.021,.026)*(1+.42*micro.a);rough=.84;}
    // CAB3 20..26 are reserved for moving contacts. Use the same filtered
    // maps as the rest of the cabin. Thread is physical twisted geometry.
    if(k>=20){
     if(k==20){
      base=lerp(_Accent.rgb,.54.xxx,.19)*(.68+.24*micro.a);
      rough=.66;
     }
     if(k==21||k==24){
      metal=1;
      base=(k==21?float3(.54,.59,.64):float3(.119,.139,.159))*(1+.21*micro.g);
      rough=(k==21?.292:.39)+.08*micro.g;
     }
     if(k==22){base=float3(.014,.016,.019)*(1+.46*micro.r);rough=.76;}
     if(k==23){
      float2 grid=uv*246;
      float spread=min(.55,length(fwidth(grid))*.37);
      grid.x+=.5*step(.5,frac(grid.y*.5));
      float pit=1-smoothstep(.09-spread,.19+spread,length(frac(grid)-.5));
      pit=lerp(.068,pit,1-smoothstep(.106,.48,spread));
      base=lerp(_Trim.rgb,float3(.03,.029,.032),.42)*(.90+.36*micro.r)*(1-.49*pit);
      rough=.54+.11*micro.r+.11*pit;
     }
     if(k==25){base=float3(.011,.012,.015)*(1+.22*micro.r);rough=.58;}
     if(k==26){base=float3(.78,.81,.84);rough=.38;}
    }
    float ao=frac(i.uv.y);
    int response=(int)floor(i.uv.y);
    float active=0;
    if(response>=11&&response<=13)active=step(abs((response-12)-_R13Motion.w),.2);
    if(response==9||response==10)active=_R13Inputs.y;
    // The wrapped grip and steel shaft do not emit light.
    // Preserve an amber acknowledgement on the existing accent insert.
    if(response==4 && k==2)active=.42*_R13Inputs.z;
    float nearMetal=1-smoothstep(.002,.011,abs(i.local.x));
    float wear=saturate((.65*wide.r+.40)*(.51+.49*nearMetal));
    if(k==1||k==15||k==13)rough-=wear*.131;
    float3 tileN=normalize(n+.052*(micro.r*float3(.33,-.12,1)+micro.a*float3(1,.24,-.13))*(1-metal));
    n=tileN;
    float nap=0;
    if(wheel){
     int id=(int)round(_R13Selector.x);
     bool sport=id==4||id==7||id==10||id==12||id==15;
     bool classic=id==1||id==9;
     float2 p=i.local.xy;
     float thumb=smoothstep(.105,.15,abs(p.x))*(1-smoothstep(.089,.117,abs(p.y)));
     if(k==1){
      // Use depth to wrap the grain around the visible inner shoulders.
      float2 pattern=(p+float2(.52,-.31)*i.local.z)*207;
      float aa=min(.39,length(fwidth(pattern))*.42);
      float fadeDots=1-smoothstep(.14,.51,aa);
      pattern.x+=.5*step(.5,frac(pattern.y*.5));
      float r=length(frac(pattern)-.5);
      float holes=(1-smoothstep(.119-aa,.173+aa,r))*thumb*fadeDots;
      float pore=(1-smoothstep(.019,.061+aa,abs(r-.189)))*thumb*fadeDots;
      float3 hide=classic?lerp(float3(.072,.024,.011),_Trim.rgb,.40):float3(.022,.025,.030);
      if(id==3)hide=float3(.045,.054,.063);
      if(id==17)hide=float3(.054,.044,.033);
      if(sport)hide=float3(.027,.028,.031);
      float fleck=micro.r*.63+micro.a*.37;
      base=hide*(1+fleck*(sport?.71:.52)+.18*wide.r);
      base*=1+(sport?.12:.19)*pore-(sport?.43:.69)*holes;
      // Conditioned palm contact and a satin shoulder, no painted light bands.
      base*=1+.105*thumb+.17*pore;
      base=R178Binding(base,_Accent.rgb,i.local,i.uv.x-33,id);
      // Palm sectors are conditioned, with a softer finish on the return.
      float split=abs(abs(p.y)-(sport?.083:classic?.102:.094));
      float blur=length(fwidth(p));
      float wrap=(1-smoothstep(.00055,.00205+blur,split))*(1-smoothstep(.001,.0055,blur));
      base*=1-.46*wrap*smoothstep(.078,.131,abs(p.x));
      rough=(sport?.706:.593)-.087*thumb+.13*fleck+.1*holes;
      nap=sport?.018:.007;
      n=normalize(n+float3(micro.r,micro.a,micro.g)*(sport?.121:.066));
      if(id==0 && p.y>.125){
       float twill=saturate(.48+micro.a*.84);
       base=float3(.014,.018,.022)*(.72+.67*twill);rough=.332;
      }
     }
     if(k==8)rough=.36+.11*micro.a;
     if(k==2){base=lerp(base,_Accent.rgb,.45)*(abs(p.x)>.107?.58:1);rough=.56;}
     if(k==4){base=float3(.109,.117,.125)*(1+.29*micro.g);rough=.43;}
     if(k==7){base=lerp(_Accent.rgb,.45.xxx,.15)*(.12+.55*seam);rough=.75;}
    }
    bool textile=k==19 || k==16;
    bool leather=k==0 || k==1 || k==6 || k==15 || k==23;
    bool rubber=k==5 || k==13 || k==22;
    int cls=metal>.5?1:rubber?2:0;
    float weight=(leather || rubber || metal>.5)?1:0;
    R14Detail detail=R14Read(i.local,n,cls,weight*(wheel?.64:1));
    float weave=R14Weave(uv);
    float4 stamped=R176Emboss(i.local,ddx(uv),ddy(uv),leather?(wheel?.83:.98):0);
    n=detail.normal;
    if(leather || rubber){
     base*=1+.75*detail.grain;
     rough=clamp(rough+.26*detail.rough,.38,.87);
    }
    if(leather){
     // Larger coated panels are matte. The grip remains smoother at the thumb.
     n=R176PoreNormal(n,stamped.rg);
     float valley=saturate(-stamped.b*2.31+stamped.a*.75);
     base*=max(.47,1+.49*stamped.b-.29*stamped.a-.19*valley);
     rough+=.087*valley;
     rough+=.43*stamped.a;
     float coated=k==6?.53:k==0?.59:.57;
     float sheen=wheel?.46:coated;
     rough=clamp(max(rough,sheen)+.074*detail.rough+.031*wide.r,.43,.9);
    }
    if(rubber){base+=float3(.0021,.0026,.0032)*(1+.74*detail.grain);rough=max(.69,rough);}
    if(metal>.5){
     base*=1+.48*detail.grain;
     rough=clamp(rough+.19*detail.rough,.22,.57);
    }
    if(textile){
     base*=1+.12*weave+.19*micro.a;
     rough=.82;
    }
    if(k==8){
     base*=1+.24*weave;
     rough=.338+.059*weave;
    }
    if(k==12){
     float2 woodUv=uv*float2(.88,1.33)+float2(0,.013*sin(uv.x*17));
     float detailWood=SAMPLE_TEXTURE2D(_R12Grain,sampler_R12Grain,woodUv).b-.5;
     base*=float3(1,.815,.70)*(1+.42*detailWood);
     rough=.263+.11*detailWood;
    }
    float nv=saturate(dot(n,view));
    float3 ray=reflect(-view,n);
    float3 env=R10Env(ray,1.1+rough*4.8);
    float ambient=saturate(.52+.4*n.y+.12*dot(n,GetMainLight().direction));
    float3 night=R144Trim();
    float edge=pow(1-nv,4);
    float grain=lerp(micro.r,micro.g,metal);
    float spec=exp2(-abs(ray.y-.32+grain*.053)*(11-rough*8));
    float3 incident=env*(.68-.34*rough)+night*spec*(.4-.27*rough);
    float3 f0=lerp(float3(.038,.039,.042),base,metal);
    float3 color=base*(1-metal*.78)*(.39+.65*ambient)*(.22+.78*night);
    float edgeStrength=leather?.36:textile?.19:.64;
    color+=lerp(f0,1,edge*edgeStrength)*incident*(1-.81*rough);
    // The curved bolster sees a wide, grazing window. Leave the
    // perforations matte and let hand contact polish the sides of the grip.
    [branch] if(leather && _R10Capture.w<=.1){
        float palm=wheel?smoothstep(.081,.142,abs(i.local.x))*(1-smoothstep(.068,.131,abs(i.local.y))):0;
        float2 axis=float2(-.43,.84);
        float key=saturate(dot(ray,SafeNormalize(float3(axis,-.41))));
        float lobe=key*key;lobe*=lobe;
        float sheen=(.010+.015*palm)*lobe*saturate(1.05-rough-.19*detail.rough);
        float fibre=1-.55*abs(detail.grain);
        color+=float3(.91,.94,1)*night*sheen*fibre*(1-.72*ao);
        color*=1+detail.grain*(.147-.11*palm);
    }
    if(k==20||k==7){
     // Existing relief threads catch skylight at grazing angles.
     color+=night*float3(.043,.037,.028)*(.18+.82*edge)*(1-.64*ao);
    }
    if(k==19)color+=float3(.05,.043,.04)*edge*night;
    // The fibre lobe also receives the local occlusion and the panel light.
    if(leather||textile)color=R14Soft(color,n,view,textile?1:.15,night);
    if(wheel)color+=night*nap*pow(1-nv,2);
    // Apply the shared light to the entire finish before adding emissive graphics.
    float grazing=pow(1-nv,3);
    float brushed=exp2(-abs(ray.y-.29+micro.g*.08)*18);
    if(metal>.5){
     float rimBand=exp2(-abs(ray.y+.23*ray.x+.37)*22);
     float3 alloy=lerp(float3(.72,.82,1),base,.42);
     color+=alloy*night*(.088+.14*grazing)*rimBand*(1-.76*ao);
    }
    color+=metal*(1-ao*.8)*night*(.021+.077*brushed+.046*grazing)*(1+micro.g*.59+.19*detail.grain);
    if(k==5||k==13)color*=.79;
    if(k==12)color+=night*brushed*.032*(1-ao);
    if(k==12||k==8)color+=env*(.024+.033*grazing)*(1-.75*ao);
    emission+=active*float3(.19,.03,.003);
    if(k==9)emission*=.74+.18*_R13Glow.x+.27*_R13Glow.w;
    if(wheel){
     color+=night*float3(.012,.013,.015)*metal;
     if(k==1)color*=1.14;
    }
    if(!wheel && response==0 && k<20)
     color=R159Trim(color,i.local,k,n,view,(int)round(_R13Selector.x));
    color*=R13Cabin(i.ws,n,view,ao);
    return half4(color+emission*(1-_R148Unlit),1);
   }
   ENDHLSL
  }
 }
}
