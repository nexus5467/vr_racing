Shader "VRRacing/NewR08/Highland"
{
 Properties{
  _Stone("Rock or aggregate",2D)="white"{}
  _Rough("Normal AG and roughness R",2D)="gray"{}
  _Moss("Lichen",2D)="white"{}
  _Noise("Erosion field",2D)="gray"{}
  _Mode("Slope, concrete or tunnel",Float)=0
 }
 SubShader{
  Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
  Pass{
   Tags{"LightMode"="UniversalForward"}
   Cull Off ZWrite On
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_instancing
   #pragma multi_compile_fog
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
   #include "../NEW_R10/Shaders/R146Air.hlsl"
   #include "../NEW_R10/Shaders/R160Light.hlsl"
   TEXTURE2D(_Stone); SAMPLER(sampler_Stone);
   TEXTURE2D(_Rough); SAMPLER(sampler_Rough);
   TEXTURE2D(_Moss); SAMPLER(sampler_Moss);
   TEXTURE2D(_Noise); SAMPLER(sampler_Noise);
   CBUFFER_START(UnityPerMaterial)
    float _Mode;
   CBUFFER_END
   struct A {float4 v:POSITION;float3 n:NORMAL;UNITY_VERTEX_INPUT_INSTANCE_ID};
   struct B {float4 clip:SV_POSITION;float3 p:TEXCOORD0;float3 n:TEXCOORD1;float fog:TEXCOORD2;UNITY_VERTEX_OUTPUT_STEREO};
   B vert(A i){
    B o;UNITY_SETUP_INSTANCE_ID(i);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.p=TransformObjectToWorld(i.v.xyz);
    o.n=TransformObjectToWorldNormal(i.n);
    o.clip=TransformWorldToHClip(o.p);o.fog=ComputeFogFactor(o.clip.z);return o;
   }
   float4 planar(TEXTURE2D_PARAM(tx,ss),float3 p,float3 w){
    float4 a=SAMPLE_TEXTURE2D(tx,ss,p.zy);
    float4 b=SAMPLE_TEXTURE2D(tx,ss,p.xz);
    float4 c=SAMPLE_TEXTURE2D(tx,ss,p.xy);
    return a*w.x+b*w.y+c*w.z;
   }
   half4 frag(B i):SV_Target{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    float3 p=i.p;
    float3 view=GetCameraPositionWS()-p;float d=max(.01,length(view));view/=d;
    float3 n=normalize(i.n+float3(.00001,0,0));if(dot(n,view)<0)n=-n;
    float3 surface=n;
    float3 w=abs(n);w=w*w;w=w*w;w=w*w;w/=max(.001,w.x+w.y+w.z);
    float2 rail=float2(p.x+.39*p.z,.44*p.x-p.z+p.y*.64);
    float broad=SAMPLE_TEXTURE2D(_Noise,sampler_Noise,rail*.0039).a;
    float patch=SAMPLE_TEXTURE2D(_Noise,sampler_Noise,(rail+p.y*.3)*.0171).a;
    float dapple=SAMPLE_TEXTURE2D(_Noise,sampler_Noise,rail*.059).a;
    bool pier=_Mode>.5&&_Mode<1.5;
    float3 grid=p/(pier?3.1:7.6);
    if(!pier)grid.y+=p.x*.014+p.z*.009+broad*.33;
    float3 albedo=planar(TEXTURE2D_ARGS(_Stone,sampler_Stone),grid,w).rgb;
    float reach=_R160Quality<.5?112:(_R160Quality>1.5?268:195);
    float fade=1-smoothstep(31,reach,d);
    float rough=.76;
    [branch] if(d<reach){
     float4 r=planar(TEXTURE2D_ARGS(_Rough,sampler_Rough),grid,w);
     float2 u=r.ag*2-1;
     float3 grain=w.x*float3(0,u.y,u.x)+w.y*float3(u.x,0,u.y)+w.z*float3(u.x,u.y,0);
     n=normalize(n+fade*(pier?.28:.74)*(grain-n*dot(grain,n)));
     rough=lerp(rough,r.r,fade);
    }
    float ridge=p.y+.103*p.x+.039*p.z+11*broad+1.7*patch;
    float gully=patch;
    float debris=0;
    if(_Mode<=.5){
     float2 erosion=float2(rail.x*.0097,rail.y*.0028);
     gully=SAMPLE_TEXTURE2D(_Noise,sampler_Noise,erosion+float2(broad*.19,patch*.055)).a;
     float tilt=SAMPLE_TEXTURE2D(_Noise,sampler_Noise,(rail+float2(174,-313))*.0017).a;
     ridge=p.y+(.071+.071*tilt)*p.x+(.021+.026*broad)*p.z+15*broad+2.7*patch;
     debris=smoothstep(.42,.84,gully*.47+patch*.39+broad*.20)*saturate(surface.y*1.18+.13);
    }
    float sed=abs(sin(ridge*.47+.31*sin(ridge*.69)));
    float groove=(1-smoothstep(0,.16,sed))*(1-smoothstep(.16,1.27,fwidth(ridge)));
    float occ=.61+.33*patch+.21*dapple;
    float3 base;
    float strataAO=1, rimStone=0;
    if(pier){
      float seam=abs(frac(p.y/3.5)-.5);
      float3 cement=clamp(albedo*3.15,.22,1.38)*float3(.34,.341,.32);
      float roughJoint=1-smoothstep(.001,.008+fwidth(seam),seam);
      float patina=1-smoothstep(.24,.61,patch*.7+broad*.3);
      float marker=smoothstep(.485,.492,seam)*(1-smoothstep(.492,.499,seam));
      base=cement*lerp(1,.54,patina)*(1-.4*roughJoint*fade)+float3(.043,.041,.028)*marker*fade;
    }else{
      float3 large=planar(TEXTURE2D_ARGS(_Stone,sampler_Stone),grid*.084+float3(.28,.75,.13),w).rgb;
      float3 rock=clamp((albedo*4.4+.145)*(.41+large*2.51),.082,1.66);
      rock*=lerp(float3(.132,.162,.211),float3(.381,.32,.255),saturate(broad+.25*patch));
      rock*=.81+.39*patch+.096*sin(.15*ridge)-.23*groove*(.4+fade*.6);
      rock=lerp(rock,dot(rock,float3(.25,.62,.13)).xxx,.47)*float3(.88,.97,1.08);
      float green=smoothstep(.42,.74,n.y*.62+patch*.44+broad*.36-.168+dapple*.12);
      float3 lichen=planar(TEXTURE2D_ARGS(_Moss,sampler_Moss),grid*.68,w).rgb;
      float3 plant=clamp(lichen*3.86,.32,1.51)*lerp(float3(.026,.063,.044),float3(.162,.228,.077),broad);
      if(_Mode<=.5){
       float grass=surface.y*.64+gully*.37+patch*.23+broad*.073+dapple*.16;
       // Fold and slip remain continuous across the terrain, the separate
       // limestone towers and the rooted fins, including reversed normals.
       float2 fluteUV=float2(p.x*.047+p.z*.064,p.y*.0057);
       float drain=R146Noise(fluteUV+float2(patch*.31,gully*.24));
       float streak=dapple;
       [branch] if(_R160Quality>.5&&d<420)
        streak=lerp(dapple,R146Noise(fluteUV*4.7+drain*.46),1-smoothstep(270,420,d));
       float exposed=1-smoothstep(.25,.71,surface.y);
       float runoff=smoothstep(.4,.83,.61*drain+.29*streak+.19*dapple);
       rock*=lerp(float3(1.05,1.012,.97),float3(.51,.613,.716),runoff*exposed);
       rock*=1-.19*exposed*(1-smoothstep(.06,.42,patch));
       float scree=smoothstep(.23,.64,surface.y)*smoothstep(.34,.71,gully*.74+patch*.26);
       float altitude=smoothstep(460,880,p.y);
       green=smoothstep(.58,.89,grass-altitude*.21-.092*drain);
       rock*=lerp(float3(.71,.80,.84),float3(1.16,1.09,.94),smoothstep(.22,.73,gully));
       rock=lerp(rock,rock*.73+float3(.057,.043,.028),.50*scree);
       plant=clamp(lichen*3.31+.12,.39,1.37)*
             lerp(float3(.034,.073,.044),float3(.139,.194,.081),broad*.69+patch*.31);
       green*=1-.58*scree;
       // Carbonate shelves have warm broken lips, blue-grey cavities and
       // greener wet joints. Displace the bedding coordinate, not the UVs.
       float karst=1-smoothstep(102,245,p.y);
       float bed=(p.y+.073*p.x-.037*p.z+7.1*broad+1.53*patch+.24*dapple)*.186;
       float frost=frac(bed)-.5;
       float px=max(.0005,fwidth(bed));
       float cliff=1-smoothstep(.25,.81,abs(surface.y));
       float shoulder=smoothstep(.19,.56,surface.y)*(1-smoothstep(.68,.97,surface.y));
       float readable=cliff*(1-smoothstep(.064,.35,px))*(1-smoothstep(234,650,d));
       float edge=1-smoothstep(.006,.043+px,abs(frost));
       float tip=1-smoothstep(.012,.085+px,abs(frost-.071));
       float joint=p.x*.118+p.z*.161+.082*p.y+.43*drain+.145*dapple;
       float dxFault=max(.001,fwidth(joint));
       float fault=(1-smoothstep(.003,.033+dxFault,abs(frac(joint)-.5)))*smoothstep(.26,.68,patch)*(1-smoothstep(.05,.34,dxFault));
       float cuts=saturate(edge*.89+fault*.91);
       float seam=readable*cuts;
       float water=runoff*cliff*(.58+.42*karst);
       float moss=smoothstep(.475,.76,.41*patch+.42*gully+.28*drain+.27*tip*readable);
       green=saturate(green*(.84+.16*smoothstep(.2,.67,dapple))
                    +moss*(.35*shoulder+water*.47+.22*seam)*(.74+.26*karst));
       float3 chalk=lerp(float3(.89,.95,1.02),float3(1.19,1.108,.955),saturate(.75*dapple+.43*patch));
       rock*=lerp(float3(.94,.97,1.01),chalk,.37+.48*karst);
       rock*=lerp(float3(1.04,.969,.86),float3(.77,.95,1.085),saturate(drain*.71+water*.47));
       rock*=1+.17*readable*(smoothstep(-.29,.22,frost)-.5);
       strataAO=1-.41*seam-.20*water;
       rimStone=readable*tip*(1-.63*green);
       float3 lift=float3(.073,1,-.037);
       n=normalize(n+(lift-surface*dot(surface,lift))*readable*(.26*tip-.41*edge));
       plant*=lerp(float3(.56,.83,.91),float3(1.08,1.17,.965),saturate(.72*gully+.58*dapple));
       // Use the aggregate already present on the material for the scree toe.
       float gravel=shoulder*(1-green)*(.53+.47*scree);
       rock=lerp(rock,rock*float3(.74,.81,.79)+float3(.046,.032,.018)*dapple,gravel);
       rock=lerp(rock,rock*float3(1.21,1.23,1.16),altitude*saturate(surface.y)*.51);
       // R179. High, fractured slate descends into warmer karst. Let the
       // texture already on the rock interrupt the long bedding planes.
       float fleck=saturate(2.7*albedo.g+.31*dapple);
       float chips=smoothstep(.21,.76,fleck+.23*streak);
       float limestone=karst*smoothstep(.19,.85,broad*.62+.47*gully);
       rock*=lerp(float3(.91,.968,1.04),float3(1.14,1.071,.892),limestone);
       float shelf=readable*tip*chips;
       float tuft=saturate(shoulder*.72+shelf*.59+fault*readable*.31);
       float rooting=smoothstep(.33,.72,moss*.56+gully*.36+.34*chips);
       float fern=tuft*rooting*(1-.72*altitude);
       green=saturate(green+fern*(.45+.29*karst));
       plant*=lerp(float3(.59,.72,.76),float3(1.27,1.18,.67),saturate(chips+.19*fern-.23*altitude));
       strataAO*=1-.23*fern-.16*seam*(1-chips);
       rimStone*=.56+.91*chips;
       [branch] if(_R160Quality>.5 && d<224 && _R171Night.x<.98){
         // NEW R14.42. Broken bedding has a dark foot and a chalk lip.
         // Use the existing mineral and wash fields for correlated breaks.
         float rangeFade=(1-smoothstep(86,224,d))*(1-smoothstep(.64,.98,_R171Night.x));
         float faceFade=rangeFade*readable;
         float fracture=bed*3.21+.57*drain+.142*streak+.08*fleck;
         float width=max(.002,fwidth(fracture));
         float close=faceFade*(1-smoothstep(.04,.29,width));
         float lip=frac(fracture)-.5;
         float crack=1-smoothstep(.014,.048+width,abs(lip));
         float vein=1-smoothstep(.008,.032+width,abs(lip-.068));
         float level=close*smoothstep(.19,.74,streak+.19*fleck);
         float scarp=level*(.37*vein-.49*crack);
         rock*=1+scarp;
         strataAO*=1-.18*level*crack;
         rimStone+=.49*level*vein;
         // Fines collect on flatter ledges; wet joints retain cooler mineral colour.
         // Use the opposite side of the same strike to lift the normal in daylight.
         float sill=rangeFade*saturate(shoulder+.67*shelf)*(.41+.59*gully);
         float fines=sill*smoothstep(.16,.79,.71*patch+.53*dapple-.23*chips);
         float3 earth=lerp(float3(.195,.123,.069),float3(.068,.067,.054),saturate(_R146Atlas.w+.48*water));
         rock=lerp(rock,earth*(.58+.66*fleck),fines*.81);
         green=saturate(green*(1-.48*fines)+sill*.23*moss*chips);
         strataAO*=1-.17*fines-.13*faceFade*runoff;
         n=normalize(n+(lift-surface*dot(surface,lift))*(.54*scarp));
       }
      }
      base=lerp(rock,plant,green*(_Mode>1.5?.39:1));
      float damp=saturate((.68-rough)*1.21+.36*dapple);
      base*=lerp(1,.68,saturate(damp+.35*debris));
    }
    Light sun=GetMainLight();
    float nl=saturate(dot(n,sun.direction));
    float3 sky=lerp(float3(.132,.164,.202),float3(.51,.595,.656),saturate(.51+.49*n.y));
    float3 lit=base*occ*strataAO*(sky+sun.color*(.48*nl));
    lit+=base*rimStone*float3(.33,.29,.22)*(.5+nl);
    if(_Mode>1.5)lit*=.79;
    float ridgeLight=pow(1-saturate(dot(view,n)),3)*saturate(dot(n,sun.direction)+.18);
    lit+=float3(.058,.083,.126)*ridgeLight;
    // NEW R09: secondary mineral seams at grazing angles, cool shadow valleys.
    if(!pier){
     float face=1-smoothstep(.4,.88,n.y);
     float seamDistance=abs(frac(ridge*.068+broad*.39+.115*dapple)-.5);
     float dy=fwidth(seamDistance);
     float band=(1-smoothstep(.006,.041+dy,seamDistance))*(1-smoothstep(.06,.24,dy));
     float3 summit=lerp(float3(.72,.81,.99),float3(1.19,1.08,.93),smoothstep(.12,.86,nl));
     lit*=lerp(float3(1,1,1),summit,.7*face);
     lit*=1-face*band*fade*.24;
     lit+=face*float3(.012,.016,.021)*smoothstep(.58,.93,broad)*fade;
    }
    lit=R146Day(lit,p,surface,d,.69);
    float haze=smoothstep(375,1880,d);
    if(_Mode<=.5){
     float valleyFog=1-smoothstep(-40,340,p.y);
     float3 air=lerp(float3(.222,.330,.431),float3(.329,.412,.475),saturate(p.y*.0012));
     // A cooler, denser layer pools at the feet of the towers, with
     // increasing separation between the successive ridges above it.
     float valley=smoothstep(72,475,d)*valleyFog*(.082+.126*(1-broad));
     float blue=smoothstep(194,1110,d);
     float high=smoothstep(350,760,p.y);
     float3 nearAir=lerp(float3(.084,.173,.209),float3(.198,.312,.407),high);
     // Short shelves retain a dark toe. A mist band confined to
     // ravines separates them from the next spine without a new pass.
     float foldFog=valleyFog*(1-smoothstep(.23,.79,gully))*(.48+.52*patch);
     float pockets=smoothstep(84,382,d)*(1-smoothstep(591,1050,d))*foldFog;
     lit=lerp(lit,nearAir,valley+.143*pockets);
     lit*=1-.12*foldFog*(1-smoothstep(45,203,d));
     lit=lerp(lit,air*float3(.82,.96,1.08),haze*lerp(.28,.43,valleyFog));
     lit*=lerp(float3(1.045,1.026,.993),float3(.779,.917,1.083),blue);
     lit*=1-.24*(1-smoothstep(.16,.78,surface.y))*smoothstep(.08,.86,gully)*(1-.71*blue);
    }else{
     lit=lerp(lit,float3(.237,.348,.46),haze*.51);
    }
    [branch] if(d<115)lit=R160Receiver(lit,p,n,base);
    float3 terrain=MixFog(lit,i.fog);
    [branch] if(_R171Night.x>0){
      // Converge to the rainy sky in the distance, suppress bright flat silhouettes.
      float horizon=1-smoothstep(.05,.58,-view.y);
      float layer=R146Noise(view.xz*7.2+view.y*3.1);
      float3 clouds=lerp(float3(.008,.017,.038),float3(.032,.048,.087),horizon)*(.66+.56*layer);
      float3 slope=terrain*float3(.20,.29,.38);
      float fold=R146Noise(float2(rail.x*.014,rail.y*.0048)+broad*.16);
      float flute=smoothstep(.25,.72,fold*.51+patch*.27+broad*.22);
      float hazeBank=(1-smoothstep(36,241,p.y))*smoothstep(102,340,d);
      float face=saturate(dot(surface,float3(.43,.62,.645)));
      float3 upper=lerp(float3(.004,.009,.021),float3(.016,.029,.049),face*.54+flute*.46);
      float3 rim=float3(.013,.019,.029)*saturate(surface.y)*flute;
      float3 gravel=lerp(slope,upper+rim,smoothstep(62,265,d)*.90);
      gravel+=float3(.006,.010,.016)*hazeBank*patch;
      float mist=smoothstep(215,1030,d)*(.34+layer*.22);
      terrain=lerp(terrain,lerp(gravel,clouds,mist),_R171Night.x);
    }
    return half4(terrain,1);
   }
   ENDHLSL
  }
 }
}
