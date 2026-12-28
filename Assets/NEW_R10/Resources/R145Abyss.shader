Shader "VRRacing/NEW_R145/Leviathan"
{
 Properties{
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
   Wave swim(Skin s){
    Wave o;UNITY_SETUP_INSTANCE_ID(s);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.pos=TransformObjectToWorld(s.p.xyz);
    o.p=TransformWorldToHClip(o.pos);
    o.uv=TRANSFORM_TEX(s.uv,_BaseMap);
    o.n=TransformObjectToWorldNormal(s.n);
    o.t=float4(TransformObjectToWorldDir(s.t.xyz,false),s.t.w*GetOddNegativeScale());
    // The travelling pulse follows the animal, while the surface caustics stay in the water.
    float time=_Water145.x,other=_Body145.w;
    float lengthwise=dot(o.pos-_Body145.xyz,_Forward145.xyz);
    float rhythm=time*lerp(.94,1.24,other)+other*2.07;
    float swell=.5+.5*sin(lengthwise*.097+rhythm);
    float2 water=o.pos.xz+o.pos.y*float2(-.28,.39);
    float ripple=sin(.287*water.x+.135*water.y+time*.73)+sin(.371*water.y-.071*water.x-time*.54);
    // Atlas islands from MoonHarvest_Leviathan.fbx, before material tiling.
    // All four corners of each polygon agree. No extra varying register.
    float tooth188=0;
    [branch] if(_Head187>.5){
     float u=s.uv.x,v=s.uv.y;
     bool lower=u<.28 && v<.806;
     bool upper=(u>.488 && u<.628 && v<.650) || (u>.523 && u<.595 && v<.691);
     tooth188=(lower || upper)?1:0;
    }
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
    float detail185=0,relief185=0;
    // The lowest tier and distant silhouettes use two samples and the original animated normals.
    [branch] if(_Water145.w<.5 && _Forward145.w>.001){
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
     float scute186=detail185*(1-_Lens186);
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
     float wet188=detail187*(1-i.bands.w)*saturate(.32+1.75*slope188);
     pigment*=1+detail187*clamp(.84*slope188,-.26,.33);
     gloss=saturate(gloss+.13*wet188);
     relief185+=wet188*(.22+.52*micro179);
     normal=SafeNormalize(lerp(normal,facing185,_Lens186*.82*detail185));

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
    glow*=1-.092*relief185;
    glow+=warm*phosphor.r*(.84+.35*i.bands.y);
    // Separate all six lower and ten upper teeth from the dark palate.
    // Retain the original pulse on the gum line, attenuate it on enamel.
    [branch] if(_Head187>.5){
     float tooth=saturate(i.bands.w);
     float jaw=close*saturate(.48-.69*facing185.y);
     float recessed=(1-tooth)*jaw*(1-saturate(markings));
     plate*=1-float3(.29,.44,.43)*recessed;
     float3 ivory=float3(.102,.161,.175)*(.38+.62*up+.34*skinEdge185);
     plate=lerp(plate,.47*plate+ivory+key*(.26*reflected),tooth*close);
     glow*=1-.52*tooth*close;
    }
    // NEW R14.46. Only the two authored eye meshes receive a transparent
    // corneal lobe. Keep the pupil and limbus from the original atlas.
    [branch] if(_Lens186>.5){
     float iris186=saturate(phosphor.r-.36*markings);
     float fresnel186=.035+.45*skinEdge185*skinEdge185;
     float eye186=1-smoothstep(84,186,metres);
     float glint186=highlight*highlight;
     glint186*=glint186;
     glint186*=glint186;
     glint186*=glint186;
     glint186*=glint186;
     float3 cornea186=key*(.16*fresnel186+.29*glint186);
     plate=plate*(1-.16*iris186*eye186)+cornea186*eye186;
     // Copper iris under a waterline reflected by the rounded cornea.
     // A second highlight is deliberately broad to avoid binocular sparkle.
     float sky187=smoothstep(.15,.83,reflect(-view,facing185).y);
     float limbus187=skinEdge185*skinEdge185;
     float pupil187=saturate(1-iris186*2.8);
     float aperture187=(.125+.035*i.bands.y)*(1-limbus187);
     plate*=1-eye186*(.26*pupil187+.31*limbus187);
     plate+=eye186*(float3(.052,.177,.205)*sky187*(.37+limbus187)+float3(.23,.44,.46)*glint186*glint186);
     glow=glow*(1-.27*iris186*eye186)+warm*(aperture187*iris186*eye186);
     // The supplied eye atlas is solid copper. The two large front
     // hemispheres are mirrored. Leave the six satellite eyes luminous.
     [branch] if(_Water145.w<.5){
      float2 disc=float2(abs(i.uv.x-.29425)-.03046,i.uv.y-.66937)*float2(88,79);
      float rr=dot(disc,disc);
      float aa=min(.46,fwidth(rr));
      float focus=(1-smoothstep(43,124,metres))*(1-smoothstep(.16,.46,aa));
      float iris=1-smoothstep(.67-aa,.91+aa,rr);
      float pupil=1-smoothstep(.074-.28*aa,.146+.28*aa,rr);
      float rimLight=iris*smoothstep(.29,.65,rr);
      float film=focus*iris;
      float3 copper=lerp(warm,float3(1,.58,.18),.34+.46*rimLight);
      glow=lerp(glow,copper*(.57+.27*rimLight+.10*i.bands.y)*(1-.98*pupil),film);
      // A broad specular crescent is reflected above the dark pupil.
      float horizon=1-smoothstep(.05,.31,abs(reflect(-view,facing185).y-.32));
      plate=lerp(plate,plate*(.53-.47*pupil)+cornea186+float3(.08,.22,.25)*(.57*horizon+.6*sky187),film);
     }
    }
    // Only the water between this surface and the eye contributes. Extinction increases
    // with dive depth, with longer blue transmission than red and a softer emissive falloff.
    float d=max(0,metres-8)*max(.0038,_Fog145.w);
    float extinction=d*(.35+.09*depth+.183*d);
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
