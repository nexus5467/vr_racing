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
    float fade=1-smoothstep(54,250,d);
    float rough=.76;
    [branch] if(d<253){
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
    float groove=1-smoothstep(0,.16,sed);
    float occ=.61+.33*patch+.21*dapple;
    float3 base;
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
       float2 fluteUV=float2(p.x*.047+p.z*.064,p.y*.0057);
       float drain=R146Noise(fluteUV+float2(patch*.31,gully*.24));
       float streak=R146Noise(fluteUV*4.7+drain*.46);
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
       rock=lerp(rock,rock*float3(1.21,1.23,1.16),altitude*saturate(surface.y)*.51);
      }
      base=lerp(rock,plant,green*(_Mode>1.5?.39:1));
      float damp=saturate((.68-rough)*1.21+.36*dapple);
      base*=lerp(1,.68,saturate(damp+.35*debris));
    }
    Light sun=GetMainLight();
    float nl=saturate(dot(n,sun.direction));
    float3 sky=lerp(float3(.132,.164,.202),float3(.51,.595,.656),saturate(.51+.49*n.y));
    float3 lit=base*occ*(sky+sun.color*(.48*nl));
    if(_Mode>1.5)lit*=.79;
    float ridgeLight=pow(1-saturate(dot(view,n)),3)*saturate(dot(n,sun.direction)+.18);
    lit+=float3(.058,.083,.126)*ridgeLight;
    // NEW R09: secondary mineral seams at grazing angles, cool shadow valleys.
    if(!pier){
     float face=1-smoothstep(.4,.88,n.y);
     float seamDistance=abs(frac(ridge*.068+broad*.39+.115*dapple)-.5);
     float band=1-smoothstep(.006,.041+fwidth(seamDistance),seamDistance);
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
     lit=lerp(lit,air,haze*lerp(.22,.4,valleyFog));
    }else{
     lit=lerp(lit,float3(.237,.348,.46),haze*.51);
    }
    return half4(MixFog(lit,i.fog),1);
   }
   ENDHLSL
  }
 }
}
