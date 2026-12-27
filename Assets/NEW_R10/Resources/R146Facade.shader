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
     bool city=p.x>1100 && p.x<1840 && p.z>90 && p.z<690;
     float type=max(0,-_Cutoff);
     if(city)c.rgb=R160Wall(c.rgb,p,n,d,type);
     float ground=saturate(n.y);
     float nearDetail=1-smoothstep(35,124,d);
     [branch] if(nearDetail>0){
       float2 face=float2(p.x*.937+p.z*.688,p.y+p.z*.31*ground);
       float tide=R146Noise(face*float2(.87,.26));
       float stain=R146Noise(face*float2(4.2,.58)+tide);
       float foot=1-smoothstep(2.68,3.83+tide*.39,p.y);
       float grime=foot*(.19+.32*stain)+.11*(1-tide)*stain;
       // R179. R160Wall already supplies joints for imported pavement.
       // Use one course of setts, with a darker, rain-soaked plinth.
       if(ground>.45 && foot>.001){
         float pavement=.73+.13*tide+.1*stain-.14*_R146Atlas.w;
         if(!city||type!=4){
           float2 slab=p.xz*float2(1.12,1.56);
           float2 pixel=max(.001,fwidth(slab)*.55);
           slab.x+=floor(slab.y)*.5;
           float2 edge=abs(frac(slab+.5)-.5);
           float2 gap=1-smoothstep(.004-pixel,.012+pixel,edge);
           float fade=1-smoothstep(.055,.28,max(pixel.x,pixel.y));
           pavement+=fade*(.12*(R146Hash(floor(slab))-.5)-.23*max(gap.x,gap.y));
         }
         c.rgb*=lerp(1,lerp(1-grime,pavement,ground*foot),nearDetail);
       }else{
         c.rgb*=1-grime*nearDetail;
       }
       [branch] if(city && abs(n.y)<.26 && (type==0||type==3)){
          // Keep glass, signs and saturated paint intact. Work in the wall
          // tangent so pilasters turn at corners and reveals cast downwards.
          float hi=max(c.r,max(c.g,c.b)),lo=min(c.r,min(c.g,c.b));
          float stone=1-smoothstep(.28,.63,(hi-lo)/max(.02,hi));
          float2 wall=float2(dot(p.xz,float2(-n.z,n.x)),p.y-2.83);
          float2 bond=wall/float2(1.36,.81);
          float2 pix=max(.001,fwidth(bond)*.65);
          float2 cell=frac(bond);
          float2 seam=1-smoothstep(.004-pix,.011+pix,min(cell,1-cell));
          float mortar=max(seam.x,seam.y);
          float cap=R160Band(cell.y-.033,.013,pix.y);
          float detail=nearDetail*stone*(1-smoothstep(.035,.28,max(pix.x,pix.y)));
          float variation=R146Hash(floor(bond))-.5;
          float skirt=1-smoothstep(.38,.42+pix.y,wall.y);
          float sill=R160Band(wall.y-.43,.031,pix.y);
          float water=foot*stain*_R146Atlas.w;
          c.rgb*=1+detail*(.129*variation-.27*mortar+.148*cap-.26*skirt+.32*sill-.36*water);
       }
     }
     float3 previous=c.rgb;
     c.rgb=R146Day(c.rgb,p,n,d,.97);
     [branch] if(_R171Night.x>.001 && abs(n.y)<.43){
        // The opaque material type is shared with the daylight pass.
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
        float night=_R171Night.x;
        c.rgb+=emission*night*(1-smoothstep(80,248,d));
        // Reuse the source glass mask. Relay depth only to real glazing
        // so the edge paint, atlas signs and opaque walls stay opaque.
        float3 view=normalize(GetCameraPositionWS()-p);
        if(type==1 && d<157){
          float3 local=TransformWorldToObject(p);
          float width=abs(local.x)<1.46?2.82:2.21;
          float center=abs(local.x)<1.46?0:sign(local.x)*2.68;
          float2 q=float2((local.x-center)/width+.5,(local.y-.155)/2.87);
          if(local.z<-.545&&min(q.x,q.y)>0&&max(q.x,q.y)<1){
            float seed=R146Hash(floor(TransformObjectToWorld(float3(0,0,0)).xz*.5)+center);
            float3 r=R172Room(c.rgb,n,view,q,TransformWorldToObjectDir(view).xy,seed,1,d);
            c.rgb=lerp(c.rgb,r,night);
          }
        }else if(type==2&&d<157){
          float2 eye=float2(dot(view.xz,float2(-n.z,n.x)),view.y);
          float3 r=R172Room(c.rgb,n,view,frac(cell),eye,chance,1-step(6.21,p.y),d);
          c.rgb=lerp(c.rgb,r,night*.92);
        }
        if(city && d<165){
          float2 wall=float2(dot(p.xz,float2(-n.z,n.x)),p.y-2.83);
          float2 tile=wall/float2(2.7,3.16);
          float2 edge=min(frac(tile),1-frac(tile));
          float seam=1-smoothstep(.002,.011+fwidth(tile.y),edge.y);
          float bleach=R146Noise(wall*float2(.87,.34));
          float patina=bleach;
          [branch] if(_R172CityLevel>.5 && d<99)patina=lerp(bleach,R146Noise(wall*float2(3.51,.45)+bleach),1-smoothstep(59,99,d));
          float ledge=1-smoothstep(.006,.023+fwidth(tile.y),abs(frac(tile.y)-.039));
          float feet=(1-smoothstep(2.83,4.86+bleach*.52,p.y));
          float near=night*(1-smoothstep(78,165,d));
          float facade=near*(type==1||type==2?.20:1);
          c.rgb*=1+facade*(.115*(patina-.5)-.22*seam-.23*feet);
          c.rgb+=facade*(float3(.005,.010,.019)*(.39+.59*bleach)+float3(.009,.014,.023)*ledge);
          // Warm / turquoise spill at the foot of shopfronts, segmented
          // by facade direction and street block, rather than screen UV.
          float panel=R146Hash(floor(p.xz/9.7));
          float3 spill=lerp(float3(.012,.054,.068),float3(.088,.041,.015),step(.42,panel));
          float cone=1-smoothstep(0,3.78,abs(p.y-5.49));
          float u=frac(wall.x/6.83+panel);
          c.rgb+=facade*spill*cone*cone*(.18+.44*patina)*smoothstep(.07,.45,min(u,1-u));
        }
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
