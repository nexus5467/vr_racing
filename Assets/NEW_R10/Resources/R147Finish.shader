Shader "VRRacing/R147/Showroom enamel"{
 Properties{
  _BaseMap("Base",2D)="white"{}
  _Upholstery("Cabin leather",Vector)=(.067,.051,.045,1)
  _Tint("Pigment",Color)=(1,1,1,1)
  _Pack("Coat / Metal / Emission / Surface",Vector)=(.3,0,0,0)
  _MetallicGlossMap("Original metal and smoothness",2D)="black"{}
  [Normal] _BumpMap("Original tangent-space normal",2D)="bump"{}
  _BumpScale("Normal strength",Float)=1
  _WheelRadius("Rim or sidewall outer radius (m)",Float)=0
  _LensBox("Lens centre and inverse half size",Vector)=(0,0,0,0)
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
   TEXTURE2D(_R151Grain); SAMPLER(sampler_R151Grain);
   #if defined(_R147_NORMAL_MAP)
    TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
   #endif
   CBUFFER_START(UnityPerMaterial)
    float4 _BaseMap_ST,_Tint,_Pack,_LensBox,_Upholstery;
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
   #include "../Shaders/R151Contact.hlsl"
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
    float3 sight=GetCameraPositionWS()-i.p;
    float rangeSq=dot(sight,sight);
    float3 n=SafeNormalize(i.n),view=sight*rsqrt(max(.000001,rangeSq));
    float3 geometric=n;
    float closeUp=saturate((100-rangeSq)/75);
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
    float3 paint=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb*_Tint.rgb;
    float coat=_Pack.x,metal=_Pack.y,glow=_Pack.z;
    float side=i.p.x>=0?1:-1;
    int index=station(i.p.xz);
    float4 bayData=_R148Bays[index];
    float weight=saturate(bayData.w);
    float2 body=localAxes(i.p.xz-bayData.xz,side);
    float bodyHeight=i.p.y-bayData.y;
    float3 fixture=float3(abs(body.x),bodyHeight,body.y);
    bool front=glow>.37 && body.y>1.1;
    bool back=glow>.3 && body.y< -1.1;
    int surface=(int)_Pack.w;
    bool alloy=surface==2||surface==6;
    bool rubber=surface==3;
    bool hide=surface==4;
    bool enamel=surface==8||surface==11;
    int trim=surface==7?(int)round(i.uv.x):-1;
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
    // R08 imports group the rotor and spokes into a single UV atlas.
    // Keep the polished finish off the recessed disc and hub.
    [branch] if(surface==2){
     int code=(int)floor(i.uv.x*8)+8*(int)floor(i.uv.y*8);
     int disc=index==1||index==4?45:index==3||index==7?46:index==6?33:47;
     int hub=disc==47?32:disc+1;
     if(code==disc||code==hub){
      paint=code==disc?float3(.069,.073,.082):float3(.027,.032,.042);
      coat=.28;metal=.39;alloy=false;
     }
    }
    if(surface==6&&((int)round(i.uv.x)==3||(int)round(i.uv.x)==13)){
     alloy=false;coat=.31;metal=.49;
    }
    [branch] if(surface==7){
     // Static R12 cockpit trim. Instrument lighting is off at the stand.
     int m=trim;
     float3 dye=_Upholstery.rgb;
     paint=dye;
     if(m==1||m==13)paint=float3(.019,.022,.028);
     if(m==2||m==7)paint=all(_Tint.rgb>.999)?float3(.67,.116,.032):_Tint.rgb;
     if(m==7)paint=paint*.74+float3(.049,.042,.036);
     if(m==3||m==14||m==18){paint=m==18?float3(.59,.36,.146):float3(.38,.414,.459);metal=.77;coat=.58;}
     if(m==4){paint=float3(.101,.112,.135);metal=.56;coat=.48;}
     if(m==5||m==17)paint=float3(.007,.011,.016);
     if(m==6)paint=dye*1.4;
     if(m==12){paint=float3(.117,.046,.021);coat=.68;}
     if(m==15)paint=dye*.81;
     if(m==8||m==16)paint=float3(.036,.042,.051);
     if(m==9)paint=float3(.72,.79,.85);
     if(m==10)paint=float3(.58,.019,.007);
     if(m==11)paint=float3(.05,.31,.58);
     if(m==19)paint=dye*1.22+.011;
     hide=m==0||m==19||m==1||m==6||m==15||m==16||m==7;
     paint*=lerp(.47,1.13,i.uv.y);
    }
    [branch] if(surface==5||surface==10||surface==11){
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
    // Project in metres before the hinge/steering transform. Explicit gradients
    // keep the same mip at boundaries between trim IDs on the combined mesh.
    float3 local=i.original.xyz*i.original.w;
    float2 uv=local.xy+float2(.72,-.81)*local.z;
    float2 dx=ddx(uv),dy=ddy(uv);
    float stitchPhase=dot(local,float3(164,173,157));
    float stitchWidth=fwidth(stitchPhase);
    float fine=1-smoothstep(1.44,10.24,rangeSq);
    bool pile=trim==19||trim==16||(surface==4&&coat<.1);
    bool satin=trim==3||trim==4||trim==14||trim==18||
               (surface==0&&metal>.6&&glow==0)||alloy;
    float brush=0,fibre=0,flake=0;
    [branch] if(fine>0&&(hide||satin||trim==12||trim==8||enamel)){
     // R12Grain's measured linear channel means are not all 0.5.
     float2 scale=trim==12?float2(.73,1.95):satin?float2(1.3,3.2):
                  enamel?float2(6.1,6.1):float2(3.16,3.16);
     float4 grain=(SAMPLE_TEXTURE2D_GRAD(_R151Grain,sampler_R151Grain,uv*scale,dx*scale,dy*scale)
                   -float4(.594,.496,.478,.510))*fine;
     if(hide){
      fibre=pile?grain.a*.62+grain.r*.38:grain.r;
      paint*=1+fibre*(pile?.77:.54);
      // Keep micro-relief off the reflected ceiling strips and contact normal.
      n=SafeNormalize(n+float3(grain.r,grain.a,.59*grain.r-.72*grain.a)*(pile?.16:.105));
      if(trim==15||trim==16){
       float2 cell=uv*196;
       float pixel=max(length(dx),length(dy))*196;
       cell.x+=.5*step(.5,frac(cell.y*.5));
       float r=length(frac(cell)-.5);
       float aa=min(.16,pixel*.39);
       float hole=1-smoothstep(.135-aa,.202+aa,r);
       float lip=1-smoothstep(.023,.066+aa,abs(r-.217));
       paint*=1+(.059+.12*lip-.73*hole)*(1-smoothstep(.17,.57,pixel))*fine;
      }
      if(trim==7){
       // Only follow the authored thread geometry. Fade to the mean stitch
       // coverage when the 6 mm pitch projects to fewer than two pixels.
       float end=abs(frac(stitchPhase)-.5);
       float visible=1-smoothstep(.21,.55,stitchWidth);
       paint*=1+fine*visible*(.155-.72*smoothstep(.32,.46,end));
      }
     }else if(satin){
      brush=grain.g;
      paint*=1+.37*brush;
     }else if(trim==12)paint*=1+.68*grain.b;
     else if(trim==8)paint*=1+.44*grain.a;
     else flake=grain.r*.66+grain.a*.34;
    }
    float3 ray=reflect(-view,n);
    float edge=1-saturate(dot(n,view));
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
    float3 footwell=float3(body.x,bodyHeight-.90,body.y+.16);
    float unlocked=abs(_R148Welcome.x-index)<.35?saturate(_R148Welcome.z):0;
    float courtesy=exp2(-dot(footwell,footwell)*1.55)*(.66*weight+.62*unlocked);
    courtesy*=saturate(1-coat*1.69)*(rubber?0:1);
    irradiance+=float3(1,.796,.604)*courtesy*(.64+.58*top);
    if(alloy||rubber)irradiance+=float3(.22,.243,.28)*(.54+.46*weight);
    float3 lit=paint*irradiance*(1-.3*metal);
    [branch] if(rubber||hide){
     // Diffuse rubber and fabric have a broad grazing response. They do not
     // resolve individual ceiling fixtures, even at point-blank range.
     float nap=rubber?.006:pile?.027:trim==7?.021:.013;
     lit+=float3(.89,.93,1)*(.16+edge*edge)*nap*(.38+top+.58*courtesy)*(1+.59*fibre);
     if(hide){
      float sheen=exp2((saturate(dot(ray,keyDir))-1)*(pile?4:10));
      float bounce=exp2((saturate(dot(ray,rimDir))-1)*6);
      lit+=(float3(1,.89,.78)*sheen*power+float3(.46,.67,1)*bounce*.54)*
           (pile?.006:.018)*(1+.58*fibre);
     }
    }else{
    // Project the reflected ray onto the actual light height, then filter the
    // rectangular source and ceiling-rib highlights with a finite angular spread.
    float3 hit=i.p+ray*((4.825-i.p.y)/max(.13,ray.y));
    float footprint=length(fwidth(hit.xz));
    float blur=min(1.6,footprint*.64)+.027+(1-coat)*.37;
    float other;
    float strip=softbox(hit.xz,blur,other)*smoothstep(.155,.52,ray.y);
    float3 env=lerp(float3(.023,.028,.039),float3(.115,.148,.193),smoothstep(-.27,.41,ray.y));
    env+=float3(1,.91,.80)*strip*(.96+1.22*other);
    // Fade the narrow ceiling ribs out before they fall below a pixel.
    [branch] if(rangeSq<196){
     float2 arch=i.p.xz+ray.xz*((6.82-i.p.y)/max(.22,ray.y));
     float tube=abs(frac(arch.y/6)-.5)*6;
     float lattice=1-smoothstep(.014,.161+blur,tube);
     float track=1-smoothstep(.033,.205+blur,abs(abs(arch.x)-2.505));
     env+=float3(1,.79,.56)*(.5*lattice+.76*track)*smoothstep(.29,.68,ray.y)*(.2/(.2+blur))*saturate((196-rangeSq)/96);
    }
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
    if(alloy)spec+=float3(.085,.094,.113)*(.12+windows+.48*rim)*metal;
    [branch] if(closeUp>0){
     bool glass=surface==9;
     // Same wall plane, mullion spacing and pane height as R147Hall.glazing.
     // Use the reflected direction of each eye. Broad filtering on curved
     // panels keeps the verticals from aliasing across the panel seams.
     [branch] if(enamel||glass){
      float travel=(10.17-sign(ray.x)*i.p.x)/max(.12,abs(ray.x));
      float2 pane=i.p.yz+ray.yz*travel;
      float span=smoothstep(.16,.68,pane.x)*(1-smoothstep(4.22,4.77,pane.x));
      span*=smoothstep(.17,.54,abs(ray.x))*(1-smoothstep(21,23,abs(pane.y-14)));
      float width=min(.48,.045+.23*blur);
      float frame=1-smoothstep(.012,width,abs(frac((pane.y+8.95)/1.5+.5)-.5));
      float sky=span*(1-frame*.035/width)*(.43+.57*saturate(pane.x*.29));
      float3 wall=float3(.23,.44,.71)*sky;
      if(glass){
       // Account for source-alpha blending so the lamps survive at normal incidence.
       spec+=closeUp*(wall*(.31+.39*edge)+env*(.087+.13*edge));
      }else{
       // Give light paints room for a neutral clear coat. Keep the original
       // pigment, stripe atlas and metallic mask below the reflected lights.
       float pearl=smoothstep(.24,.69,min(paint.r,min(paint.g,paint.b)));
       float clear=closeUp*smoothstep(.23,.84,coat);
       lit*=1-clear*(.085+.195*pearl)*(.52+.48*key);
       // A broad, tinted base below the continuous neutral clear layer.
       // Fine pigment only modulates that base, never the sharp reflection.
       float scatter=exp2((facing-1)*9)*(.36+.64*weight);
       lit+=clear*paint*(scatter*.083+flake*(.083+.16*scatter));
       spec+=clear*(wall*(.21+.31*edge)+env*(.058+.06*pearl)+
                    float3(1,.954,.91)*strip*.082*(.3+.7*other));
      }
     }
     if(satin){
      // Wide grazing band across the brushed metal, independent of the thin
      // wall reflections. The atlas's green channel runs along the stock.
      float band=exp2(-abs(ray.y-.23)*6);
      spec+=closeUp*(.023+.107*band+.047*edge)*(.64+.36*weight)*
            (1+.67*brush)*lerp(float3(.79,.9,1),paint,metal*.56);
     }
     [branch] if(alloy||surface==10){
      // Atlas wheels include the tyre. Limit the polished finish to the metal mask.
      float polished=surface==10?smoothstep(.2,.66,metal):1;
      float face=abs(localAxes(n.xz,side).x);
      float lip=0;
      if(alloy){
       float inset=_WheelRadius-length(i.original.yz);
       lip=1-smoothstep(.002,.011+.001*rangeSq,abs(inset-.008));
       lip*=.012/(.012+.001*rangeSq);
       if(surface==6)lip*=smoothstep(.105,.139,i.original.x);
      }
      float cut=closeUp*polished;
      lit*=lerp(1,.63+.35*face,cut);
      if(alloy){
       float depth=surface==6?i.original.x:i.original.x*sign(body.x);
       float exposed=surface==6?smoothstep(.027,.117,depth):smoothstep(-.01,.075,depth);
       // Outer machined edges catch a narrow band from the ceiling. The
       // hub recess, rotor and back of the barrel sit in the spoke shadow.
       float occ=lerp(.175,.84,exposed);
       float band=exp2(-38*abs(ray.y-.24))+.37*exp2(-23*abs(ray.y+.15));
       lit*=lerp(1,occ,closeUp);
       spec*=lerp(1,.22+.61*exposed,closeUp);
       spec+=float3(.37,.394,.44)*band*closeUp*exposed;
       cut*=.20+.70*exposed;
      }
      spec+=cut*(float3(.34,.37,.41)*lip*(.52+.48*top)+
                  env*(.11+.16*face)+float3(.063,.071,.086)*face*face*(.4+rim));
     }
     if(front||back||glow>.1){
      float3 lensTint=back?float3(1,.11,.04):float3(.78,.91,1);
      spec+=closeUp*lensTint*(.14*env+.19*keySpread);
     }
    }
    // Compress the specular peak separately so the body pigment stays visible.
    lit+=spec/(1+1.83*max(spec.x,max(spec.y,spec.z)));
    }
    lit*=.38+.62*smoothstep(.01,.57,bodyHeight);
    // The volume clips to the cabin internally. Skip paint, tyres, glazing,
    // headlamp lenses and indicators before sampling it.
    [branch] if(rangeSq<25&&_Tint.a>=.99&&glow==0&&!front&&!back&&
                !enamel&&!alloy&&!rubber&&surface!=9&&surface!=10&&surface!=1){
     lit*=lerp(1,R151Contact(i.p,index,body,geometric),1-smoothstep(12.25,25,rangeSq));
    }
    if(front)lit+=float3(.064,.097,.135)*(.21+.39*weight);
    if(back)lit+=float3(.116,.003,.001)*(.43+.39*weight);
    [branch] if(abs(_R148Welcome.x-index)<.35 && abs(body.y)>1.26){
     float blink=saturate(_R148Welcome.y),unlock=saturate(_R148Welcome.z);
     float3 ctr=forwardLamp[index],tail=rearLamp[index];
     float3 delta=fixture-ctr;
     float lens=front?1:0;
     float red=back?1:0;
     float flash=front?smoothstep(-.045,.083,delta.x):0;
     // The three imported cars have discrete indicator and reflector meshes.
     // No paint, grille or closed pop-up cover should emit through a radial mask.
     if(index>=9)flash=glow>.26&&glow<.30?1:0;
     else if(body.y<0)flash=red*smoothstep(-.02,.076,fixture.x-tail.x);
     else if(index==0&&surface==1)
        flash=max(flash,patchLight(fixture-float3(.821,.759,1.776),float3(.049,.044,.10)));
     float amber=blink*flash;
     float focus=.76+.24*saturate(dot(n,view));
     [branch] if(front&&closeUp>0){
      float2 q=(i.original.xy-_LensBox.xy)*_LensBox.zw;
      // A single R08 submesh spans both lamps. Use its measured height and
      // the individual projector centre for the horizontal reflector profile.
      if(index==0)q=delta.xy/float2(.061,.044);
      else if(index<9)q.x=delta.x*(index==4?11:7);
      float radius=length(q);
      float core=exp2(-4.6*radius*radius);
      float bevel=1-smoothstep(.034,.16,abs(radius-.67));
      float edgeMask=1-smoothstep(.68,1,abs(q.y));
      if(index>=9)edgeMask*=1-smoothstep(.72,1,abs(q.x));
      float beam=exp2(-13*q.y*q.y);
      float shapeLight=.08+edgeMask*(.12+.32*beam+.79*core+.32*bevel);
      focus*=lerp(1,shapeLight,closeUp);
      lit*=1-closeUp*(.56-.31*edgeMask);
     }
     lit+=float3(.685,.908,1.18)*(lens*unlock*(1-amber)*focus);
     lit+=float3(.886,.008,.003)*(red*unlock*(1-amber)*focus);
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
