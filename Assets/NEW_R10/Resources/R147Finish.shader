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
  _Depth("Depth write",Float)=1
  _Blend("Source",Float)=1
  _Back("Destination",Float)=0
  [HideInInspector] _R154Band("Rally stripe",Float)=0
  [HideInInspector] _R155Pigment("Linear paint and metal",Vector)=(0,0,0,0)
  [HideInInspector] _R155Layer("Paint atlas",Float)=0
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
   #pragma multi_compile_local _ _R147_NORMAL_MAP _R154_LIVERY
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #if defined(_R154_LIVERY)
    #include "R154Livery.cginc"
   #endif
   TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
   TEXTURE2D(_MetallicGlossMap); SAMPLER(sampler_MetallicGlossMap);
   TEXTURE2D(_R151Grain); SAMPLER(sampler_R151Grain);
   #if defined(_R147_NORMAL_MAP)
    TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
   #endif
   CBUFFER_START(UnityPerMaterial)
    float4 _BaseMap_ST,_Tint,_Pack,_Upholstery;
    float _WheelRadius,_BumpScale,_R154Band;
    float4 _R155Pigment;
    float _R155Layer;
   CBUFFER_END
   #include "R155Paint.cginc"
   #include "R176Room.cginc"
   #include "R176Hide.cginc"
   #include "R178Cabin.cginc"
   #include "R156Paint.cginc"
   #include "R156BodySeam.cginc"
   #include "R159Stitch.cginc"
   static const int R159Bays[12]={0,1,3,4,6,7,9,10,12,13,15,17};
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
   #include "R158Courtesy.cginc"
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
   // Integrate a luminous strip across a pixel. Take derivatives on the
   // signed coordinate before folding it at the centreline. A long highlight
   // can run along a curved panel without its tangential stretch dimming it.
   float coatRibbon(float d,float radius,float blur){
    float w=blur+.64*fwidth(d);
    return saturate((radius+w-abs(d))*(.5/w))*min(1,2*radius/(radius+w));
   }
   float3 paintReflection(float3 p,float2 body,float height,float side,float3 ray,float coat,
                          float weight,float closeUp,float coach){
    float haze=(1-coat)*(1-coat);
    float2 slope=ray.xz/max(.115,ray.y);
    float up=smoothstep(.15,.45,ray.y);
    float3 env=lerp(float3(.023,.029,.038),float3(.071,.081,.105),
                    smoothstep(-.29,.34,ray.y));
    // The overhead loop follows the hit bay. Filter the signed distance to
    // the rounded rectangle, leaving a much wider penumbra around the tube.
    float2 ceiling=p.xz+slope*(4.825-p.y);
    float4 source=_R148Bays[station(ceiling)];
    float2 uv=localAxes(ceiling-source.xz,ceiling.x>=0?1:-1);
    float2 q=abs(uv)-float2(.56,1.95);
    float sd=length(max(q,0))+min(0,max(q.x,q.y))-.62;
    // R14.33. The 812 is between two repeated emitter banks. Attenuate the
    // neighbouring bays and diffuse the two shoulder tubes into one soft return.
    float slotWeight=lerp(1,.15+.85*(1-smoothstep(1.25,5.8,length(source.xz-p.xz))),coach);
    float tube=coatRibbon(sd,.086,.054+.44*haze+.129*coach);
    float glow=exp2(-4.5*abs(sd));
    env+=float3(1,.931,.835)*(tube*(6.46-2.6*coach)+glow*(1.06+.34*coach))*slotWeight*up*(.46+.69*source.w);
    // Twin timber soffits over the brass aisle, in hall coordinates.
    float2 vault=p.xz+slope*(6.87-p.y);
    float profile=abs(vault.x)-2.54;
    float cove=coatRibbon(profile,.121,.199+.58*haze);
    float ribs=.72+.28*cos(vault.y*1.0472);
    float vaultWeight=up*(1-smoothstep(20.5,23.25,abs(vault.y-14)));
    env+=float3(1,.719,.437)*vaultWeight*(1.14*cove+.36*exp2(-abs(profile)*1.41))*ribs;
    // Two 140 mm x 3.6 m shoulder lights at world Y=3.55. The moving door
    // and static body both reference the bay, independent of mesh transforms.
    float2 lamp=body+localAxes(slope,side)*(3.55-p.y);
    float d=abs(lamp.x)-1.50;
    float width=.045+.35*haze+.278*coach;
    float softEnd=width+.58*fwidth(lamp.y);
    float ends=1-smoothstep(1.80-softEnd,1.80+softEnd,abs(lamp.y));
    float shoulder=coatRibbon(d,.070,width)*(8.95-6.3*coach)+(1.42-.51*coach)*exp2(-(5.6-3.4*coach)*abs(d));
    env+=lerp(float3(1,.876,.734),float3(.728,.882,1),step(0,lamp.x))*
         shoulder*ends*up*(.48+.64*weight)*(.54+.46*closeUp);
    // Side glazing and the plinth resolve as separate, continuous returns.
    // Fade the mullions to their mean coverage before they are subpixel.
    float travel=(10.17-sign(ray.x)*p.x)/max(.13,abs(ray.x));
    float2 pane=p.yz+ray.yz*travel;
    float2 spread=min(float2(1.8,1.5),fwidth(pane));
    float feather=.14+.54*spread.x+.52*haze;
    float wall=smoothstep(.25-feather,.25+feather,pane.x)*
               (1-smoothstep(4.56-feather,4.56+feather,pane.x));
    wall*=smoothstep(.18,.52,abs(ray.x))*(1-smoothstep(21,23,abs(pane.y-14)));
    float mullion=abs(frac((pane.y+8.95)/1.5+.5)-.5);
    float frame=(1-smoothstep(.012,.066+.45*spread.y+.061*coach,mullion))*
                (.078/(.078+.45*spread.y));
    float sky=wall*(.56+.44*saturate(pane.x*.26))*(1-(.74-.53*coach)*frame*closeUp);
    // The curtain wall looks onto a blue harbour. Separate the lit
    // city from the sky using the same 1.5 m mullion spacing as the hall.
    // An angular footprint fades the smaller lights before they shimmer.
    float paneFade=1-smoothstep(.29,1.01,spread.y);
    float skyline=1-smoothstep(1.41,3.58,pane.x);
    float rhythm=.5+.5*cos((pane.y+8.95)*4.18879);
    float piers=skyline*paneFade*(.23+.77*rhythm);
    float sill=exp2(-3.65*abs(pane.x-1.12));
    float3 colour=lerp(float3(.276,.498,.795),float3(.145,.273,.445),skyline);
    // Diffuse the reflected window bank instead of printing its mullions
    // at full intensity across a convex fender.
    float bank=1-smoothstep(1.16,2.21,abs(pane.x-2.28));
    env+=colour*sky*lerp(1,.56+.33*bank,coach);
    env+=float3(.965,.504,.193)*sky*piers*(.28+1.23*sill)*(1-.45*coach);
    env+=float3(.117,.33,.47)*wall*exp2(-6.3*abs(pane.x-.41));
    // A broad sweep from the opposite wall gives a continuous waist
    // highlight alongside the smaller rectangular returns.
    float waist=exp2(-1.41*abs(pane.x-2.51));
    env+=float3(.245,.407,.614)*sky*waist*(.55+.45*weight);
    // Trace to the actual 2.996 x 5.68 m podium used by R147Hall.stone.
    // Its cyan and brass inlays now travel across the lower door with the
    // observer, including when the painted leaf rotates off the stand.
    float2 floorHit=body+localAxes(ray.xz,side)*(height/max(.095,-ray.y));
    float2 floorQ=abs(floorHit)-float2(.813,2.155);
    float rim=length(max(floorQ,0))+min(0,max(floorQ.x,floorQ.y))-.685;
    float down=smoothstep(.075,.36,-ray.y);
    float podium=1-smoothstep(-.17,.15,rim);
    float brass=coatRibbon(rim,.022,.051+.26*haze);
    float cyan=coatRibbon(rim+.057,.012,.044+.26*haze);
    env+=down*(.52+.48*weight)*(float3(.137,.152,.197)*podium+
         float3(1,.621,.293)*brass*.71+float3(.269,.76,1)*cyan*.97);
    // Warm clerestory along the window head. This broader reflected source
    // defines the shoulder even on red paint viewed against blue glass.
    env+=float3(1,.834,.601)*wall*exp2(-(3.4-1.4*coach)*abs(pane.x-4.27))*(1.87-.81*coach);
    env+=float3(.18,.31,.432)*wall*exp2(-3.3*abs(pane.x-.55));
    return env;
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
    float3 atlas=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb;
    float3 paint=atlas*_Tint.rgb;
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
    bool hide=surface==4||surface==13;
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
     // R178. CAB3 stores occlusion, not visibility. Same polarity as road.
     if(m==1&&i.uv.x>1.01)paint=R178Binding(paint,_Tint.rgb,i.original.xyz,i.uv.x-1,R159Bays[index]);
     paint*=1-.59*saturate(i.uv.y);
    }
    [branch] if(surface==5||surface==10||surface==11){
     float4 mask=SAMPLE_TEXTURE2D(_MetallicGlossMap,sampler_MetallicGlossMap,i.uv);
     metal=.04+.75*mask.r;
     coat=.11+.69*mask.a;
    }
    #if defined(_R154_LIVERY)
     paint=R154Livery(i.original.xyz,_R154Band,_R155Pigment);
     if(_R155Pigment.w>0)metal=_R155Pigment.w;
    #else
     R155Coat(atlas,_Tint.rgb,i.uv,coat,paint,metal);
    #endif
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
    bool pile=(surface==13&&local.y<_Upholstery.x+.063)||trim==19||trim==16||(surface==4&&coat<.1);
    bool satin=trim==3||trim==4||trim==14||trim==18||
               (surface==0&&metal>.6&&glow==0)||alloy;
    float brush=0,fibre=0,flake=0;float2 mica178=0;
    float3 peel=0;
    [branch] if(fine>0&&(hide||satin||trim==12||trim==8||enamel)){
     // R12Grain's measured linear channel means are not all 0.5.
     float2 scale=trim==12?float2(.73,1.95):satin?float2(1.3,3.2):
                  enamel?float2(5.4,5.4):float2(3.16,3.16);
     float4 grain=(SAMPLE_TEXTURE2D_GRAD(_R151Grain,sampler_R151Grain,uv*scale,dx*scale,dy*scale)
                   -float4(.594,.496,.478,.510))*fine;
     if(hide){
      fibre=pile?grain.a*.62+grain.r*.38:grain.r;
      float4 hideMap=R176Emboss(local,dx,dy,pile?0:fine);
      fibre+=.54*hideMap.b-.31*hideMap.a;
      if(surface==7&&!pile)paint*=max(.66,1+.21*hideMap.b-.12*hideMap.a-.146*saturate(-2.31*hideMap.b+.75*hideMap.a));
      n=R176PoreNormal(n,hideMap.rg);
      paint*=1+fibre*(pile?.77:.52);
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
     else{
      flake=grain.r*.66+grain.a*.34;mica178=grain.ra;
      float3 ripple=R156Peel(grain.ra,dx,dy);
      // Inverse of localAxes. The sample itself remains in closed mesh
      // coordinates, including the moving leaf and the original roof stripes.
      peel=float3(-.374607*ripple.x-.927184*side*ripple.z,ripple.y,
                   .927184*side*ripple.x-.374607*ripple.z);
     }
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
    float2 lamp177=abs(body)-float2(.628,1.51);
    float lampPool=exp2(-dot(lamp177*lamp177,float2(1.74,1.01)));
    float power=.30+weight*(.607+.30*pool+.19*lampPool);
    float3 indirect=lerp(float3(.028,.032,.046),float3(.105,.134,.187),top);
    float3 irradiance=indirect+float3(1,.91,.80)*key*power*.81+
                      float3(.46,.66,1)*rim*(.22+.21*weight);
    // Separate pools on the outer and inner rail follow the body below
    // them, with a warmer return from the inner aisle.
    float warm177=saturate(.52+.44*body.x);
    float3 panel177=lerp(float3(.46,.705,1),float3(1,.84,.652),warm177);
    irradiance+=panel177*lampPool*(.053+.149*weight)*(.24+.76*top);
    // Local courtesy lamp underneath the dash. A warm grazing accent reveals
    // the dark trim without raising the illumination of the surrounding hall.
    float3 footwell=float3(body.x,bodyHeight-.90,body.y+.16);
    float unlocked=abs(_R148Welcome.x-index)<.35?saturate(_R148Welcome.z):0;
    float courtesy=exp2(-dot(footwell,footwell)*1.55)*(.66*weight+.62*unlocked);
    courtesy*=saturate(1-coat*1.69)*(rubber?0:1);
    irradiance+=float3(1,.796,.604)*courtesy*(.64+.58*top);
    if(alloy||rubber)irradiance+=float3(.22,.243,.28)*(.54+.46*weight);
    // Aperture illumination in car space. Warm light enters from
    // the driver side as the hinge turns and reaches the centre stack later.
    float swing=abs(index-_R151Swing.x)<.5?saturate(_R151Swing.y):0;
    float seatSide=body.x*_R151Swing.z;
    float insideZone=(1-smoothstep(.75,1.06,abs(body.x)))*(1-smoothstep(.65,1.16,abs(body.y)));
    float litSide=smoothstep(-.49,.53,seatSide);
    float3 doorRay=SafeNormalize(float3(-.374607*_R151Swing.z,.51,.927184*side*_R151Swing.z));
    float spreadDoor=smoothstep(.075,.34,bodyHeight)*(1-smoothstep(.93,1.24,bodyHeight));
    float opening=smoothstep(.03,.77,swing)*(.26+.74*litSide);
    float sideLight=insideZone*spreadDoor*opening*(.47+.53*saturate(dot(geometric,doorRay)));
    if(!enamel&&!alloy&&!rubber&&glow==0&&surface!=9&&surface!=12){
        irradiance+=float3(.61,.46,.31)*sideLight*(.39+.61*weight);
        irradiance+=float3(.054,.089,.138)*insideZone*spreadDoor*(.31+.69*top);
    }
    float3 lit=paint*irradiance*(1-.3*metal);
    [branch] if(enamel){
     // PG86 and S34 share a scalar finish between the livery and dark trim.
     // Lift the varnish over coloured panels only. Keep the mapped 4x4 mask.
     float pigment=max(paint.r,max(paint.g,paint.b));
     if(surface==8)coat+=max(0,.78-coat)*smoothstep(.044,.245,pigment);
     float clear=smoothstep(.16,.77,coat);
     // Keep long softbox reflections coherent across the 812 shoulder.
     // Use the flake for the buried colour layer, with lower slope on the film.
     float coach=(index==0 && surface==8)?1:0;
     float3 panel=lerp(n,geometric,(.42-.16*coach)*clear);
     if(coach>.5)panel=R174FoldNormal(panel,i.original.xyz);
     float3 filmRay=reflect(-view,SafeNormalize(panel+peel*clear*(1-.86*coach)));
     float facing=saturate(dot(filmRay,keyDir));
     float scatter=exp2((facing-1)*10)*(.38+.62*weight);
     // Diffuse light from the paired shoulder banks at actual car heading.
     // Grain and reflections remain tied to each panel, including the door.
     float2 across=localAxes(n.xz,side);
     float ledFacing=saturate(.71*abs(across.x)+.68*n.y);
     float ledLevel=ledFacing*ledFacing*(.39+.61*weight)*smoothstep(.08,.66,bodyHeight);
     float3 ledDye=lerp(float3(.173,.109,.061),float3(.067,.122,.183),smoothstep(-.44,.44,across.x));
     irradiance+=ledDye*ledLevel;
     // Broad neutral bounce over the door, cool wall light along the roof.
     float fill=smoothstep(.20,.87,bodyHeight)*(.045+.087*weight);
     irradiance+=float3(.87,.93,1)*fill*(.23+.77*saturate(abs(across.x)+.31*n.y));
     lit=R156Base(paint,irradiance,float3(1,.941,.884),float3(.84,.92,1),
                  metal,clear,edge,key,scatter,flake,bodyHeight,n.y);
     float3 env=paintReflection(i.p,body,bodyHeight,side,filmRay,coat,weight,closeUp,coach);
     float localMix=R176Weight(bayData.xz)*closeUp*clear;
     [branch] if(localMix>.001){
         float variation=length(fwidth(filmRay));
         float blur=.65+1.01*(1-coat)+min(2,variation*(43+9*coach));
         float3 room=R176Room(i.p,filmRay,blur);
         // Retain high intensity tubes above the LDR range, enrich the
         // reflected sides with real bays, vertical piers and timber ribs.
         float strength=(1-.55*smoothstep(.19,.78,filmRay.y))*(1-.74*smoothstep(.32,.72,-filmRay.y));
         env=lerp(env,env*(.62+.13*coach)+room*1.83,localMix*strength);
     }
     float3 spec=R156Reflection(env,paint,metal,coat,clear,edge);
     float3 sx=ddx(filmRay),sy=ddy(filmRay);
     float footprint=max(dot(sx,sx),dot(sy,sy));
       if(coach>.5)spec=R172Clear(env,paint,metal,clear,edge,footprint);
     // Same varnish as the circuit. Gallery emitters subtend a wider angle.
     spec+=R168Varnish(float3(1,.934,.862)*(.21+.41*weight),paint,
                       facing,key,coat,metal,clear,.026+footprint*.64,coach);
     // Retain white cores, compress only the most grazing reflections. The
     // common output shoulder below handles the combined base and highlight.
     if(coach>.5)spec*=1-.82*R168Return(i.original.xyz,n.y);
     if(coach>.5){
         float bodyShade=.88+.12*smoothstep(.21,.82,bodyHeight);
         float softKey=exp2(-7.3*abs(ledFacing-.74))*ledLevel;
         lit=lit*bodyShade+paint*(.058*softKey);
         spec=R174Coat(spec,paint,flake,edge,fine,footprint);
         // The lamp housing covers the upward return below the two rear lenses.
         // Attenuate its reflected sky over the measured recess, not the bumper.
         float3 q177=i.original.xyz;
         float ledge=smoothstep(.865,.99,geometric.y)*(1-smoothstep(.006,.014,abs(q177.y-.7825)));
         ledge*=1-smoothstep(.137,.18,abs(abs(q177.x-.014)-.727));
         ledge*=1-smoothstep(.096,.144,abs(q177.z+2.048));
         spec*=1-.69*ledge;
         lit*=1-.24*ledge;
         // Base pigment scatters through a fine metallic bed. Keep the clear
         // interface colour-neutral and fade the grain with pixel footprint.
         float width178=max(dot(dx,dx),dot(dy,dy));
     float micro=fine*(1-smoothstep(.00000018,.000004,width178));
     float3 lamps178=irradiance*.56+min(env,2)*.33;
     lit+=R178Mica(paint,mica178,micro,facing,edge,metal,lamps178)*clear;
     float broad=exp2(-7*abs(filmRay.y-.29))*smoothstep(.08,.68,bodyHeight);
         spec+=float3(.012,.016,.023)*broad*(.56+.44*edge);
     }
     // Protect non-painted hardware on the two shared rally atlases.
     float shell182=(_R155Layer>1.5&&_R155Layer<3.5)?step(410.0/2048.0,frac(i.uv.y)):1;
     spec=R182Polish(spec,uv,dx,dy,fine*clear*shell182,
                      irradiance*.62+min(env,2)*.38,facing,edge,footprint);
     lit+=R156Shoulder(spec);
    }else if(rubber||hide){
     // Diffuse rubber and fabric have a broad grazing response. They do not
     // resolve individual ceiling fixtures, even at point-blank range.
     float nap=rubber?.006:pile?.027:trim==7?.021:.013;
     lit+=float3(.89,.93,1)*(.16+edge*edge)*nap*(.38+top+.58*courtesy)*(1+.59*fibre);
     if(hide){
      float grazing=1-saturate(abs(dot(geometric,view)));
      float satinEdge=grazing*grazing*(.38+.62*top);
      float poreWeight=saturate(.56-fibre);
      lit+=float3(.021,.024,.029)*satinEdge*(.42+poreWeight)*(.33+.67*weight);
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
     [branch] if(glass){
      float travel=(10.17-sign(ray.x)*i.p.x)/max(.12,abs(ray.x));
      float2 pane=i.p.yz+ray.yz*travel;
      float span=smoothstep(.16,.68,pane.x)*(1-smoothstep(4.22,4.77,pane.x));
      span*=smoothstep(.17,.54,abs(ray.x))*(1-smoothstep(21,23,abs(pane.y-14)));
      float width=min(.48,.045+.23*blur);
      float frame=1-smoothstep(.012,width,abs(frac((pane.y+8.95)/1.5+.5)-.5));
      float sky=span*(1-frame*.035/width)*(.43+.57*saturate(pane.x*.29));
      float3 wall=float3(.23,.44,.71)*sky;
      // NEW R14.42. The active bay already has a parallax-correct hall
      // capture. Only its nearby windows resolve the reflected vehicles.
      // Leave the fallback analytical wall available on every other stand.
      float grazing182=1-saturate(abs(dot(geometric,view)));
      float window182=R176Weight(bayData.xz)*closeUp*step(.14,_Tint.a);
      float spread182=length(fwidth(ray));
      [branch] if(window182>.001){
       float3 room182=R176Room(i.p,ray,.67+min(2.45,spread182*75));
       float view182=window182*(.54+.37*grazing182);
       wall=lerp(wall,room182*1.13+wall*.26,view182);
      }
      // Account for source-alpha blending so the lamps survive at normal incidence.
      float slope=grazing182;
      float glint=Pow4(slope);
      spec+=closeUp*(wall*(.35+.31*slope)+env*(.122+.19*glint));
      spec+=float3(.014,.041,.047)*glint*closeUp;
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
    // Only opaque interior and hardware near the selected bay participate.
    [branch] if(abs(_R158Guest.y-index)<.35 && rangeSq<49 && _Tint.a>=.99 &&
                !enamel&&!alloy&&!rubber&&glow==0&&surface!=9&&surface!=12&&surface!=1&&surface!=10){
     lit+=R158Interior(i.p,geometric,paint,metal,side)*(1-smoothstep(25,49,rangeSq));
    }
    lit*=.38+.62*smoothstep(.01,.57,bodyHeight);
    // The volume clips to the cabin internally. Skip paint, tyres, glazing,
    // headlamp lenses and indicators before sampling it.
    [branch] if(rangeSq<25&&_Tint.a>=.99&&glow==0&&!front&&!back&&
                !enamel&&!alloy&&!rubber&&surface!=9&&surface!=10&&surface!=1){
     // Analytic bounced light through the side aperture, limited to the
     // cabin. Apply seam and crease occlusion to the bounce as well.
     float proximity=1-smoothstep(12.25,25,rangeSq);
     float cabin=(1-smoothstep(.70,.96,abs(body.x)))*(1-smoothstep(.85,1.39,abs(body.y)));
     float glassFill=saturate(.43+.42*geometric.y+.25*abs(geometric.x));
     float bounce175=cabin*proximity*glassFill*smoothstep(.13,.86,bodyHeight);
     lit+=bounce175*(float3(.006,.009,.015)+float3(.025,.018,.011)*weight);
     lit+=float3(.026,.021,.016)*proximity*sideLight*(.6+.4*weight);
     lit*=lerp(1,R151Contact(i.p,index,body,geometric),proximity);
    }
    [branch] if(surface==7&&rangeSq<12.25){
     float3 refined=R159Trim(lit,i.original.xyz,trim,geometric,view,R159Bays[index]);
     lit=lerp(lit,refined,1-smoothstep(6.25,12.25,rangeSq));
    }
    [branch] if(surface==13&&rangeSq<12.25){
     float4 a=_Upholstery;
     float3 p=i.original.xyz;
     float3 fp=fwidth(p);
     float pix=max(.00022,max(fp.x,max(fp.y,fp.z)));
     float3 refined=lit;
     float h=p.y-a.x;
     if(h<.063&&abs(p.x)<.633&&abs(p.x)>.163){
      float2 floorUV=float2(abs(p.x)-.398,p.z-a.z-.152);
      float2 size=float2(.2335,a.w*.28);
      refined=R159Pile(lit,floorUV,size,pix,1-saturate(dot(geometric,view)));
      float toe=smoothstep(.11,size.y,floorUV.y);
      float ribs=saturate(.5+(.006-abs(frac((abs(p.x)-.27)*20+.5)-.5)*.05)/(.019+pix));
      float under=1-smoothstep(.163,.203,abs(floorUV.y-.036));
      refined*=1-.31*toe-.32*ribs*under*(1-smoothstep(.13,.15,abs(floorUV.x)));
     }else if(h>.063&&abs(p.x)<.305){
      // Remain in the driver's hinge space during the entire opening.
      float2 q=float2(p.z+.5*a.w-.0575,h-.47*a.y);
      float edge=-R159Rounded(q,float2(.5*a.w-.174,.42*a.y-.044),.048);
      float inset=-R159Rounded(q-float2(-.025,.10*a.y),float2(.281*a.w,.049),.027);
      refined*=R159Cord(edge,q.x+q.y,pix);
      refined*=1-.44*(1-smoothstep(.002,.054,abs(inset)))-.20*(1-smoothstep(.0,.15,edge));
     }
     lit=lerp(lit,refined,1-smoothstep(6.25,12.25,rangeSq));
    }
    // Closed lamp housings: emissive elements have their own meshes.
    // Some donor slots share the plate panel or side reflectors.
    if(back){
     bool plate=index==0 && abs(body.x)<.27 && bodyHeight<.79;
     float3 dark=plate?float3(.078,.081,.088):float3(.074,.002,.003);
     float3 backing=dark*(.52+.55*key+.24*top)+.06*lit;
     lit=lerp(backing,lit,smoothstep(125,196,rangeSq));
    }
    if(glow>.26&&glow<.30 && body.y>1.2 && abs(_R148Welcome.x-index)<.35)
     lit+=float3(.81,.21,.012)*_R148Welcome.y;
    // The front and rear interfaces share one transparent pass. Compute
    // the longer path through a slanted laminate in closed chassis space.
    [branch] if(index==0 && (surface==9 || surface==12)){
     float mu=saturate(abs(dot(geometric,view)));
     float path=rsqrt(.567+.433*mu*mu);
     float f=.042+.958*Pow4(1-mu)*(1-mu);
     float twoFaces=2*f/(1+f);
     float3 p=i.original.xyz;
     float x=p.x-.011+.004*saturate((p.y-.824)/.394);
     float w=.804-.212*saturate((p.y-.824)/.394);
     float bevel=min(.69*(1-abs(x)/w),2.15*min(1.215-.063*x*x-p.y,p.y-.832));
     float width=max(.0007,fwidth(bevel));
     float trimEdge=1-smoothstep(.001,.0021+width,abs(bevel-.034));
     // A lens returns the room but preserves the dark gap behind its rim.
     if(surface==12){
      float amount=min(.55,.041+twoFaces*.50);
      float3 coating=lit*float3(.74,.94,1.06)+float3(.006,.018,.027);
      return half4(coating+float3(.08,.12,.15)*twoFaces,amount);
     }
     float edgeLine=1-smoothstep(.017,.052,bevel);
     float transmission=exp2(-.184*path);
     float opacity=min(.78,1-transmission+twoFaces*.72+edgeLine*.22+trimEdge*.125);
     float3 layers=lit*float3(.72,.99,1.08)*(.97+.21*path);
     layers+=float3(.003,.033,.042)*path+float3(.052,.119,.114)*trimEdge;
     return half4(lerp(layers,float3(.013,.044,.042),.61*edgeLine),opacity);
    }
    if(surface==9){
     float angle=1-saturate(abs(dot(geometric,view)));
     float path=rsqrt(.567+.433*(1-angle)*(1-angle));
     float f=.042+.958*Pow4(angle)*angle;
     float interfaces=2*f/(1+f);
     float absorption=1-exp2(-.165*path);
     float alpha=min(.74,interfaces+(1-interfaces)*absorption);
     float3 tint=float3(.008,.027,.032)*(.35+.65*top);
     return half4(lit*float3(.87,.975,1.01)+tint*path,alpha);
    }
    if(surface==12){
     float graze=edge*edge;
     return half4(lit+float3(.019,.024,.028),_Tint.a+.32*graze);
    }
    // Luminance shoulder for white paint. Scale all channels together to keep saturation.
    if(surface==8 && index==0)lit=R156DoorFold(lit,i.original.xyz);
    float peak=max(lit.r,max(lit.g,lit.b));
    float extra=max(0,peak-.454);
    lit*=(min(peak,.454)+.508*extra/(extra+.508))/max(.0001,peak);
    return half4(lit,lerp(_Tint.a,1,edge*edge));
   }
   ENDHLSL
  }
 }
}
