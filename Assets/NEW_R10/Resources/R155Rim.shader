Shader "VRRacing/R155/Rims"
{
 Properties {
  [NoScaleOffset] _R175Mould("Letterpress and compound",2D)="gray" {}
  [HideInInspector] _R175Use("Bedding, wheel load, atlas, LOD",Vector)=(.095,1,0,0)
  _Gallery("Indoor",Float)=0
  _Bay("Gallery bay",Float)=0
  _Finish("Stock / silver / carbon / bronze",Float)=0
  _Caliper("Red / yellow / blue / orange",Float)=0
  [HideInInspector] _R156Patch("Local ground plane and squeeze",Vector)=(0,1,0,0)
  [HideInInspector] _R185Shear("Lateral tread deformation",Float)=0
  [HideInInspector] _R156Rotor("Disc heat, radius, flange, speed fade",Vector)=(0,.18,.235,0)
 }
 SubShader {
  Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" "RenderType"="Opaque" }
  Pass {
   Cull Back ZWrite On
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_instancing
   #include "../Shaders/Light.hlsl"
   float4 _R148Bays[12],_R11Wet;
   TEXTURE2D(_R175Mould);SAMPLER(sampler_R175Mould);
   float4 _R144Sky,_R144Source,_R144Edges;
   CBUFFER_START(UnityPerMaterial)
    float _Gallery,_Bay,_Finish,_Caliper;
    float4 _R156Patch,_R156Rotor,_R175Use;
    float _R185Shear;
   CBUFFER_END

   struct A {
    float4 p:POSITION;float3 n:NORMAL;half4 c:COLOR;float2 uv:TEXCOORD0;
    UNITY_VERTEX_INPUT_INSTANCE_ID
   };
   struct V {
    float4 pos:SV_POSITION;float3 ws:TEXCOORD0;float3 n:TEXCOORD1;
    half4 color:TEXCOORD2;float3 local:TEXCOORD3;half2 uv:TEXCOORD4;
    UNITY_VERTEX_OUTPUT_STEREO
   };
   V vert(A i){
    V o;UNITY_SETUP_INSTANCE_ID(i);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    float3 p=i.p.xyz,normal=i.n;
    half3 dye=i.c.rgb*i.c.rgb;
    int kind=(int)(i.uv.x+.5);
    // Rubber only. Texture coordinates stay on the original carcass while
    // successive tread blocks pass through the stationary contact patch.
    [branch] if((kind==3||kind==4)&&_R156Patch.w>.000001){
     float3 plane=_R156Patch.xyz;
     float d=_R156Patch.w;
     float radius=length(p.yz);
     float down=-dot(p.yz,plane.yz)/max(.1,radius);
     // Local tyre shoulder follows both load and camber. The bead stays
     // clamped at the flange. Do not squeeze the wheel or brake hardware.
     float load=saturate(.55*_R175Use.y);
     float patch=smoothstep(.869-.124*load,.986-.015*load,down);
     float crown=lerp(_R156Rotor.z,.310,.63);
     float wall=smoothstep(_R156Rotor.z+.002,crown,radius)*(1-smoothstep(.297,.320,radius));
     float sideLoad=saturate(.5+sign(p.x)*plane.x*1.83);
     float bulge=patch*wall*(1.1-.2*sideLoad);
     p.x+=sign(p.x)*min(.0085,.38*d)*bulge;
     // Preserve the three recessed water channels even along the flat patch.
     float channel=abs(p.x)<.071 && radius>.319 ? max(0,.325-radius):0;
     // NEW R14.45. Keep the bead fixed. Shear along the ground tangent
     // so the leaning tyre still touches the same plane. Preserve channel
     // membership and local UVs as the tread translates under side load.
     float invPlane=rcp(max(.22,dot(plane.yz,plane.yz)));
     float invWall=rcp(max(.04,.316-_R156Rotor.z));
     float radial=saturate((radius-_R156Rotor.z-.002)*invWall);
     float amplitude=_R185Shear*patch;
     float dx=amplitude*radial*radial*(3-2*radial);
     normal.yz-=p.yz*(normal.x*amplitude*6*radial*(1-radial)*invWall/max(.1,radius));
     p.x+=dx;
     p.yz-=plane.yz*(dx*plane.x*invPlane);
     float overlap=d-.325-dot(p,plane)+channel;
     float softness=.0012+.00068*load;
     float ease=max(0,softness-abs(overlap));
     float lift=max(0,overlap)+ease*ease/(4*softness);
     p.yz+=plane.yz*(max(lift,.13*d*bulge)*invPlane);
     float flatten=smoothstep(-softness,.0047,overlap)*smoothstep(.299,.323,radius);
     normal=lerp(normal,-plane,flatten*.95);
     normal.yz+=plane.yz*bulge*clamp((radius-crown)*16,-.24,.3)*d/.012;
     float clearance=dot(p,plane)+.325-d;
     dye*=1-.34*(1-smoothstep(.002,.035,clearance))-.12*patch;
    }
    o.ws=TransformObjectToWorld(p);o.pos=TransformWorldToHClip(o.ws);
    o.n=TransformObjectToWorldNormal(normal);o.local=i.p.xyz;
    o.uv=i.uv;
    if(_Finish>.5 && (kind==1||kind==2||kind==8)){
     half3 colour=_Finish<1.5?half3(.68,.73,.79):_Finish<2.5?half3(.049,.057,.071):half3(.47,.265,.107);
     if(kind==1)dye=colour;
     if(kind==2)dye=lerp(dye,colour,.43);
     if(kind==8)dye=lerp(dye,colour*.24,.61);
    }
    if(kind==6)dye=_Caliper<.5?half3(.93,.037,.021):_Caliper<1.5?half3(1,.64,.017):
                          _Caliper<2.5?half3(.026,.22,.92):half3(1,.21,.013);
    o.color=half4(dye,i.c.a);
    return o;
   }

   half4 frag(V i):SV_Target {
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    float3 n=SafeNormalize(i.n),v=GetWorldSpaceNormalizeViewDir(i.ws),r=reflect(-v,n);
    half3 pigment=i.color.rgb;
    half gloss=i.color.a,ao=i.uv.y;
    half type=i.uv.x;
    bool tyre=type>2.5 && type<4.5;
    float radius=length(i.local.yz);
    float width=abs(i.local.x);
    // Use the spatial pixel footprint before wrapping polar coordinates. This
    // keeps the sidewall and the drilled track stable in oblique stereo views.
    float pixel=max(.00003,max(length(ddx(i.local)),length(ddy(i.local))));
    float nearby=1-smoothstep(.002,.009,pixel);
    float fine=1-smoothstep(.00045,.0027,pixel);
    float fidelity=1-smoothstep(1.0,2.0,_R175Use.w);
    float detailed=nearby*fidelity;
    float wet=_Gallery>.5?0:saturate(_R11Wet.y);
    float use=saturate(_R175Use.x);
    float relief=0;
    float satin=0;
    half3 radiant=0;
    half specMask=1;
    float motion=1-_R156Rotor.w;
    [branch] if(tyre && nearby>0){
     float angle=atan2(i.local.z,i.local.y)*.159154943;
     // Resolve the two gradient channels in a rotating tyre frame.
     float2 radial=i.local.yz/max(.01,radius);
     float hand=sign(i.local.x);
     float3 tangentWS=TransformObjectToWorldDir(float3(0,-radial.y,radial.x)*hand);
     // Radial relief lies in the sidewall plane. Across the crown use
     // the axle instead, since its radial direction is already the normal.
     float3 radialWS=TransformObjectToWorldDir(type<3.5?float3(0,radial):float3(1,0,0));
     float2 distortion=0;
     [branch] if(fine*detailed*motion*_R175Use.z>.002){
      // Continuous at the angle wrap: eleven repetitions per revolution.
      // NEW R14.42. The tread crosses the crown, so radial projection
      // would stretch one grain row over the full width of a flat block.
      float mould182=type<3.5?(radius+.22*width):i.local.x*.86+radius*.14;
      float2 uv=float2(angle*11,mould182*3.8);
      float level=clamp(log2(pixel*1830),0,4);
      float grit=SAMPLE_TEXTURE2D_LOD(_R175Mould,sampler_R175Mould,uv,level).a-.5;
      float nib=SAMPLE_TEXTURE2D_LOD(_R175Mould,sampler_R175Mould,uv.yx*float2(1.93,2),level+.72).a-.5;
      float fineWeight=fine*detailed*motion;
      float pore182=smoothstep(.12,.34,-grit-.53*nib);
      pigment*=1+fineWeight*(.55*grit+.36*nib-.18*pore182);
      gloss-=.049*pore182*fineWeight;
      gloss+=fineWeight*(.16*grit-.1*nib);
      distortion=float2(grit,nib)*(.18*fineWeight);
     }
     if(type<3.5){
      // Four sectors read in the outward direction on each handed wheel.
      // The vehicle name row follows the car even after a rim swap.
      float height=.304-_R156Rotor.z;
      float wall=(radius-_R156Rotor.z)/height;
      float rings=abs(frac((radius-.286)*202)-.5);
      float rib=1-smoothstep(.055,.15+pixel*50,rings);
      float cords=min(abs(wall-.29),abs(wall-.83))*height;
      float bead=1-smoothstep(.00058,.00135+pixel,cords);
      float phase=angle*hand;
      float quarter=round(phase*4);
      float row=abs(quarter)>1.5?1+_Bay:quarter<-.5?13:quarter>.5?14:0;
      float h=min(.043,.625*height)*(abs(quarter)==1?.74:1);
      float arc=(phase-.25*quarter)*(6.2831853*radius);
      float2 uv=float2(arc/(8*h),(wall-.55)*height/h)+.5;
      float stamp=detailed*motion*_R175Use.z*(1-smoothstep(.083,.212,pixel/h));
      [branch] if(stamp>.001&&all(uv>.004)&&all(uv<.996)){
       uv.y=(uv.y+row)*.0625;
       float mip=clamp(log2(pixel*30/h),0,2.4);
       float3 mark=SAMPLE_TEXTURE2D_LOD(_R175Mould,sampler_R175Mould,uv,mip).rgb;
       relief=mark.r*stamp;
       distortion+=(mark.gb-.5)*(.84*stamp);
      }
      float divider=abs(abs(phase-quarter*.25)-.097);
      float marker=(1-smoothstep(.0006,.00158+pixel/radius,divider))*
                   (1-smoothstep(.03,.14,abs(wall-.55)))*motion;
      // A bead tucked below the flange, a low satin shoulder, and
      // 72 small vent witnesses around the mould. Pitch closes at +/- pi.
      float clamped182=1-smoothstep(.001,.008,radius-_R156Rotor.z);
      float satin182=smoothstep(.67,.84,wall)*(1-smoothstep(.91,1.08,wall));
      pigment*=1+nearby*(.23*bead+.45*marker-.39*clamped182+.075*satin182)-fine*.13*rib;
      gloss+=nearby*(.032*satin182-.04*clamped182);
      float fineWeight182=fine*detailed*motion;
      [branch] if(fineWeight182>.002){
       float2 dot182=float2((frac(phase*72+.5)-.5)*radius*.08726646,radius-.300);
       float vent182=1-smoothstep(.00038,.00097+pixel*.51,length(dot182));
       float pit182=vent182*fineWeight182*(.001/(.001+pixel*.51));
       pigment*=1-.41*pit182;
       distortion+=dot182*(pit182*129);
      }
      pigment+=float3(.026,.027,.028)*relief;
      gloss+=nearby*.066*bead+.105*relief;
     }else{
      float shoulder=smoothstep(.076,.121,width);
      float lane=floor((width+.0255)/.051);
      float phase=angle*46+width*5.3+.32*lane+shoulder*.24;
      float block=abs(frac(phase)-.5);
      float cut=1-smoothstep(.042,.083+pixel*10,block);
      float crossCut=abs(frac(angle*92-width*6.9)-.5);
      float sipe=1-smoothstep(.025,.083+pixel*21,crossCut);
      // Rubber burnishes on the high lands and stays matte down in the
      // three recessed drains. Preserve that separation at high RPM.
      float land182=smoothstep(.320,.3248,radius)*(1-shoulder);
      float scrub182=land182*saturate(.40+.36*_R175Use.y);
      pigment*=1+nearby*lerp(-.032,.06-.65*cut,motion)-motion*fine*sipe*.28
                +detailed*(.13*scrub182-.09*(1-land182));
      gloss+=detailed*.064*scrub182;
      gloss*=1-.67*cut*nearby*motion;
      // The centre grooves are in the mesh. Only add the mould cut
      // normal to the blocks, leaving their water channels intact.
      float groove=frac(phase)-.5;
      distortion.x+=.103*sign(groove)*cut*(1-cut)*motion*detailed;
     }
     float water=wet*nearby*(type<3.5?.52:1);
     pigment*=1-.29*water;
     gloss+=.108*water;
     n=SafeNormalize(n+tangentWS*distortion.x+radialWS*distortion.y);
     r=reflect(-v,n);
    }
    [branch] if(type>4.5 && type<5.5){
     float outer=_R156Rotor.y;
     // R155RimData and both R174Rims LODs all stop 3 mm inside the
     // nominal disc radius. Fit both limits of the actual annular face.
     float sweep182=outer*.41-.003;
     float track=saturate((radius-outer*.59)/sweep182);
     float edge=1-smoothstep(.0,.115,min(track,1-track));
     float heat=_R156Rotor.x;
     // The outer swept band warms first. A narrow bronze temper line spreads
     // to a violet tint before the hottest part begins to radiate.
     float annulus=1-smoothstep(.19,.55,abs(track-.62));
     float warm=heat*(.62+.38*annulus);
     float bore=0;
     [branch] if(nearby>0){
      float angle=atan2(i.local.z,i.local.y)*.159154943;
      float ringSpacing=(outer*.41-.016)/3;
      float row=(radius-outer*.59-.008)/ringSpacing;
      float cell=floor(row+.5);
      float2 offsets=float2((frac(angle*26+.16*cell+.018*cell*cell)-.5)*radius*.24166,
                            (row-cell)*ringSpacing);
      float dist=length(offsets);
      float drill=1-smoothstep(.00215,.0030+pixel*.56,dist);
      float bevel=1-smoothstep(.00034,.00095+pixel*.42,abs(dist-.00345));
      float limit=step(0,cell)*step(cell,3);
      bore=nearby*limit*lerp(.027,drill,motion);
      pigment*=1+nearby*motion*limit*bevel*(.20+.12*offsets.y/.004)-.93*bore;
      specMask=1-.955*bore;
      // A polished pad path, scoring and a cooler unwiped peripheral lip.
      // The bedding parameter integrates each rotor's own brake work.
      float pad=smoothstep(.018,.135,track)*(1-smoothstep(.88,.986,track));
      // NEW R14.42. Two grooves on the swept face, each referenced to
      // the actual pad width. Fade before they pass the spatial Nyquist
      // limit. These are rings and stay put even as the drilled holes spin.
      float band182=min(abs(track-.367),abs(track-.752))*sweep182;
      float width182=.00057+pixel*.58;
      float groove182=saturate(1-band182/width182)*(.00057/width182)*fine*(.53+.47*use);
      float scoring=sin(radius*2698+sin(radius*423)*1.8)*(1-smoothstep(.00041,.00113,pixel));
      float finePass=sin(radius*5960+scoring*.34)*(1-smoothstep(.00017,.00052,pixel));
      float trackWear=sin(radius*735+sin(radius*73))*(1-smoothstep(.0016,.00385,pixel));
      float scratches=(.122*scoring+.067*finePass)*(.73+use);
      float runout=sin(angle*18.8495559+track*3)*motion;
      float wear=pad*use;
      pigment*=1+nearby*(.057*trackWear+pad*.107-.137*(1-pad))+
               detailed*(scratches+.122*wear+.076*runout*wear);
      pigment*=lerp(float3(1,1,1),float3(.84,.70,.57),use*(1-pad)*.79);
      gloss+=detailed*(.11*pad+scratches*.49+.097*wear-.074*(1-pad));
      // Dark transfer film accumulates unevenly inside the swept track.
      // The two corroded lips meet the brighter metal along a fine ridge.
      float lip182=min(abs(track-.075),abs(track-.942))*sweep182;
      float rim182=saturate(1-lip182/(.0013+pixel*.48))*fine;
      float deposit182=saturate(.46-.48*trackWear+.18*runout)*wear;
      pigment*=1+detailed*(.19*rim182-.30*groove182-.17*deposit182);
      gloss+=detailed*(.057*rim182-.141*groove182-.082*deposit182);
      satin=pad*specMask*nearby*(1-.49*groove182);
     }
     pigment*=1-.32*edge;
     pigment*=lerp(half3(1,1,1),half3(1.19,.81,.52),smoothstep(.045,.30,warm));
     pigment*=lerp(half3(1,1,1),half3(.76,.75,1.53),smoothstep(.29,.55,warm));
     radiant=half3(1,.102,.013)*smoothstep(.38,.96,warm)*(.81+.57*annulus)*specMask;
     radiant+=half3(.51,.24,.027)*smoothstep(.78,1,warm)*specMask;
    }
    // Preserve the authored spoke colour under a brushed clear finish.
    bool alloy=(type>.5&&type<2.5)||(type>7.5&&type<8.5);
    float face=smoothstep(.073,.116,width);
    [branch] if(alloy&&nearby>0){
     float lathe=sin(radius*1991+width*711)*(1-smoothstep(.00039,.00165,pixel));
     float shoulder=1-smoothstep(.0013,.0054+pixel,abs(radius-_R156Rotor.z+.004));
     float polish=nearby*(.63+.31*face);
     float dust=use*(1-face*.82)*smoothstep(.056,.105,radius);
     pigment*=1+.067*lathe*detailed-.32*dust;
     gloss+=polish*(.085+.061*shoulder+.039*lathe)-.124*dust;
     satin=polish*(type<1.5?1:.7);
    }
    gloss=clamp(gloss,.02,.965);
    half3 sky,key;
    float3 dir;
    half strip;
    if(_Gallery>.5){
     float4 bay=_R148Bays[clamp((int)round(_Bay),0,11)];
     dir=SafeNormalize(bay.xyz+float3(0,3.6,-1)-i.ws);
     sky=half3(.47,.54,.64)*(.7+.53*bay.w);
     key=half3(1,.918,.816)*(.45+.83*bay.w);
     strip=exp2(-64*abs(abs(r.y+.11*r.z)-.49))+.37*exp2(-41*abs(r.y-.18));
    }else{
     Light sun=GetMainLight();
     dir=sun.direction;
     sky=lerp(R10Night(),_R144Sky.rgb,_R144Edges.w);
     key=lerp(min(sun.color,1.5)*R10Night(),_R144Source.rgb,_R144Edges.w);
     strip=exp2(-29*abs(r.y-.17))*.66;
    }
    half fres=Pow4(1-saturate(dot(n,v)));
    half facing=saturate(dot(n,dir));
    half3 lit=pigment*(sky*(.45+.22*n.y)+key*(.1+.54*facing));
    half flash=exp2((saturate(dot(r,dir))-1)*lerp(18,114,gloss));
    half metal=gloss*gloss;
    half3 env=sky*(.27+.24*r.y+.23*fres+1.24*strip);
    [branch] if(_Gallery<.5 && gloss>.44){
     env=env*.51+.68*R10Env(r,lerp(3.8,1.2,gloss))*sky;
    }
    lit+=(env*(.004+.218*metal)+key*flash*(.005+.33*metal))*specMask;
    [branch] if(satin>.001){
     float2 axis=i.local.yz/max(.002,radius);
     float3 brush=TransformObjectToWorldDir(float3(0,-axis.y,axis.x));
     float3 bisector=SafeNormalize(dir+v);
     float streak=dot(brush,bisector);
     float anis=exp2(-28*(1-saturate(dot(n,bisector)))-61*streak*streak);
     float3 dye=alloy?lerp(float3(.80,.84,.90),pigment,.52):float3(.56,.57,.59);
     float3 polish=sky*(.072+.107*fres+.269*strip)+key*(.054*flash+.24*anis);
     // Narrow strip and broad softbox are in world space, even at rest.
     if(_Gallery>.5){
      float band=r.y+.18*r.x-.06*r.z;
      float box=1-smoothstep(.031,.089,abs(abs(band)-.36));
      polish+=key*box*.176+sky*(.087+.073*r.y);
     }
     lit+=polish*dye*(satin*(.38+.62*gloss));
    }
    lit+=relief*(sky*.008+key*.018*facing);
    if(tyre)lit*=1-.24*smoothstep(.34,.94,n.y);
    lit*=ao*(.9+.1*n.y);
    lit+=radiant;
    return half4(lit/(1+.28*lit),1);
   }
   ENDHLSL
  }
 }
}
