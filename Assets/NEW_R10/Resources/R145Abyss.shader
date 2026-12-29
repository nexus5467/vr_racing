Shader "VRRacing/NEW_R145/Leviathan"
{
 Properties{
  [HideInInspector] _Pump193("Mouth, gill opening, outflow and wake",Vector)=(0,0,0,0)
  [HideInInspector] _PivotA192("Socket A",Vector)=(0,0,0,0)
  [HideInInspector] _PivotB192("Socket B",Vector)=(0,0,0,0)
  [HideInInspector] _RollA192("Eye rotation A",Vector)=(0,0,0,1)
  [HideInInspector] _RollB192("Eye rotation B",Vector)=(0,0,0,1)
  [HideInInspector] _Upper192("Brow vertical and inverse radius",Vector)=(0,0,0,0)
  [HideInInspector] _Action192("Lids, contraction and jaw",Vector)=(0,0,0,0)
  [HideInInspector] _Response191("Gaze, respiration and attention",Vector)=(0,0,0,0)
  [HideInInspector] _Water145("Water",Vector)=(0,0,0,0)
  [HideInInspector] _Head187("Head and jaw",Float)=0
  [HideInInspector] _Lens186("Eye mesh",Float)=0
  [HideInInspector] _Body145("Actor",Vector)=(0,0,0,0)
  [HideInInspector] _Forward145("Forward",Vector)=(0,0,1,1)
  [HideInInspector] _Fog145("Water extinction",Vector)=(.003,.009,.019,.008)
  _BaseMap("Original albedo",2D)="white"{}
  _BaseColor("Base tint",Color)=(1,1,1,1)
  [Normal] _BumpMap("Original normal",2D)="bump"{}
  _BumpScale("Normal strength",Float)=1
  _MetallicGlossMap("Original metallic smoothness",2D)="white"{}
  _Smoothness("Smoothness",Float)=.47
  _EmissionMap("Original photophores",2D)="black"{}
  [HDR] _EmissionColor("Emission tint",Color)=(.56,.82,1.18,1)
 }
 SubShader{
  Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
  Pass{
   Tags{"LightMode"="UniversalForwardOnly"}
   Cull Back ZWrite On
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex swim
   #pragma fragment shade
   #pragma multi_compile_instancing
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
   TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
   TEXTURE2D(_MetallicGlossMap); SAMPLER(sampler_MetallicGlossMap);
   TEXTURE2D(_EmissionMap); SAMPLER(sampler_EmissionMap);
   CBUFFER_START(UnityPerMaterial)
   float4 _BaseMap_ST,_BaseColor,_EmissionColor;
   float _BumpScale,_Smoothness,_Lens186,_Head187;
   float4 _Response191,_Pump193;
   float4 _PivotA192,_PivotB192,_RollA192,_RollB192,_Upper192,_Action192;
   float4 _Water145; // seconds, submergence, encounter proximity, economy
   float4 _Body145;  // root position, companion
   float4 _Forward145;
   float4 _Fog145;   // active streamer's linear water colour and extinction
   CBUFFER_END
   struct Skin {
    float4 p:POSITION;float3 n:NORMAL;float4 t:TANGENT;float2 uv:TEXCOORD0;
    UNITY_VERTEX_INPUT_INSTANCE_ID
   };
   struct Wave {
    float4 p:SV_POSITION;float3 pos:TEXCOORD0;float2 uv:TEXCOORD1;
    float3 n:TEXCOORD2;float4 t:TEXCOORD3;float4 bands:TEXCOORD4;
    UNITY_VERTEX_OUTPUT_STEREO
   };
   float3 rotate192(float3 p,float4 q){
    return p+2*cross(q.xyz,cross(q.xyz,p)+q.w*p);
   }
   Wave swim(Skin s){
    Wave o;UNITY_SETUP_INSTANCE_ID(s);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.pos=TransformObjectToWorld(s.p.xyz);
    o.uv=TRANSFORM_TEX(s.uv,_BaseMap);
    o.n=TransformObjectToWorldNormal(s.n);
    o.t=float4(TransformObjectToWorldDir(s.t.xyz,false),s.t.w*GetOddNegativeScale());
    // The travelling pulse follows the animal, while the surface caustics stay in the water.
    float time=_Water145.x,other=_Body145.w;
    float lengthwise=dot(o.pos-_Body145.xyz,_Forward145.xyz);
    // NEW R14.52. The two large globes have disjoint atlas islands.
    // Rotate the original skinned vertices around the animated centres.
    // The small eyes are below V=.597, and remain still. The signed
    // varying carries eye height against a lid fixed to the socket.
    float lidHeight=0;
    [branch] if(_Lens186>.5 && s.uv.y>.599 && _Upper192.w>.0001){
     bool eyeA=s.uv.x>.29425;
     float3 centre=eyeA?_PivotA192.xyz:_PivotB192.xyz;
     float4 rotor=eyeA?_RollA192:_RollB192;
     float3 arm=o.pos-centre;
     float radius2=dot(arm,arm)*_Upper192.w*_Upper192.w;
     // Disable a mismatched imported pivot rather than displacing a mesh.
     if(radius2>.68 && radius2<1.40){
      arm=rotate192(arm,rotor);
      o.pos=centre+arm;
      o.n=rotate192(o.n,rotor);
      float altitude=dot(arm,_Upper192.xyz)*_Upper192.w;
      lidHeight=altitude+2;
      // A thin meniscus lifts the folded lid. The highest setting adds
      // at most 1.25% of eye radius. The lower tier only blends pigment.
      if(_Water145.w<.5){
       float edge192=altitude-lerp(.93,-.76,_Action192.x);
       float fold=(1-smoothstep(.01,.24,abs(edge192)))*_Action192.x;
       o.pos+=arm*(.0125*fold);
      }
     }
    }
    // Chest expansion uses the existing normal and fades before the jaw,
    // so the mouth and corneas stay attached to their animated joints.
    [branch] if(_Lens186<.5 && _Head187<.5 && _Water145.w<.5){
     float torso=saturate(1-abs(lengthwise-4)*.041);
     // Flex moves from the ribs to the tail. Reuse the lateral
     // normals on the skin, with no displacement at head attachments.
     float side=1-saturate(abs(o.n.y)*1.32);
     float ribs=saturate(1-abs(lengthwise+13)*.028);
     float muscle=sin(time*lerp(2.12,2.83,other)+.177*lengthwise);
     float wave=ribs*ribs*muscle*_Action192.y*side*lerp(.096,.075,other);
     // Both sides of the throat live either side of U=.145451 on
     // Body_low. Act only inside its continuous ventral UV chart.
     float2 slit193=float2(abs(s.uv.x-.145451)-.043,s.uv.y-.428);
     float2 scaled193=slit193*float2(62.5,40);
     float cover193=saturate(1-dot(scaled193,scaled193));
     // Carry the local weight to the fragment program using the unused
     // signed mask on this submesh. The gill hinge stays on the front edge.
     lidHeight=-cover193;
     float lift193=cover193*cover193*saturate(.68+.45*scaled193.y)*_Pump193.y;
     o.pos+=o.n*(torso*torso*_Response191.z*lerp(.105,.082,other)+wave+lift193*lerp(.22,.165,other));
    }

    float rhythm=time*lerp(.94,1.24,other)+other*2.07;
    float swell=.5+.5*sin(lengthwise*.097+rhythm);
    float2 water=o.pos.xz+o.pos.y*float2(-.28,.39);
    float ripple=sin(.287*water.x+.135*water.y+time*.73)+sin(.371*water.y-.071*water.x-time*.54);
    // Atlas islands from MoonHarvest_Leviathan.fbx, before material tiling.
    // All four corners of each polygon agree. No extra varying register.
    float tooth188=lidHeight;
    [branch] if(_Head187>.5){
     float u=s.uv.x,v=s.uv.y;
     bool lower=u<.28 && v<.806;
     bool upper=(u>.488 && u<.628 && v<.650) || (u>.523 && u<.595 && v<.691);
     // R14.49. Signed masks share one channel. Palate coordinates run
     // from the outer lip towards the throat. Chin wraps around U=.149.
     float roof=(u>.30 && u<.628 && v<.7935)?
                (1-smoothstep(.043,.066,abs(u-.466)))*smoothstep(.645,.693,v):0;
     float floorMask=(u<.28 && v>.806)?
                smoothstep(.043,.085,abs(u-.149))*smoothstep(.809,.856,v):0;
     tooth188=(lower || upper)?1:-max(roof,floorMask);
     // Use the actual hinge and a damped gape for movement. Never offset
     // the duplicated vertices on the lip or between UV islands.
     // R14.50. The moulded collars share the original sixteen UV islands.
     // Reuse the existing signed varying. Values above 1 store the root.
     [branch] if((lower || upper) && _Water145.w<.5){
      float2 coord=float2(u,v), centre;
      float invRadius;
      if(lower){
       float ax=abs(u-.149);
       coord.x=ax;
       centre=ax<.031?float2(.0199,.788):ax<.061?float2(.0454,.777):float2(.0776,.793);
       invRadius=ax<.031?139:ax<.061?108:146;
      }else{
       bool port=u<.558;
       bool rear=u<.519 || u>.594;
       if(rear){
        centre=port?(v<.612?float2(.5084,.5936):float2(.5005,.6336)):
                    (v<.612?float2(.6102,.5909):float2(.6139,.6339));
        invRadius=72;
       }else if(v<.618){
        centre=port?float2(.5364,.6026):float2(.5815,.6032);
        invRadius=102;
       }else if(v<.654){
        centre=port?float2(.5344,.6343):float2(.5802,.6321);
        invRadius=78;
       }else{
        centre=port?float2(.5349,.6755):float2(.5831,.6765);
        invRadius=74;
       }
      }
      tooth188+=smoothstep(.53,1.04,length(coord-centre)*invRadius);
     }
    }
    o.p=TransformWorldToHClip(o.pos);
    o.bands=float4(swell*swell,.5+.5*sin(.59*rhythm+lengthwise*.021),ripple,tooth188);
    return o;
   }
   half4 shade(Wave i):SV_Target{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    float3 toEye=GetCameraPositionWS()-i.pos;
    float metres=max(length(toEye),.1);
    float3 view=toEye/metres;
    float other=_Body145.w,depth=_Water145.y,encounter=_Water145.z;
    half3 pigment=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb*_BaseColor.rgb;
    half3 phosphor=SAMPLE_TEXTURE2D(_EmissionMap,sampler_EmissionMap,i.uv).rgb;
    float3 normal=normalize(i.n);
    float gloss=.35,metal=.14; float ridge179=0;
    float3 facing185=normal;
    float crest189=0;
    float detail185=0,relief185=0;
    // The lowest tier and distant silhouettes use two samples and the original animated normals.
    [branch] if(_Lens186<.5 && _Water145.w<.5 && _Forward145.w>.001){
     float3 tangent=i.t.xyz-normal*dot(i.t.xyz,normal);
     tangent*=rsqrt(max(1e-9,dot(tangent,tangent)));
     float3 binormal=cross(normal,tangent)*i.t.w;
     float3 fine=UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,i.uv),_BumpScale);
     float3 perturbed=tangent*fine.x+binormal*fine.y+normal*max(fine.z,.18);
     normal=normalize(lerp(normal,perturbed,_Forward145.w*.84));
     half4 finish=SAMPLE_TEXTURE2D(_MetallicGlossMap,sampler_MetallicGlossMap,i.uv);
     // The two cover layers come from the rig UVs and original
            // tangent normal. No extra texture sample or untracked world noise.
            float micro179=saturate(1.9*dot(fine.xy,fine.xy)+abs(fine.x)*.61);
            ridge179=micro179*_Forward145.w;
            pigment*=1+(.17*ridge179-.042*_Forward145.w);
            gloss=lerp(gloss,finish.a*_Smoothness,_Forward145.w)*(1-.23*ridge179);
     metal=lerp(metal,finish.r,_Forward145.w);
     // The original tangent field separates the raised plates, their damp
     // margins and the recessed pores. Preserve UV registration while swimming.
     detail185=_Forward145.w*(1-smoothstep(55,146,metres));
     relief185=detail185*saturate(.62*micro179+.54*abs(fine.y));
     float pocket=detail185*saturate((1-fine.z)*2.6)*(.43+.57*(1-finish.a));
     pigment*=1-.28*pocket;
     gloss=saturate(gloss+.104*relief185-.20*pocket);
     // Derive overlap direction and edge wear from the baked tangent
     // normals, so the plate grain remains attached to the animated skin.
     float lip186=saturate(.4+fine.y*.91-.22*fine.x);
     float scute186=detail185;
     float edge186=scute186*saturate(2.45*dot(fine.xy,fine.xy));
     float seam186=edge186*(1-lip186);
     pigment*=1+.17*edge186*lip186-.25*seam186;
     gloss=saturate(gloss+.105*edge186*lip186-.13*seam186);
     // The near field uses the authored pore and ridge directions. Fade
     // the narrow wet lip before a pixel covers multiple atlas ridges.
     float footprint=max(length(ddx(i.uv)),length(ddy(i.uv)));
     float detail187=scute186*(1-smoothstep(.0015,.0075,footprint));
     float overlap=detail187*saturate((-fine.y+.42*fine.x)*2.35);
     float fold=overlap*overlap*(.48+.52*(1-finish.a));
     pigment*=1-fold*float3(.32,.26,.22)*(1+.32*_Head187);
     gloss=saturate(gloss+.17*detail187*lip186*(1-finish.a)-.11*fold);
     // R14.48. Directional wet facets on the crests and occlusion in the folds.
     // Use the normal map's actual slope, including each fin's tangent frame.
     float slope188=dot(normal-facing185,float3(-.34,.91,.23));
     float wet188=detail187*(1-saturate(i.bands.w))*saturate(.32+1.75*slope188);
     pigment*=1+detail187*clamp(.84*slope188,-.26,.33);
     gloss=saturate(gloss+.13*wet188);
     crest189=detail187*clamp(slope188*2.9+.32*micro179-.34*fold,-.75,.83);
     relief185+=wet188*(.22+.52*micro179);

    }
    float3 sun=normalize(float3(-.34,.91,.23));
    float up=saturate(dot(normal,sun)*.67+.38);
    float3 key=lerp(float3(.12,.44,.56),float3(.09,.29,.54),depth);
    float3 flank=lerp(float3(.045,.60,.56),float3(.128,.33,.83),other);
    float3 gill=lerp(float3(.076,.81,.84),float3(.105,.57,.94),other);
    float3 warm=lerp(float3(1,.275,.084),float3(.94,.322,.53),other);
    float rim=1-saturate(dot(normal,view));
    rim*=rim;rim*=rim;
    float caustic=saturate(1-abs(i.bands.z)*2.53);
    float highlight=saturate(dot(normal,SafeNormalize(sun+view)));
    float reflected=pow(max(.001,highlight),lerp(12,73,gloss));
    float3 plate=lerp(float3(.007,.014,.032),key*.36,up)*(.34+.60*up);
    plate+=pigment*float3(.72,.98,1.14)*(.56+1.12*up);
    plate+=key*(.16*up*caustic*caustic*(1-.32*depth)+reflected*(.24+.56*metal));
    plate+=flank*(.091+.074*up+.07*encounter)*rim;
    // Subsurface fill on the grazing side. Separate plate width from
    // normal-map glints so an unlit edge does not turn into a bright outline.
    float skinEdge185=1-saturate(dot(view,facing185));
    float wrap185=saturate(.45-.55*dot(sun,facing185));
    float shape185=skinEdge185*skinEdge185*wrap185;
    plate+=flank*(.116*shape185*detail185+.055*relief185*(.40+.60*up));
    plate+=key*(.119*relief185*highlight*highlight);
    // Cyan ridges and copper eye markings are separate channels of the source texture.
    float pulse=.51+.32*i.bands.x+.17*i.bands.y;
    // A slow travelling reply on the same light organs, never a screen flash.
    float answer191=_Response191.w*(.075+.12*i.bands.x)+.11*_Response191.z;
    float markings=max(phosphor.g,phosphor.b);
    float channel179=saturate((i.bands.x-.38)*1.62);
        float3 glow=gill*markings*(.42+.52*pulse+.22*channel179)*(.86+.16*encounter);
        // Local scattering through the thinner, naturally marked fin edges.
        float tissue179=ridge179*rim*(.32+.68*saturate(-dot(normal,sun)));
        plate+=flank*(.16*tissue179)+gill*(.049*ridge179*caustic);
        glow+=gill*(.23*ridge179+.17*tissue179)*markings*channel179;
    glow*=lerp(float3(1,1,1),clamp(_EmissionColor.rgb,.35,1.4),.28);
    // The source fin tips are almost uniformly emissive. Let the membrane's
    // curvature and metallic map modulate transmission only at close range.
    float close=1-smoothstep(61,158,metres);
    float membrane=.64+.23*up+.21*rim+.08*metal+.068*caustic;
    glow*=lerp(1,membrane,close*smoothstep(.38,.93,markings));
    // Film remains translucent around a recessed photophore. All terms
    // use existing low-frequency bands and linear eye distance.
    float halo185=markings*(1-saturate(markings));
    glow+=gill*(.21*halo185*detail185*(.6+.4*i.bands.y));
    glow*=(1-.092*relief185)*(1+answer191);
    glow+=warm*phosphor.r*(.84+.35*i.bands.y);
    // R14.49. Keep the source light organs legible on the shadow side.
    // The directional slope is already filtered by atlas footprint.
    [branch] if(_Lens186<.5){
     float lightShape=.42+.24*up+.09*caustic+.32*crest189;
     glow*=lerp(1,lightShape,close);
     plate+=float3(.037,.083,.097)*max(0,crest189)*(.24+.76*highlight);
    }
    // Three recessed folds per side under the shoulder plates.
    // Filter both the slit and its narrow rim by UV pixel footprint.
    // The mask is negative on the body and never shared with a tooth.
    [branch] if(_Head187<.5 && _Lens186<.5 && _Water145.w<.5){
     float vent193=saturate(-i.bands.w)*detail185;
     float across193=(abs(i.uv.x-.145451)-.043)*62.5;
     float along193=(i.uv.y-.428)*40;
     float layer193=along193*1.77-.24*across193+.29*across193*across193;
     float aa193=clamp(fwidth(layer193),.012,.45);
     [branch] if(vent193>.002){
      float gate193=_Pump193.y;
      float dist193=frac(layer193+.5)-.5;
      float slit193=abs(dist193);
      float width193=.042+.129*gate193;
      float coverage193=vent193*(1-smoothstep(.13,.45,aa193));
      float fold193=coverage193*(1-smoothstep(width193,width193+aa193,slit193));
      float lip193=coverage193*(1-smoothstep(.035,.09+aa193,abs(dist193-width193-.052)));
      float glow193=.22+.52*_Pump193.z+.23*gate193;
      plate=lerp(plate,plate*float3(.22,.12,.27)+float3(.035,.008,.024),fold193);
      plate+=lip193*key*(.28*reflected+.17*rim+.067);
      glow*=1-.80*fold193;
      glow+=gill*(.12*lip193+.18*fold193*gate193)*glow193;
     }
    }
    [branch] if(_Head187>.5){
     float tooth=saturate(i.bands.w);
     float cavity=saturate(-i.bands.w)*close;
     float shadeLine=cavity*(.78+.22*(1-up));
     // A cool edge under the lips, with a wine-coloured recess behind it.
     plate=lerp(plate,plate*float3(.38,.19,.24)+float3(.029,.005,.016)
                  +float3(.044,.074,.086)*reflected,shadeLine);
     glow*=1-.92*cavity;
     float enamel=tooth*close;
     float3 ivory=lerp(float3(.058,.092,.109),float3(.48,.51,.455),
                       saturate(.11+.73*up+.16*skinEdge185+.09*crest189));
     ivory+=float3(.11,.15,.155)*rim+float3(.27,.35,.39)*reflected*reflected;
     plate=lerp(plate,.19*plate+ivory,enamel);
     glow*=1-.95*enamel;
     // The tooth shoulder gradually loses the cool enamel and picks up
     // the darker colour of adjacent wet tissue. No new texture reads.
     float collar=saturate(i.bands.w-1)*close;
     float root=smoothstep(.16,.83,collar);
     float3 dentin=float3(.058,.028,.041)+.25*plate;
     plate=lerp(plate,dentin,root*.85);
     plate+=float3(.077,.125,.139)*collar*reflected;
     float ridge=detail185*cavity*saturate(.36+.77*crest189);
     plate+=float3(.052,.022,.037)*ridge*(.49+highlight);
     // Jaw exposure modulates the cool reflection on the roof of the
     // mouth. Highlights follow the view and the existing wet normal.
     [branch] if(_Water145.w<.5){
      float wet=detail185*(cavity+.72*collar);
      float slit=highlight*highlight;
      slit*=slit;slit*=slit;slit*=slit;
      float reflection=slit*slit*(.41+.59*_Action192.z);
      float film=saturate(.38+.42*skinEdge185+.27*crest189);
      plate+=float3(.32,.47,.51)*wet*film*(reflection+.16*rim);
      plate*=1-.15*cavity*(1-_Action192.z)*detail185;
      // Soft palate corrugations and damp tooth necks. The old tooth
      // root mask limits staining to the gum, preserving clean tips.
      float roof193=i.uv.x>.28?1:0;
      float arch193=abs(i.uv.x-lerp(.149,.466,roof193));
      float coord193=lerp(arch193+.24*i.uv.y,i.uv.y+.32*arch193,roof193)*61;
      float footprint193=clamp(fwidth(coord193),.005,.5);
      float wrinkle193=abs(frac(coord193+.055*_Pump193.x)-.5);
      float curtain193=wet*(1-smoothstep(.18,.46,footprint193));
      float ridge193=curtain193*(1-smoothstep(.096,.26+footprint193,wrinkle193));
      float membrane193=detail185*smoothstep(.29,.86,collar);
      float edge193=saturate(4*collar*(1-collar))*detail185;
      float3 flesh193=lerp(float3(.076,.021,.031),float3(.102,.032,.057),other);
      plate=lerp(plate,.52*plate+flesh193*(.35+.53*up+.22*_Pump193.x),membrane193);
      plate+=ridge193*flesh193*(.18+.32*up);
      plate+=float3(.12,.24,.24)*(ridge193+.76*edge193)*(reflection+.17*rim+.08*caustic);
      plate*=1-.16*wet*(1-_Pump193.x);
     }
    }
    [branch] if(_Lens186>.5){
     float nearEye=1-smoothstep(66,168,metres);
     float3 ray=reflect(-view,facing185);
     float sky=smoothstep(.14,.86,ray.y);
     float lensEdge=skinEdge185*skinEdge185;
     float shine=highlight*highlight;
     shine*=shine;shine*=shine;shine*=shine;shine*=shine;
     // Keep the six satellite eyes translucent with shaded rims.
     float3 filmLight=float3(.24,.44,.49)*shine*shine+
                      float3(.044,.112,.14)*sky*(.44+lensEdge);
     plate=lerp(plate,plate*(.43-.24*lensEdge)+filmLight,nearEye);
     glow*=lerp(1,(.41+.31*up)*(1-.76*lensEdge),nearEye);
     {
      // Visible cornea is displaced from the atlas pole by the brow.
      // Mirror across U=.29425. Tilt the iris along the exposed aperture.
      float2 q=float2(abs(i.uv.x-.29425)-.03305,i.uv.y-.66770);
      float2 disc=float2(q.x+.38*q.y,q.y-.38*q.x)*float2(149,174);
      // Tangents of the exposed UV aperture were sampled on the supplied
      // FBX. Both eyes aim toward the same target, regardless of view matrix.
      float2 fixedLens=disc;
      float2 gaze=_Response191.xy;
      // Preserve the prior optical response when a replacement rig
      // cannot provide a valid socket. Never apply both forms of gaze.
      if(i.bands.w<.5)disc-=float2(-.224*gaze.x+.072*gaze.y,.067*gaze.x+.152*gaze.y);
      float rr=dot(disc,disc);
      float pixel=max(length(ddx(disc)),length(ddy(disc)));
      float aa=clamp(pixel,.005,.47);
      float focus=(1-smoothstep(42,124,metres))*(1-smoothstep(.18,.47,aa));
      float height=i.bands.w-2;
      float lidWidth=clamp(fwidth(height),.012,.15);
      [branch] if(rr<1.58 && focus>0){
       float r=sqrt(rr);
       float iris=1-smoothstep(.76-aa,.995+aa,rr);
       // A breathing aperture stays anchored to the mesh for both eyes.
       float width=.277+.067*i.bands.y-.035*encounter-.022*_Response191.w;
       float pupil=1-smoothstep(width-.012-aa*.55,width+.012+aa*.55,
                               length(disc*float2(1.24,.91)));
       float ring=1-smoothstep(.018,.078+aa,abs(r-width-.069));
       float fibers=0;
       // The two harmonic frequencies are integer cycles, including the
       // atan2 seam. Fade by angular footprint before the Nyquist limit.
       [branch] if(_Water145.w<.5 && aa<.070 && r>.16){
        float a=atan2(disc.y,disc.x);
        fibers=(sin(31*a+3*r)+.6*sin(49*a-4*r))*(1-smoothstep(.018,.059,aa/r));
       }
       float radius=smoothstep(.29,.81,r);
       float3 copper=lerp(float3(1,.46,.091),warm*.66,radius);
       float limbus=smoothstep(.61,.91,r);
       float fabric=.68+.16*ring+.11*fibers+.11*i.bands.y-.31*disc.y;
       glow=lerp(glow,copper*(fabric*(1-.67*limbus)*(1-.995*pupil)),focus*iris);
       // Slender reflected light on the convex surface. Its broad moving
       // lobe follows the per-eye reflection, never the pupil aperture.
       float2 specUV=fixedLens-float2(.128+.20*dot(ray,_Forward145.xyz),
                                  .14+.09*ray.y+.052*(i.bands.y-.5));
       specUV*=float2(6.8,12);
       float glint=saturate(1-dot(specUV,specUV))*(1-smoothstep(.04,.15,aa));
       float3 shield=filmLight+float3(.58,.76,.79)*glint*glint;
       // A narrow, irregular contact edge behind the raised corneal dome.
       float meniscus=1-smoothstep(.028,.114+aa,abs(length(fixedLens)-.894));
       shield+=float3(.046,.087,.109)*meniscus*saturate(ray.y+.28);
       glow*=1-.34*meniscus*focus;
       float arc=1-smoothstep(.034,.15+aa,abs(r-.71));
       shield+=float3(.095,.21,.23)*arc*saturate(.41-disc.y)*(.35+.65*sky);
       plate=lerp(plate,plate*(.38-.346*pupil)+shield+float3(.002,.005,.009),focus*iris);
      }
      // A translucent nictitating membrane with a damp leading edge.
      // The mask is evaluated on the globe in socket space, so rotation
      // does not carry the lid along with the pupil.
      [branch] if(i.bands.w>.5 && _Action192.x>.003){
       float edge=height-lerp(.93,-.76,_Action192.x);
       float cover=smoothstep(-lidWidth,lidWidth,edge)*nearEye;
       float seam=1-smoothstep(.0,.046+lidWidth,abs(edge));
       float3 lid=lerp(float3(.017,.045,.064),key*.66,.15+.67*up);
       plate=lerp(plate,lid+.31*filmLight+.052*flank*caustic,.93*cover);
       plate+=float3(.094,.16,.177)*seam*nearEye*(.34+.66*sky);
       glow*=1-cover*.95;
      }
     }
    }
    // Only the water between this surface and the eye contributes. Extinction increases
    // with dive depth, with longer blue transmission than red and a softer emissive falloff.
    float d=max(0,metres-8)*max(.0038,_Fog145.w);
    // Extinction integrates the emitter and eye depths. A high fin has
    // a shorter path through dense water than the submerged underside.
    float column=.5*(depth+saturate(-i.pos.y*.01111));
    float extinction=d*(.35+.09*column+.183*d);
    float3 transmittance=exp2(-float3(2.11,1.16,1.05)*extinction);
    float3 lightPath=exp2(-float3(1.73,.88,.78)*extinction);
    float upward=saturate(.42-view.y*.54);
    float3 water=_Fog145.rgb+lerp(float3(.003,.014,.028),float3(.011,.046,.092),upward)*(1-.32*depth);
    float veil185=saturate(1-transmittance.b);
    water+=key*(.024*upward*veil185*(.55+.45*depth));
    float3 colour=lerp(water,plate,transmittance)+glow*lightPath;
    return half4(colour,1);
   }
   ENDHLSL
  }
 }
}
