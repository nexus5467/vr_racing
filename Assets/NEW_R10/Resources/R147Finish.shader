Shader "VRRacing/R147/Showroom enamel"{
 Properties{
  _BaseMap("Base",2D)="white"{}
  _Tint("Pigment",Color)=(.2,.2,.2,1)
  _Pack("Coat / Metal / Emission / Surface",Vector)=(.3,0,0,0)
  _MetallicGlossMap("Original metal and smoothness",2D)="black"{}
  [Normal] _BumpMap("Original tangent-space normal",2D)="bump"{}
  _BumpScale("Normal strength",Float)=1
  _WheelRadius("Sidewall outer radius (m)",Float)=0
  _Depth("Depth write",Float)=1
  _Blend("Source",Float)=1
  _Back("Destination",Float)=0
 }
 SubShader{
  Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Geometry" "RenderType"="Opaque"}
  Pass{
   Cull Back ZWrite [_Depth] Blend [_Blend] [_Back]
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma target 3.5
   #pragma multi_compile_instancing
   #pragma multi_compile_local _ _R147_NORMAL_MAP
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
   TEXTURE2D(_MetallicGlossMap); SAMPLER(sampler_MetallicGlossMap);
   #if defined(_R147_NORMAL_MAP)
    TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
   #endif
   CBUFFER_START(UnityPerMaterial)
    float4 _BaseMap_ST,_Tint,_Pack;
    float _WheelRadius,_BumpScale;
   CBUFFER_END
   #include "../Shaders/R148Door.hlsl"
   // R14.8. The entry order matches the two banks of six hanging softboxes.
   float4 _R148Bays[12];
   float4 _R148Welcome;
   int station(float2 xz){
    return 2*(int)clamp(floor(xz.y/6+.5),0,5)+(xz.x>=0?1:0);
   }
   float2 localAxes(float2 d,float side){
    return float2(-.374607*d.x+.927184*side*d.y,-.927184*side*d.x-.374607*d.y);
   }
   float softbox(float2 projected,float lensBlur,out float selected){
    int index=station(projected);
    float4 lightAt=_R148Bays[index];selected=saturate(lightAt.w);
    float2 footprint=localAxes(projected-lightAt.xz,projected.x>=0?1:-1);
    float2 q=abs(footprint)-float2(.56,1.95);
    float sd=length(max(q,0))+min(0,max(q.x,q.y))-.62;
    // Spread the light across its pixel footprint without increasing its energy.
    float sheet=1-smoothstep(.022,.214+lensBlur,abs(sd));
    return sheet*(.236/(.236+lensBlur))+.235*exp2(-abs(sd)*2.03);
   }
   // Body-local lamp centres measured on the source meshes after their gallery offsets.
   // X is half the spacing. Y and Z are height and longitudinal coordinate.
   static const float3 forwardLamp[12]={
    float3(.727,.711,1.919),float3(.626,.647,2.256),float3(.68,.69,1.825),
    float3(.69,.62,1.72),float3(.51,.61,1.905),float3(.685,.65,1.85),
    float3(.65,.673,1.96),float3(.69,.62,1.75),float3(.65,.673,1.96),
    float3(.487,.755,1.917),float3(.535,.771,2.025),float3(.516,.956,2.145)};
   static const float3 rearLamp[12]={
    float3(.638,.904,-2.137),float3(.43,.843,-2.32),float3(.602,.889,-1.91),
    float3(.601,.726,-2.2),float3(.616,.814,-1.95),float3(.69,.869,-2.015),
    float3(.61,.763,-2.198),float3(.601,.726,-2.17),float3(.61,.763,-2.198),
    float3(.552,.837,-2.012),float3(.677,.97,-2.151),float3(.767,.864,-2.082)};
   float patchLight(float3 offset,float3 radii){
    float3 q=offset/radii;
    return 1-smoothstep(.41,1.0,dot(q,q));
   }
   struct A{
    float4 p:POSITION;float3 n:NORMAL;float2 uv:TEXCOORD0;
    #if defined(_R147_NORMAL_MAP)
     float4 tangent:TANGENT;
    #endif
    UNITY_VERTEX_INPUT_INSTANCE_ID
   };
   struct V{
    float4 clip:SV_POSITION;float3 p:TEXCOORD0;float3 n:TEXCOORD1;float2 uv:TEXCOORD2;float4 original:TEXCOORD3;
    #if defined(_R147_NORMAL_MAP)
     float4 tangent:TEXCOORD4;
    #endif
    UNITY_VERTEX_OUTPUT_STEREO
   };
   V vert(A i){
    V o;UNITY_SETUP_INSTANCE_ID(i);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.original=float4(i.p.xyz,length(GetObjectToWorldMatrix()._m00_m10_m20));
    o.p=TransformObjectToWorld(i.p.xyz);o.clip=TransformWorldToHClip(o.p);
    #if defined(_R147_NORMAL_MAP)
     float3 tangentWS=SafeNormalize(TransformObjectToWorldDir(i.tangent.xyz,false));
     o.tangent=float4(tangentWS,i.tangent.w*GetOddNegativeScale());
    #endif
    o.n=TransformObjectToWorldNormal(i.n);o.uv=TRANSFORM_TEX(i.uv,_BaseMap);return o;
   }
   half4 frag(V i):SV_Target{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    R148Clip(i.original.xyz);
    float3 n=SafeNormalize(i.n),view=SafeNormalize(GetCameraPositionWS()-i.p);
    #if defined(_R147_NORMAL_MAP)
     float3 detail=UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,i.uv),_BumpScale);
     float3 axis=i.tangent.xyz-n*dot(i.tangent.xyz,n);
     // Keep the geometric normal at degenerate UV seams. Mirrored wheels
     // require both the authored handedness and the world transform sign.
     if(dot(axis,axis)>.0001&&abs(i.tangent.w)>.5){
      float3 t=SafeNormalize(axis);
      float3 b=cross(n,t)*sign(i.tangent.w);
      n=SafeNormalize(t*detail.x+b*detail.y+n*detail.z);
     }
    #endif
    float3 ray=reflect(-view,n);
    float edge=1-saturate(dot(n,view));
    float3 paint=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb*_Tint.rgb;
    float coat=_Pack.x,metal=_Pack.y,glow=_Pack.z;
    float side=i.p.x>=0?1:-1;
    int index=station(i.p.xz);
    float4 bayData=_R148Bays[index];
    float weight=saturate(bayData.w);
    float2 body=localAxes(i.p.xz-bayData.xz,side);
    float3 fixture=float3(abs(body.x),i.p.y,body.y);
    bool front=glow>.37 && body.y>1.1;
    bool back=glow>.3 && body.y< -1.1;
    int surface=(int)_Pack.w;
    bool alloy=surface==2||surface==6;
    bool rubber=surface==3;
    bool hide=surface==4;
    [branch] if(surface==1||surface==6){
     int id=(int)round(i.uv.x);
     if(id==1){paint=float3(.127,.146,.172);metal=.72;}
     if(id==2){paint=float3(.363,.382,.401);metal=.82;coat=.77;}
     if(id==3){paint=float3(.107,.109,.118);metal=.54;coat=.41;}
     if(id==13){paint=float3(.026,.034,.046);metal=.24;coat=.34;}
     if(id==11){paint=float3(.57,.533,.445);metal=.15;}
     if(id==12){paint=float3(.32,.21,.074);metal=.53;}
     if(id==4)paint=float3(.97,.296,.026);
     if(id==5||id==6||id==7)paint=float3(.61,.007,.005);
     if(id==8)paint=float3(.021,.055,.112);
     if(id==9)paint=float3(.61,.835,1);
     front=id==9;back=id==7;
    }
    [branch] if(surface==7){
     // Static versions of the PG86 cockpit materials. Instrument lighting is off at the stand.
     int m=(int)round(i.uv.x);
     float3 dye=float3(.067,.051,.045);
     paint=dye;
     if(m==1||m==13)paint=float3(.019,.022,.028);
     if(m==2||m==7)paint=float3(.67,.116,.032);
     if(m==3||m==14||m==18){paint=m==18?float3(.59,.36,.146):float3(.38,.414,.459);metal=.77;coat=.58;}
     if(m==4){paint=float3(.101,.112,.135);metal=.56;coat=.48;}
     if(m==5||m==17)paint=float3(.007,.011,.016);
     if(m==8||m==16)paint=float3(.036,.042,.051);
     if(m==9)paint=float3(.72,.79,.85);
     if(m==10)paint=float3(.58,.019,.007);
     if(m==19)paint=float3(.094,.083,.077);
     hide=m==0||m==19||m==1;
     paint*=lerp(.47,1.13,i.uv.y);
    }
    [branch] if(surface==5){
     float4 mask=SAMPLE_TEXTURE2D(_MetallicGlossMap,sampler_MetallicGlossMap,i.uv);
     metal=.04+.75*mask.r;
     coat=.11+.69*mask.a;
    }
    [branch] if(rubber&&_WheelRadius>0){
     // Two shallow mould lines on the shoulder, softened before they become
     // subpixel. Coordinates stay locked to the wheel on mirrored instances.
     float inset=_WheelRadius-length(i.original.yz);
     float pixel=fwidth(inset);
     float bands=min(abs(inset-.023),abs(inset-.036));
     float raised=(1-smoothstep(.0005,.0023+pixel,bands))*(.0028/(.0028+pixel));
     paint*=.68+.32*smoothstep(.005,.028,inset)+.43*raised;
    }
    [branch] if(hide){
     // Convert locally authored metre/mm meshes to the same leather grain.
     float2 grain=(i.original.xy+float2(.69,-.84)*i.original.z)*(i.original.w*284);
     float filter=1-smoothstep(.16,.65,length(fwidth(grain)));
     float2 weave=abs(frac(grain)-.5)-.25;
     paint*=1+filter*dot(weave,float2(.17,.21));
    }
    if(front)paint*=.24;
    // Warm key just ahead of the bonnet, cool rim from the glazed wall. Both
    // move with the assigned bay, so loose doors and fixed panels see the same light.
    float3 keyDir=normalize(bayData.xyz+float3(-side*2.08,4.8,-1.64)-i.p);
    float3 rimDir=normalize(bayData.xyz+float3(side*2.24,3.49,2.53)-i.p);
    float key=saturate(.06+.94*dot(n,keyDir));
    float rim=saturate(dot(n,rimDir));
    float top=saturate(.47+.53*n.y);
    float2 shape=body*float2(.60,.30);
    float pool=exp2(-.61*dot(shape,shape));
    float power=.32+weight*(.61+.39*pool);
    float3 indirect=lerp(float3(.028,.032,.046),float3(.105,.134,.187),top);
    float3 irradiance=indirect+float3(1,.91,.80)*key*power*.81+
                      float3(.46,.66,1)*rim*(.23+.225*weight);
    // Local courtesy lamp underneath the dash. A warm grazing accent reveals
    // the dark trim without raising the illumination of the surrounding hall.
    float3 footwell=float3(body.x,i.p.y-.90,body.y+.16);
    float unlocked=abs(_R148Welcome.x-index)<.35?saturate(_R148Welcome.z):0;
    float courtesy=exp2(-dot(footwell,footwell)*1.55)*(.66*weight+.62*unlocked);
    courtesy*=saturate(1-coat*1.69)*(rubber?0:1);
    irradiance+=float3(1,.796,.604)*courtesy*(.64+.58*top);
    if(alloy||rubber)irradiance+=float3(.22,.243,.28)*(.54+.46*weight);
    float3 lit=paint*irradiance*(1-.3*metal);
    [branch] if(rubber||hide){
     // Diffuse rubber and fabric have a broad grazing response. They do not
     // resolve individual ceiling fixtures, even at point-blank range.
     float nap=hide?.012:.006;
     lit+=float3(.89,.93,1)*(.16+edge*edge)*nap*(.38+top+.58*courtesy);
    }else{
    // Project the reflected ray onto the actual light height, then filter the
    // rectangular source and ceiling-rib highlights with a finite angular spread.
    float3 hit=i.p+ray*((4.825-i.p.y)/max(.13,ray.y));
    float footprint=length(fwidth(hit.xz));
    float blur=min(1.6,footprint*.64)+.027+(1-coat)*.37;
    float other;
    float strip=softbox(hit.xz,blur,other)*smoothstep(.155,.52,ray.y);
    float2 arch=i.p.xz+ray.xz*((6.82-i.p.y)/max(.22,ray.y));
    float tube=abs(frac(arch.y/6)-.5)*6;
    float lattice=1-smoothstep(.014,.161+blur,tube);
    float track=1-smoothstep(.033,.205+blur,abs(abs(arch.x)-2.505));
    float3 env=lerp(float3(.023,.028,.039),float3(.115,.148,.193),smoothstep(-.27,.41,ray.y));
    env+=float3(1,.91,.80)*strip*(.96+1.22*other);
    env+=float3(1,.79,.56)*(.5*lattice+.76*track)*smoothstep(.29,.68,ray.y)*(.2/(.2+blur));
    // Window bank and the reflected platform form broad bands across the flanks.
    float windows=smoothstep(.42,.95,abs(ray.x))*(1-smoothstep(.046,.35,abs(ray.y-.145)));
    env+=float3(.195,.353,.57)*windows;
    env+=float3(.143,.166,.195)*(1-smoothstep(.02,.245,abs(ray.y+.38)))*(.45+.55*weight);
    float fres=.052+.76*edge*edge*edge*edge*edge;
    float3 spec=env*coat*(fres*(.51+.15*top)+metal*paint*.55);
    float facing=saturate(dot(ray,keyDir));
    float keySpread=exp2((facing-1)*lerp(14,53,coat));
    spec+=float3(1,.913,.811)*keySpread*coat*(.073+.126*weight);
    spec+=float3(.093,.19,.29)*edge*edge*coat*(.21+.43*rim);
    if(alloy)spec+=float3(.135,.15,.174)*(.21+windows+.52*rim)*metal;
    // Compress the specular peak separately so the body pigment stays visible.
    lit+=spec/(1+1.83*max(spec.x,max(spec.y,spec.z)));
    }
    lit*=.38+.62*smoothstep(.01,.57,i.p.y);
    if(front)lit+=float3(.109,.153,.191)*(.25+.45*weight);
    if(back)lit+=float3(.116,.003,.001)*(.43+.39*weight);
    [branch] if(abs(_R148Welcome.x-index)<.35 && abs(body.y)>1.26){
     float blink=saturate(_R148Welcome.y),unlock=saturate(_R148Welcome.z);
     float3 ctr=forwardLamp[index],tail=rearLamp[index];
     float3 delta=fixture-ctr;
     float lens=front?1:0;
     float red=back?1:0;
     float flash=front?smoothstep(-.045,.083,delta.x):0;
     // The three heritage vehicles encode lenses in a common atlas. Restrict
     // their additional light to the corresponding physical lens bounds.
     if(index==9){
        lens=max(lens,patchLight(delta,float3(.142,.071,.105)));
        flash=patchLight(fixture-float3(.62,.593,2.021),float3(.059,.047,.054));
     }else if(index==10){
        lens=max(lens,patchLight(delta,float3(.147,.063,.102)));
        flash=patchLight(fixture-float3(.722,.77,1.891),float3(.057,.056,.047));
     }else if(index==11){
        lens=max(lens,patchLight(delta,float3(.131,.134,.058)));
        flash=patchLight(fixture-float3(.756,.772,2.094),float3(.082,.063,.108));
     }else if(index==0){
        lens=max(lens,patchLight(delta,float3(.066,.044,.082)));
        flash=max(flash,patchLight(fixture-float3(.821,.759,1.776),float3(.049,.044,.10)));
     }
     if(body.y<0){
        float3 r=fixture-tail;
        float3 span=index==11?float3(.049,.037,.049):index==10?float3(.093,.091,.046):
                    index==9?float3(.063,.051,.047):float3(.19,.047,.141);
        red=max(red,patchLight(r,span));
        flash=max(flash,red*smoothstep(-.02,.076,r.x));
        if(index==10)flash=patchLight(fixture-float3(.475,.94,-2.191),float3(.049,.045,.031));
        if(index==9)flash=patchLight(fixture-float3(.652,.837,-1.968),float3(.055,.059,.064));
     }
     float amber=blink*flash;
     lit+=float3(.685,.908,1.18)*(lens*unlock*(1-amber));
     lit+=float3(.886,.008,.003)*(red*unlock*(1-amber));
     lit+=float3(1.63,.384,.021)*amber;
    }
    // Luminance shoulder for white paint. Scale all channels together to keep saturation.
    float peak=max(lit.r,max(lit.g,lit.b));
    float extra=max(0,peak-.454);
    lit*=(min(peak,.454)+.508*extra/(extra+.508))/max(.0001,peak);
    return half4(lit,lerp(_Tint.a,1,edge*edge));
   }
   ENDHLSL
  }
 }
}
