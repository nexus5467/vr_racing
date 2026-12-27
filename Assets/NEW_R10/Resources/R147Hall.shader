Shader "VRRacing/NEW_R147/HarbourGallery"
{
 SubShader{
  Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" "DisableBatching"="True"}
  Pass{
   Cull Off ZWrite On
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex vert
   #pragma multi_compile_local _ _R176_SURVEY
   #pragma fragment frag
   #pragma multi_compile_instancing
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #ifdef _R176_SURVEY
   float4 _R176Observer;
   float _R176Face, _R176LightPower;
   #endif
   struct SurfaceIn {
    float4 pos:POSITION;float3 normal:NORMAL;float2 uv:TEXCOORD0;
    UNITY_VERTEX_INPUT_INSTANCE_ID
   };
   struct Surface {
    float4 clip:SV_POSITION;float3 p:TEXCOORD0;float3 n:TEXCOORD1;float k:TEXCOORD2;
    UNITY_VERTEX_OUTPUT_STEREO
   };
   Surface vert(SurfaceIn v){
    Surface o;UNITY_SETUP_INSTANCE_ID(v);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    #if defined(_R176_SURVEY)
    float3 rel=TransformObjectToWorld(v.pos.xyz)-_R176Observer.xyz;
    float3 d=_R176Face<1.5?rel.zyx:(_R176Face<3.5?rel.xzy:rel);
    d.z*=frac(.5*_R176Face)>.25?-1:1;
    #if UNITY_UV_STARTS_AT_TOP
    d.y=-d.y;
    #endif
    #if UNITY_REVERSED_Z
    o.clip=float4(d.xy*.872,.05,d.z);
    #else
    o.clip=float4(d.xy*.872,d.z-.10,d.z);
    #endif
    #else
    o.clip=TransformObjectToHClip(v.pos.xyz);
    #endif
    o.p=v.pos.xyz;
    o.n=v.normal;o.k=v.uv.x;
    return o;
   }
   float hash(float2 p){
    float3 q=frac(p.xyx*float3(.1031,.103,.0973));
    q+=dot(q,q.yzx+33.33);
    return frac((q.x+q.y)*q.z);
   }
   float noise(float2 p){
    float2 cell=floor(p),u=frac(p);u=u*u*(3-2*u);
    return lerp(lerp(hash(cell),hash(cell+float2(1,0)),u.x),
                lerp(hash(cell+float2(0,1)),hash(cell+1),u.x),u.y);
   }
   float boxDistance(float2 uv,float2 extent,float corner){
    float2 q=abs(uv)-extent+corner;
    return length(max(q,0))+min(0,max(q.x,q.y))-corner;
   }
   float3 sky(float3 ray){
    float h=saturate(ray.y);
    float3 horizon=lerp(float3(.095,.175,.342),float3(.255,.136,.17),
                           saturate(.55+.5*ray.z-.44*ray.x));
    float3 c=lerp(float3(.009,.026,.083),horizon,exp2(-9*h));
    c=lerp(c,float3(.002,.006,.028),smoothstep(.19,.85,h));
    float3 moon=normalize(float3(-.87,.348,.42));
    float delta=length(ray-moon);
    c+=float3(.28,.61,1)*(.53*exp2(-18*delta)+.12*exp2(-6*delta));
    c+=float3(.73,.84,1)*(1-smoothstep(.026,.027,delta));
    float2 uv=ray.xz/(.57+h)*172;
    float twinkle=hash(floor(uv));
    float blur=length(fwidth(uv));
    float stars=smoothstep(.985,.999,twinkle)*(1-smoothstep(.015,.145+blur,length(frac(uv)-.5)));
    c+=float3(.44,.63,.79)*stars*smoothstep(.145,.412,h)*(1-smoothstep(.37,1.12,blur));
    return c;
   }
   float4 _R148Bays[12];
   TEXTURE2D(_R173Stone);SAMPLER(sampler_R173Stone);
   float4 _R173Area;
   float4 _R175Capture;
   float4 _R165Dyes[12];
   float4 _R151Wheels[12];
   float4 _R151DoorSegment, _R151Swing;
   float4 _R148Welcome;
   float4 _R158Guest,_R158Marker,_R158Sill;
   int station(float2 xz){
    return 2*(int)clamp(floor(xz.y/6+.5),0,5)+(xz.x>=0?1:0);
   }
   float2 localAxes(float2 d,float side){
    return float2(-.374607*d.x+.927184*side*d.y,-.927184*side*d.x-.374607*d.y);
   }
   // Each row carries the longitudinal offset and half spacing of the
   // two front and two rear lamps. Distances in stand coordinates.
   static const float4 pairSpacing[12]={
    float4(1.92,.727,2.14,.638),float4(2.26,.626,2.32,.43),float4(1.83,.68,1.91,.602),
    float4(1.72,.69,2.20,.601),float4(1.91,.51,1.95,.616),float4(1.85,.685,2.02,.69),
    float4(1.96,.65,2.20,.61),float4(1.75,.69,2.17,.601),float4(1.96,.65,2.20,.61),
    float4(1.94,.487,2.01,.552),float4(2.03,.535,2.15,.677),float4(2.15,.516,2.08,.767)};
   float3 welcomeLight(float2 q,float3 view){
    int index=clamp((int)round(_R148Welcome.x),0,11);
    float4 fixture=_R148Bays[index];
    float s=fixture.x>=0?1:-1;
    float2 local=localAxes(q-fixture.xz,s);
    float4 fit=pairSpacing[index];
    bool nose=local.y>0;
    float2 lamp=nose?fit.xy:fit.zw;
    float reach=abs(local.y)-lamp.x;
    float gate=smoothstep(-.12,.35,reach);
    float lateral=abs(local.x);
    float dx=lateral-lamp.y;
    float spread=max(.17,.244+.245*reach);
    float beam=gate*exp2(-1.52*dx*dx/(spread*spread))*(1-smoothstep(.94,3.82,reach));
    float2 side=float2((lateral-1.19)*3.18,(local.y-.03)*1.45);
    float puddle=exp2(-dot(side,side));
    // Project the mirrored emitting surfaces into the rough stone, using
    // the actual eye position. The grazing streak stays on the viewer's
    // side of the car and disappears behind the cutoff of the rear apron.
    float2 slope=localAxes(-view.xz,s)/max(.15,view.y);
    float2 hit=local+slope*(nose?.665:.805);
    float2 spec=(abs(hit)-lamp.yx)*float2(2.6,1.16);
    float reflection=exp2(-dot(spec,spec))*gate;
    float2 delta=float2(dx,(reach-.29)*.71);
    float halo=exp2(-dot(delta,delta)*4.7)*gate;
    float3 direct=nose?float3(.084,.139,.198)*beam:
                         float3(.097,.003,.002)*(.53*halo+.22*beam);
    float3 mirror=nose?float3(.24,.335,.476):float3(.38,.011,.007);
    float3 turn=float3(.204,.067,.008)*(halo+.74*reflection);
    return (direct+mirror*reflection+float3(.046,.062,.079)*puddle)*_R148Welcome.z+turn*_R148Welcome.y;
   }
   // Analytic coverage for trims narrower than a pixel, including grazing views.
   float trimAA(float d,float width,float footprint){
    return min(saturate((width+footprint-abs(d))*(.5/footprint)),width/footprint);
   }
   float3 stone(float3 p,float3 view){
    float2 q=p.xz;
    float ax=abs(p.x);
    float2 deriv=max(fwidth(q),.00025);
    float pixel=max(deriv.x,deriv.y);
    float feather=deriv.x*.58;
    // Low frequency dye variation, and fibres/aggregate that disappear before aliasing.
    float cloud=(noise(q*float2(2.3,3.7))-.5)*(1-smoothstep(.07,.24,pixel));
    float fleck=(hash(floor(q*134))-.5)*(1-smoothstep(.002,.008,pixel));
    float3 brass=float3(.255,.133,.048);
    float central=1-smoothstep(1.314-feather,1.314+feather,ax);
    float3 floorTone=0;
    [branch] if(central>.001){
     float2 weave=q*float2(63,87);
     weave.y+=abs(frac(q.x*2.8)-.5)*1.83;
     float2 pile=cos(weave*6.2831853)*(1-smoothstep(.18,.53,deriv*float2(63,87)));
     float nap=1+.25*cloud+.32*fleck+.072*pile.x+.081*pile.y;
     float border=1-smoothstep(.97,1.23,ax);
     float skylight=.5+.5*cos(q.y*1.0472);
     floorTone=lerp(float3(.004,.009,.015),float3(.008,.021,.033),border)*nap;
     floorTone+=float3(.005,.008,.011)*(.24+.76*skylight)*(1-.48*ax);
     // A continuous guide along the brass aisle, brought up once at entry.
     // Each pair responds to the brighter stand, independent of the eye.
     float aisle=1-smoothstep(1.55,2.99,abs(q.y-6*clamp(floor(q.y/6+.5),0,5)));
     int row=2*(int)clamp(floor(q.y/6+.5),0,5);
     float active=max(_R148Bays[row].w,_R148Bays[row+1].w)*aisle;
     float wave=1-smoothstep(0,7.8,abs(q.y-lerp(-8,42,_R158Guest.x)));
     float ribbon=.26+.43*_R158Guest.x+.72*active+.7*wave;
     floorTone+=float3(.014,.055,.065)*ribbon*exp2(-abs(ax-1.188)*6.4);
     floorTone+=float3(.039,.146,.157)*ribbon*trimAA(ax-1.187,.012,feather);
     floorTone=lerp(floorTone,brass*(.72+.61*ribbon),trimAA(ax-1.252,.009,feather));
    }
    [branch] if(central<.999){
     int index=station(q);
     float4 fixture=_R148Bays[index];
     float level=saturate(fixture.w);
     float side=p.x>=0?1:-1;
     float2 coord=localAxes(q-fixture.xz,side).yx;
     float edge=boxDistance(coord,float2(2.84,1.498),.685);
     float aa=max(.0005,.54*dot(deriv,float2(.84,.84)));
     float inlay=1-smoothstep(-aa,aa,edge);

     float2 size=float2(1.214,1.50);
     float2 tile=q/size;
     float slab=hash(floor(tile))-.5;
     float2 seams=abs(frac(tile+.5)-.5)*size;
     float grout=max(trimAA(seams.x,.0028,.55*deriv.x),trimAA(seams.y,.0028,.55*deriv.y));
     float bevel=max(trimAA(seams.x-.005,.0017,.55*deriv.x),trimAA(seams.y-.005,.0017,.55*deriv.y));
     float mineral=(hash(floor(q*39+cloud))-.5)*(1-smoothstep(.006,.025,pixel));
     float rough=cloud*.23+mineral*.21+fleck*.28;
     float3 slate=float3(.014,.021,.035)*(1+.17*slab+rough+.13*bevel-.47*grout);
     float3 podium=float3(.038,.046,.061)*(1+.57*rough);
     float wash=exp2(-abs(coord.y)*1.9)*(1-smoothstep(1.96,2.61,abs(coord.x)));
     podium*=1-.11*wash;
     float3 surface=lerp(slate,podium,inlay);
     // The six downlights span two rails. Approximate their combined footprint as
     // a broad lobe along the rails, independent of the shape of the brass trim.
     float2 span=max(abs(coord)-float2(1.34,.42),0)*float2(.50,.65);
     float fade=1-smoothstep(2.26,3,abs(p.z-fixture.z));
     float pool=exp2(-1.75*dot(span,span))*fade;
     float window=smoothstep(5.2,10.1,ax)*(.81+.19*cos(p.z*1.0472));
     float warm=exp2(-abs(ax-9.94)*3.23);
     float3 direct=float3(.95,.93,.91)+float3(.46,.66,1)*window*1.23;
     float3 keyTint=lerp(float3(.67,.79,1),float3(1,.90,.75),smoothstep(.17,.85,level));
     float2 pair=abs(coord)-float2(1.515,.630);
     float projected=exp2(-dot(pair*pair,float2(1.37,1.86)));
     direct+=keyTint*(pool*(.75+3.24*level+.18*_R158Guest.x)+projected*fade*(.24+.59*level));
     // A diffused second footprint follows the car axis, clear of the aisle.
     float2 wideBand=float2(max(abs(coord.x)-1.29,0),abs(coord.y)-1.46);
     direct+=float3(.16,.36,.52)*exp2(-dot(wideBand,wideBand)*3.5)*level*fade;
     direct+=float3(1,.56,.25)*warm*1.34;
     // Falloff from the actual shoulder strips. A lighter apron beside
     // each tyre breaks up the pool without lifting the contact shadow.
     float railDist=abs(abs(coord.y)-1.5);
     float skirt=exp2(-railDist*railDist*2.32)*fade*(1-smoothstep(1.34,2.69,abs(coord.x)));
     float3 foil=coord.y<0?float3(.97,.653,.353):float3(.365,.659,1);
     direct+=foil*skirt*(.48+.99*level);
     float3 lit=surface*direct;
     float3 metal=brass*(.53+.27*direct+.29*(1-saturate(view.y)));
     lit=lerp(lit,metal,trimAA(edge,.017,aa));
     lit=lerp(lit,float3(.21,.57,.635),(.19+.72*level)*trimAA(edge+.057,.008,aa));
     float rimGlow=exp2(-abs(edge+.057)*10.7);
     lit+=float3(.013,.061,.069)*rimGlow*level;

     // Trace a single reflected ray to the light plane. Broad rough lobes on the
     // satin podium and a finer, brighter reflection on polished stone.
     float3 ray=reflect(-view,float3(0,1,0));
     float2 ceiling=q+ray.xz*(4.825/max(.04,ray.y));
     float4 reflLamp=_R148Bays[station(ceiling)];
     float2 footprint=localAxes(ceiling-reflLamp.xz,ceiling.x>=0?1:-1).yx;
     float tube=abs(boxDistance(footprint,float2(2.566,1.18),.618));
     float blur=.145+.168*inlay+.123*(1-view.y)+pixel;
     float reflected=exp2(-tube/blur)*(.18+.74*reflLamp.w);
     reflected*=1-smoothstep(2.46,3,abs(ceiling.y-reflLamp.z));
     float sideGlass=exp2(-abs(abs(ceiling.x)-10.1)*.75)*(1-smoothstep(20,23,abs(ceiling.y-14)));
     float2 soffit=q+(ceiling-q)*1.49;
     float cove=exp2(-abs(abs(soffit.x)-2.5)*2.62)*(1-smoothstep(20,23,abs(soffit.y-14)));
     float2 rail=q+ray.xz*(3.55/max(.04,ray.y));
     float4 origin=_R148Bays[station(rail)];
     float2 uv=localAxes(rail-origin.xz,rail.x>=0?1:-1);
     float strip=exp2(-abs(abs(uv.x)-1.5)/(.14+blur))*(1-smoothstep(1.56,2.19,abs(uv.y)));
     float3 glow=lerp(float3(1,.876,.734),float3(.728,.882,1),step(0,uv.x));
     float3 spec=glow*strip*(.039+.103*origin.w)+float3(.196,.183,.169)*reflected+float3(.018,.039,.069)*sideGlass
                +float3(.023,.013,.006)*cove;
     lit+=spec*(1-.55*inlay-.29*grout-.53*rough)*(1-smoothstep(.08,.42,pixel));
     lit=lerp(lit,float3(.321,.414,.426),.67*trimAA(ax-1.335,.015,feather));
     float marker=trimAA(ax-1.449,.038,feather)*trimAA(coord.y,.317,aa);
     lit=lerp(lit,float3(.063,.368,.449)*(.6+level),marker*.86);

     // Chassis penumbra, then tighter footprints at the front/rear axle positions.
     float len=index==4||index==9?1.74:index==11?1.98:1.934;
     float4 tracks=_R151Wheels[index];
     float2 axle=coord.x>0?tracks.xy:tracks.zw;
     float shadow=boxDistance(coord,float2(len,(tracks.x+tracks.z)*.5),.382);
     // Long contact beneath the subframe, a feathered undertray, and
     // two falls from the opposed softbox rails. Dimensions follow each axle.
     float2 floorExt=float2(max(1.4,.5*(tracks.y+tracks.w)+.465),.5*(tracks.x+tracks.z)+.026);
     float chassis177=boxDistance(coord-float2((tracks.y-tracks.w)*.5,0),floorExt,.308);
     float occlusion=.55*(1-smoothstep(-.225,.275,chassis177))+.21*(1-smoothstep(-.245,.68,shadow));
     float under=exp2(-abs(chassis177+.14)*4.28);
     float blob=1-smoothstep(-.32,.22,boxDistance(coord,float2(1.31,.626),.32));
     occlusion=saturate(occlusion+.10*under+.095*blob);
     float2 wheel=abs(coord)-axle.yx;
     float2 d=wheel*float2(4.4,5.02);
     float2 toe=max(abs(wheel)-float2(.036,.079),0);
     // Soft undertray bounce, compressed tread patch and a tighter sidewall penumbra.
     float treadEdge=boxDistance(wheel,float2(.080,.108),.044);
     float ambient=exp2(-dot(d,d)*.71);
     float tread=exp2(-dot(wheel*wheel,float2(64,35)));
     float axleShadow=exp2(-dot(wheel*wheel,float2(6.1,8.3)));
     float contact=.405*ambient+.22*exp2(-dot(toe,toe)*72)
                  +.367*(1-smoothstep(-.016,.029+min(.04,pixel),treadEdge));
     float sill175=exp2(-abs(shadow+.055)*10)*saturate(1.6-abs(coord.x)*.67);
     float sillLine=exp2(-abs(shadow-.023)*13)*smoothstep(.21,.86,abs(coord.y));
     occlusion=1-(1-occlusion)*(1-.21*sill175-.105*sillLine)*(1-.31*axleShadow);
     float patchWidth=lerp(.098,.142,saturate((axle.x-.60)*3.2));
     float shoulder=boxDistance(wheel,float2(.102,patchWidth),.061);
     float tyreShade=1-smoothstep(-.024,.084+min(.03,pixel),shoulder);
     contact=1-(1-contact)*(1-.48*tread)*(1-.58*tyreShade);
     // Trace the reflected sight line through the lower body and wheel
     // envelopes in the stand frame. This is a rough stone reflection,
     // not another scene render. Its tint follows the workshop preview.
     float2 slope=localAxes(-view.xz,side).yx/max(.155,view.y);
     float2 lower=coord+slope*.34;
     float2 upper=coord+slope*.76;
     float blurSize=.11+min(.32,pixel*2.9);
     float halfBody=.105+(tracks.x+tracks.z)*.5;
     float lowerEdge=boxDistance(lower,float2(len+.106,halfBody),.34);
     float upperEdge=boxDistance(upper,float2(len+.056,halfBody-.048),.46);
     float door=(1-smoothstep(-blurSize,.115+blurSize,lowerEdge));
     float arch=(1-smoothstep(-blurSize,.123+blurSize,upperEdge));
     float2 tyreAt=abs(lower)-(lower.x>0?tracks.xy:tracks.zw).yx;
     float tyres=exp2(-dot(tyreAt*tyreAt,float2(11,7)));
     float energy=fade*(1-smoothstep(.039,.181,pixel))*smoothstep(.086,.32,view.y);
     float reflectedBody=(.62*door+.38*arch)*energy;
     float3 dye=saturate(_R165Dyes[index].rgb);
     float skirtLine=exp2(-abs(upperEdge)*7.6)*energy;
     float3 reflection=dye*(.29+.41*level)+float3(.029,.046,.079);
     float grazing=1-saturate(view.y);
     float gloss=.19+.25*grazing*grazing;
     float3 analytic=lit;
     lit=lerp(lit,reflection,gloss*reflectedBody*(1-.79*tyres));
     lit+=skirtLine*(float3(.018,.028,.039)+dye*.053)*(.59+.41*level);
     lit*=1-.42*tyres*energy;
     // Replace only the painted silhouette, keeping direct lamps, contact shadows and stone grain.
     [branch] if(index==0 && _R173Area.z>.001){
       float2 uv=(q-_R173Area.xy)/float2(7.6,6.4)+.5;
       // Project the reflected point back to the last completed asynchronous
       // capture. A low rocker plane pins tyres; the sill rises into the body.
       // Never blend history across a teleport or a moving door.
       float h=.39*(1-.83*ambient)+.16*smoothstep(.06,.74,shadow);
       float2 hit=q; // q is hall space, slope above is car space
       hit-=view.xz*(h/max(.12,view.y));
       float2 oldFloor=lerp(hit,_R175Capture.xz,h/max(.19,h+_R175Capture.y));
       float2 shift=clamp(oldFloor-q,-.108,.108);
       uv+=shift*(smoothstep(.13,.32,view.y)*_R175Capture.w)/float2(7.6,6.4);
       float mask=saturate(min(.5-abs(uv.x-.5),.5-abs(uv.y-.5))*19);
       if(abs(_R151Swing.x)<.5)mask*=1-saturate(_R151Swing.y);
       float4 rt=SAMPLE_TEXTURE2D_LOD(_R173Stone,sampler_R173Stone,saturate(uv),0);
       float3 pigment=lerp(dye,float3(.64,.011,.018),_R173Area.w);
       float3 radiance=pigment*rt.r*(.74+.44*level)
                    +float3(.92,.95,1)*rt.g*(.44+.56*level)+float3(.18,.22,.27)*rt.b;
       // Broad sheen on sealed concrete, stronger at glancing angles.
       // Keep the inlaid brass lines visible over the reflected image.
       float rs=(.39+.39*grazing*grazing)*(1-.38*grout-.43*inlay);
       rs*=saturate(.95+.19*cloud+.055*fleck);
       float3 bounce=analytic*(1-rs*rt.a)+rs*radiance;
       lit=lerp(lit,bounce,mask*_R173Area.z*fade);
     }
     float lowRake=saturate(1.0-abs(coord.y)*.61);
     float bounceShade=exp2(-3*max(0,shadow))*(.09+.11*level)*lowRake;
     lit*=(1-bounceShade)*(1-occlusion)*(1-contact)*(1-.67*smoothstep(9.42,10.18,ax));
     [branch] if(_R151Swing.y>0 && abs(index-_R151Swing.x)<.5){
      // The shadow follows the yaw of the driver door. Its closest end has a
      // tight penumbra, while the trailing edge receives more reflected light.
      float2 a=_R151DoorSegment.xy,seg=_R151DoorSegment.zw-a;
      float2 rel=q-a;
      float u=saturate(dot(rel,seg)/max(.001,dot(seg,seg)));
      float2 shadowDist=rel-u*seg;
      float r2=dot(shadowDist,shadowDist);
      float density=.374*exp2(-r2*8)+.415*exp2(-r2*42);
      float2 castRel=rel+float2(.062*side,.041)*(.43+.57*u);
      float2 diff=castRel-saturate(dot(castRel,seg)/max(.001,dot(seg,seg)))*seg;
      density+=.141*exp2(-dot(diff,diff)*51);
      lit*=1-_R151Swing.y*density*(1-.21*u);
      // A door-mounted pool sweeps over the floor towards the visitor.
      float2 marker=q-_R158Marker.xz;
      float2 stepLight=localAxes(q-_R158Sill.xz,side);
      stepLight.x-=_R151Swing.z*.49;
      stepLight*=float2(2.38,1.87);
      float open=_R158Sill.w;
      lit+=float3(.195,.119,.061)*exp2(-dot(stepLight,stepLight))*open;
      lit+=float3(.116,.041,.016)*exp2(-dot(marker,marker)*5.4)*open;
      float2 streak=marker-view.xz*(_R158Marker.y/max(view.y,.28));
      lit+=float3(.113,.018,.004)*exp2(-dot(streak,streak)*7.6)*open;
     }
     floorTone=lerp(lit,floorTone,central);
    }
    [branch] if(_R148Welcome.x>-.5)floorTone+=welcomeLight(q,view)*(1-.68*central);
    // Preserve the low-light contrast; round off only coincident reflections.
    float peak=max(max(floorTone.r,floorTone.g),floorTone.b);
    float excess=max(0,peak-.47);
    return floorTone*(1-(excess*excess)/max(.001,peak*(.47+excess)));
   }
   float3 harbour(float3 p,float3 n,float tone){
    tone=floor(tone*64+.5)/64;
    float bays=hash(float2(tone,6.31));
    float2 uv=float2(abs(n.x)>.55?p.z:p.x,p.y)*float2(.446+.316*bays,.306+.037*floor(bays*3))+tone*51;
    float2 unitCell=abs(frac(uv)-.5);
    float2 edge=fwidth(uv)*.5;
    float2 glass=1-smoothstep(float2(.343,.271)-edge,float2(.369,.321)+edge,unitCell);
    float window=glass.x*glass.y*(1-saturate(abs(n.y)));
    float lit=hash(floor(uv));
    float floorSelect=hash(float2(floor(uv.y),tone*181));
    float bright=smoothstep(.57,.72,lit+floorSelect*.157)*lerp(.17,1,floorSelect);
    float3 cast=lerp(float3(.105,.343,.599),float3(.969,.491,.152),smoothstep(.52,.62,lit+.18*tone-.31));
    float3 base=lerp(float3(.007,.016,.043),float3(.023,.052,.088),tone);
    float lights=lerp(window*bright*(.46+.38*lit),.065, smoothstep(.16,.56,max(edge.x,edge.y)));
    // Floor screens, recessed sills and the occasional closed blind. Fade
    // horizontal and vertical members before they alias against head motion.
    float detail=1-smoothstep(.13,.51,max(edge.x,edge.y));
    float2 cell=frac(uv);
    float blind=hash(floor(uv)+float2(33,791));
    float open=1-smoothstep(.27+.5*blind,.31+.5*blind+edge.y,cell.y);
    float fin=smoothstep(.45,.49,unitCell.x);
    float band=smoothstep(.32,.39,unitCell.y);
    float mullion=1-smoothstep(.008,.025+edge.x,unitCell.x);
    float3 tint=lerp(float3(.59,.77,1.),float3(1,.8,.68),tone);
    float level=saturate((p.y+6)*.044);
    float water=exp2(-abs(p.y+4)*.21);
    float3 fog=float3(.036,.067,.132)*(.32+.71*water);
    float3 wall=base*(.61+.48*level)*(1-detail*(.48*fin+.34*band));
    wall+=float3(.029,.043,.072)*detail*(.43+.57*level)*window;
    float litMask=lerp(1,(.34+.74*open)*(1-.67*mullion),detail);
    // Interior blinds, corner bays, light from the floor and service cores.
    // World-space window module with subpixel falloff for head movement.
    float style=hash(float2(tone*113.4,29.4));
    float2 hi=floor(uv);
    float stair=1-step(.82,frac((hi.x+floor(style*7))*.11));
    float office=hash(floor(hi/float2(3,1))+tone*19.2);
    float longPane=1-smoothstep(.36,.45,abs(cell.y-.47));
    float glow=exp2(-abs(cell.y-.33)*4.2);
    float curtain=smoothstep(.24,.55,abs(cell.x-.49)+.21*office);
    float banding=1-smoothstep(.038,.068+edge.y,abs(frac(uv.y*.3333)-.48));
    float shade=lerp(.73+.41*glow-.24*curtain,.76+.24*longPane,style);
    float3 offices=cast*lights*litMask*tint*lerp(1,shade*(.59+.53*office),detail);
    float tower=step(.26,style)*step(style,.53)*detail;
    wall+=tower*float3(.026,.067,.105)*banding*(.5+.5*stair);
    offices*=1-.72*(1-stair)*detail;
    wall+=float3(.081,.096,.109)*(1-stair)*window*detail*floorSelect*.52;
    float3 edgeLight=float3(.18,.39,.64)*detail*fin*step(.925,tone);
    return lerp(wall+offices+edgeLight,fog,.07+.22*water);
   }
   // The baked curtain wall has mullions but no panes. Evaluate the pane on the
   // harbour ray per eye, with the first bank of lights reflected behind it.
   float3 glazing(float3 exterior,float3 eye,float3 ray){
    float side=ray.x>=0?1:-1;
    float travel=(10.17-side*eye.x)/max(.001,abs(ray.x));
    float3 pane=eye+ray*travel;
    [branch] if(abs(pane.z-14)<=22.6&&pane.y>=.25&&pane.y<=4.56){
     float grazing=1-abs(ray.x);
     float fresnel=.033+.22*grazing*grazing*grazing;
     float2 virtualLamp=pane.xz+float2(-ray.x,ray.z)*((4.825-pane.y)/max(.025,ray.y));
     float4 source=_R148Bays[station(virtualLamp)];
     float2 uv=localAxes(virtualLamp-source.xz,side).yx;
     float glow=abs(boxDistance(uv,float2(2.56,1.18),.618));
     float reflection=exp2(-glow*5)*(.29+.59*source.w)*smoothstep(.035,.19,ray.y);
     float frame=exp2(-abs(frac((pane.z+8.95)/1.5+.5)-.5)*26);
     float3 tint=exterior*float3(.92,.956,.99)*(1-.117*frame-fresnel*.43);
     float3 inside=float3(.019,.039,.067)*(.55+.16*pane.y)+float3(1,.93,.83)*reflection;
     // Secondary strip in the curtain wall, under the existing canopy.
     float2 rail=pane.xz+float2(-ray.x,ray.z)*((3.55-pane.y)/max(.067,ray.y));
     float4 lamp=_R148Bays[station(rail)];
     float2 nearLens=localAxes(rail-lamp.xz,rail.x>=0?1:-1);
     float strip=exp2(-abs(abs(nearLens.x)-1.5)*5.2)*(1-smoothstep(1.46,1.99,abs(nearLens.y)));
     float3 lens=nearLens.x<0?float3(1,.82,.61):float3(.56,.819,1);
     inside+=lens*strip*(.45+.65*lamp.w)*smoothstep(.075,.25,ray.y);
     inside+=float3(.35,.192,.081)*exp2(-abs(pane.y-4.27)*5.7);
     float2 uvPane=float2(pane.z+8.95,pane.y);
     float rim=min(abs(pane.y-.843),abs(pane.y-3.935));
     float gasket=exp2(-abs(frac(uvPane.x/1.5+.5)-.5)*75);
     float joint=exp2(-rim*21);
     // Separated inner reflection of the insulating unit, plus a dark edge spacer.
     float secondary=exp2(-abs(glow-.059)*10)*smoothstep(.035,.19,ray.y);
     inside+=float3(.39,.57,.64)*secondary*(.08+.18*source.w);
     inside+=float3(.057,.106,.159)*(.13+.48*frame+.47*joint);
     exterior=(tint+inside*fresnel)*(1-.42*gasket-.15*joint);
    }
    return exterior;
   }
   float3 display(float3 p){
    float2 uv=p.xy/float2(5.99,2.232)-float2(0,1.139);
    float3 base=lerp(float3(.005,.014,.021),float3(.017,.081,.104),saturate(.84-.45*uv.y+.19*uv.x));
    float glow=exp2(-abs(uv.y-.08)*5.4);
    base+=float3(.017,.049,.051)*glow;
    float ribbon=uv.y+.55-.28*uv.x*uv.x-.12*sin(uv.x*4.26+.4);
    float w=saturate((ribbon+.21)*3.7);
    float phase=(ribbon+.16)*41+uv.x*uv.x*7;
    float contour=abs(frac(phase)-.5);
    float trace=lerp(1-smoothstep(.037,.145,contour),.182,smoothstep(.13,.58,fwidth(phase)));
    base+=lerp(float3(.024,.26,.285),float3(.25,.155,.055),w)*
          (trace*.79+.13)*exp2(-abs(ribbon)*10);
    base+=float3(.043,.394,.421)*exp2(-abs(ribbon+.047)*130);
    return base;
   }
   half4 frag(Surface i):SV_Target{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    #ifdef _R176_SURVEY
    float3 eye=TransformWorldToObject(_R176Observer.xyz);
    #else
    float3 eye=TransformWorldToObject(GetCameraPositionWS());
    #endif
    float3 p=i.p;
    float3 v=SafeNormalize(eye-p);
    float3 n=normalize(i.n);
    float t=frac(i.k);
    int k=(int)floor(i.k+.005);
    [branch] if(k==0)return half4(stone(p,v),1);
    [branch] if(k==10||k==11||k==16){
        float3 outside=0;
        [branch] if(k==10)outside=sky(-v)*float3(.31,.36,.51);
        else if(k==11)outside=harbour(p,n,t)*.53;
        else{
            float2 uv=p.xz*float2(.313,2.094);
            float waves=noise(uv+_Time.y*.113);
            float shimmer=hash(floor(uv*.44+waves));
            float stars=pow(max(.0001,shimmer),6)*waves;
            stars=lerp(stars,.07,smoothstep(.22,1.,length(fwidth(uv))));
            outside=float3(.004,.019,.043)+float3(.026,.124,.188)*stars;
        }
        return half4(glazing(outside,eye,-v),1);
    }
    [branch] if(k==15)return half4(display(p)*.63,1);
    if(k==24||k==25){
        float w=saturate(_R148Bays[station(p.xz)].w);
        #ifdef _R176_SURVEY
        if(abs(station(p.xz)-_R176Observer.w)<.5)w=_R176LightPower;
        #endif
        float3 lens=k==24?float3(1,.876,.734):float3(.728,.882,1);
        return half4(lens*(.143+.106*_R158Guest.x+.588*w)*(.72+.28*saturate(abs(dot(n,v)))),1);
    }
    if(k==7){
        float lamp=p.y>4.69&&p.y<5.10?.192+.097*_R158Guest.x+.584*saturate(_R148Bays[station(p.xz)].w):.33+.19*_R158Guest.x;
        if(p.z>35.17||p.z< -8.11)lamp=.83;
        return half4(float3(1,.938,.841)*lamp,1);
    }
    if(k==8)return half4(.544,.273,.092,1);
    if(k==9)return half4(.033,.597,.771,1);
    if(k==13)return half4(.925,.038,.008,1);
    if(k==21)return half4(.31,.72,1.,1);
    if(k==23)return half4(.169,.232,.311,1);
    float edge=1-saturate(abs(dot(n,v)));
    float up=saturate(n.y*.5+.5);
    float ax=abs(p.x);
    float3 ray=reflect(-v,n);
    [branch] if(ax>13||abs(p.z-14)>26){
        float3 farMetal=k==12?float3(.033,.055,.091):float3(.014,.024,.041);
        return half4(farMetal*(.66+.49*up+.33*edge),1);
    }
    float4 nearest=_R148Bays[station(p.xz)];
    float2 delta=p.xz-nearest.xz;
    float overhead=exp2(-dot(delta*delta,float2(.128,.37)))*smoothstep(3.96,4.86,p.y);
    float bounce=overhead*(.085+.117*_R158Guest.x+.76*saturate(nearest.w));
    float window=smoothstep(6,10.15,ax)*(1-smoothstep(4.4,6.24,p.y));
    float3 light=float3(.78,.86,1)*(.24+.19*up+.105*abs(n.z));
    light+=float3(1,.91,.80)*bounce+float3(.46,.66,1)*window*(.117+.19*abs(n.x));
    light*=.51+.49*smoothstep(.04,.63,p.y);
    // Make the inter-bay ceiling read as a shaded vault. Coolest
    // near the glazing, warmer at the timber returns along the nave.
    float rib=abs(frac((p.z+3)/6+.5)-.5)*6;
    float canopy=smoothstep(4.12,5.79,p.y);
    float cornice=exp2(-abs(ax-2.54)*2.32);
    float archLight=exp2(-rib*1.38)*canopy;
    light+=float3(.33,.19,.077)*(archLight*.89+cornice*canopy*.68);
    light+=float3(.074,.139,.224)*window*(.38+.55*exp2(-rib*2.02));
    light*=1-.22*exp2(-abs(p.y-4.68)*4.64)*smoothstep(8.83,10.13,ax);
    float3 base=float3(.018,.025,.041);
    [branch] if(k==5){
        // Rift-cut oak runs along the vault, vertically on the two end walls.
        bool upright=p.z>36.15||p.z< -8.05;
        float2 uv=float2(p.x+(upright?p.z:p.y)*.74,upright?p.y:p.z);
        float fibre=uv.x*34+1.81*t+.33*sin(uv.y*2.89+t*68);
        float width=fwidth(fibre);
        float pore=cos(fibre*6.2831853)*(1-smoothstep(.20,.54,width));
        float grain=noise(uv*float2(12.6,1.87)+t*17)-.5;
        float cove=exp2(-min(abs(ax-2.51),abs(ax-9.17))*2.02);
        base=float3(.212,.095,.041)*(.61+.58*t+.10*pore+.37*grain);
        light+=float3(.60,.325,.14)*cove*(.48+.48*_R158Guest.x+.37*nearest.w);
        float sheen=exp2(-abs(ray.y+.41)*6.4);
        float led=exp2(-abs(ray.y+.28)*10)*cornice*canopy;
        light+=float3(.27,.16,.089)*led;
        float board=uv.x*3.2+t;
        float joint=trimAA(frac(board+.5)-.5,.012,max(.001,.71*fwidth(board)));
        base*=1-.34*joint;
        return half4(base*light+float3(.034,.022,.015)*sheen*edge,1);
    }
    if(k==2)base=float3(.35,.37,.38);
    if(k==3)base=float3(.104,.135,.161);
    if(k==4)base=float3(.385,.183,.067);
    if(k==6)base=float3(.024,.055,.079);
    if(k==12)base=float3(.066,.109,.161);
    [branch] if(k==14){
        float fibre=dot(p,float3(17,31,15));
        float vein=sin(6.283185*fibre)*(1-smoothstep(.14,.59,fwidth(fibre)));
        float lower=smoothstep(.62,1.84,p.y);
        float wax=exp2(-14*abs(ray.y-.55));
        float back=.32+.68*abs(dot(n,float3(.61,.69,.395)));
        float3 leaf=lerp(float3(.008,.039,.027),float3(.116,.32,.107),t);
        float3 shade=leaf*light*(.43+.88*lower)*(.53+.61*back+.074*vein);
        return half4(shade+float3(.059,.098,.107)*wax*(.43+.57*edge)+leaf*edge*.18,1);
    }
    if(k==18)base=float3(.138,.152,.163);
    if(k==19)base=float3(.125,.172,.209);
    float3 c=base*light;
    c+=float3(.024,.041,.068)*edge*edge*(.21+.79*up);
    if(k==3||k==4||k==6||k==12||k==18){
        // Broken warm and cool bands on brushed trim; broad highlights for VR.
        float strip=exp2(-abs(ray.y-.35)*12.2);
        float cold=exp2(-abs(ray.y+.12)*7.8);
        float brushed=dot(p,float3(59,108,42));
        float brush=cos(brushed*6.2831853)*(1-smoothstep(.14,.54,fwidth(brushed)));
        float3 spec=float3(.155,.109,.059)*strip+float3(.034,.068,.117)*cold;
        spec+=float3(.083,.107,.13)*exp2(-abs(ray.y-.79)*14)*(.35+.65*bounce);
        if(k==4)spec*=float3(1.64,1.06,.53);
        c=c*(1+.085*brush)+spec*(.46+.53*edge+bounce)*(.92+.12*brush);
    }
    return half4(c,1);
   }
   ENDHLSL
  }
 }
}
