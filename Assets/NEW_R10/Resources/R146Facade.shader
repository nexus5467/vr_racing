Shader "VRRacing/NewR146/Facade" {
 Properties{
  [MainTexture] _BaseMap("Surface",2D)="white"{}
  [MainColor] _BaseColor("Tint",Color)=(1,1,1,1)
  _Metallic("Metal",Range(0,1))=0
  _Smoothness("Finish",Range(0,1))=.35
  _MetallicGlossMap("Metal mask",2D)="white"{}
  _BumpMap("Normal",2D)="bump"{}
  _BumpScale("Gain",Float)=1
  _OcclusionMap("Cavities",2D)="white"{}
  _OcclusionStrength("Cavity strength",Float)=1
  _EmissionMap("Emission",2D)="white"{}
  _EmissionColor("Emission tint",Color)=(0,0,0,0)
  _Cutoff("Cutout",Float)=.5
  _Cull("Faces",Float)=2
  _Surface("Opaque",Float)=0
  _AlphaClip("Clip",Float)=0
 }
 SubShader{
  Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Geometry" "RenderType"="Opaque"}
  Pass{
   Tags{"LightMode"="UniversalForwardOnly"}
   Cull [_Cull] ZWrite On
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex LitPassVertex
   #pragma fragment Facade
   #pragma multi_compile_instancing
   #pragma multi_compile_fog
   #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
   #pragma shader_feature_local _NORMALMAP
   #pragma shader_feature_local_fragment _EMISSION
   #pragma shader_feature_local_fragment _METALLICSPECGLOSSMAP
   #pragma shader_feature_local_fragment _OCCLUSIONMAP
   #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"
   #include "../Shaders/R146Air.hlsl"
   #include "../Shaders/Light.hlsl"
   #include "R160City.cginc"
   half4 Facade(Varyings i):SV_Target{
     half4 c;
     LitPassFragment(i,c);
     float3 p=i.positionWS;
     float3 n=normalize(i.normalWS);
     float d=distance(GetCameraPositionWS(),p);
     // Bridge through-light retains the violet dusk palette.
     if(p.x< -1350){
       c.rgb*=float3(.945,.965,1.04);
       return c;
     }
     if(p.x>1100 && p.x<1840 && p.z>90 && p.z<690)
       c.rgb=R160Wall(c.rgb,p,n,d,max(0,-_Cutoff));
     float ground=saturate(n.y);
     float nearDetail=1-smoothstep(35,124,d);
     [branch] if(nearDetail>0){
       float2 face=float2(p.x*.937+p.z*.688,p.y+p.z*.31*ground);
       float tide=R146Noise(face*float2(.87,.26));
       float stain=R146Noise(face*float2(4.2,.58)+tide);
       float foot=1-smoothstep(2.68,3.83+tide*.39,p.y);
       float grime=foot*(.19+.32*stain)+.11*(1-tide)*stain;
       float2 slab=p.xz*float2(1.12,1.56);
       slab.x+=floor(slab.y)*.5;
       float2 seam=abs(frac(slab+.5)-.5);
       float joint=(1-smoothstep(.004,.021+fwidth(slab.y),min(seam.x,seam.y)))*(1-smoothstep(.05,.31,fwidth(slab.y)));
       float pavement=.69+.13*tide+.1*R146Hash(floor(slab))-.18*joint;
       c.rgb*=lerp(1,lerp(1-grime,pavement,ground*foot),nearDetail);
     }
     float3 previous=c.rgb;
     c.rgb=R146Day(c.rgb,p,n,d,.97);
     [branch] if(_R171Night.x>.001 && abs(n.y)<.43){
        float type=max(0,-_Cutoff);
        float2 cell=float2(dot(p.xz,float2(-n.z,n.x)),p.y-3.03);
        cell/=float2(2.38,3.55);
        float2 lo=abs(frac(cell)-.5);
        float chance=R146Hash(floor(cell)+floor(n.xz*14));
        float light=smoothstep(.46,.68,chance);
        float frame=1-smoothstep(.28,.365,max(lo.x*.74,lo.y));
        float3 tint=lerp(float3(.19,.51,.81),float3(1,.51,.163),step(.625,chance));
        float3 emission=0;
        if(type==1)emission=previous*1.47+float3(.12,.048,.016);
        if(type==2)emission=(previous*.54+tint*.55)*light*frame;
        if(type==3){
          float blue=smoothstep(.001,.029,previous.b-previous.r);
          emission=light*blue*tint*(.18+.43*frame);
        }
        c.rgb+=emission*_R171Night.x*(1-smoothstep(80,248,d));
     }
     return c;
   }
   ENDHLSL
  }
  UsePass "Universal Render Pipeline/Lit/DepthOnly"
  UsePass "Universal Render Pipeline/Lit/ShadowCaster"
  UsePass "Universal Render Pipeline/Lit/DepthNormals"
 }
}
