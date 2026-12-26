Shader "VRRacing/NewR10/Enamel" {
 Properties{
  [MainColor] _BaseColor("Pigment",Color)=(.73,.014,.025,1)
  [MainTexture] _BaseMap("Livery",2D)="white"{}
  [Normal] _BumpMap("Panel normal",2D)="bump"{}
  _BumpScale("Normal strength",Float)=1
  _MetallicGlossMap("Metallic and smoothness",2D)="black"{}
  _OcclusionMap("Occlusion",2D)="white"{}
  _OcclusionStrength("Occlusion strength",Float)=0
  _Finish("Coat / Metal / Maps / 812 return",Vector)=(1,.14,0,1)
  _Cull("Cull",Float)=2
  [HideInInspector] _R154Band("Rally stripe",Float)=0
  [HideInInspector] _R155Pigment("Linear paint and metal",Vector)=(0,0,0,0)
  [HideInInspector] _R155Layer("Paint atlas",Float)=0
 }
 SubShader{
  Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
  Pass{
   Cull [_Cull] ZWrite On
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_instancing
   #pragma multi_compile_local _ _R153_NORMAL_MAP _R154_LIVERY
   #include "../Shaders/Light.hlsl"
   #if defined(_R154_LIVERY)
    #include "R154Livery.cginc"
   #endif
   TEXTURE2D(_BaseMap);SAMPLER(sampler_BaseMap);
   TEXTURE2D(_MetallicGlossMap);SAMPLER(sampler_MetallicGlossMap);
   TEXTURE2D(_OcclusionMap);SAMPLER(sampler_OcclusionMap);
   TEXTURE2D(_R12Grain);SAMPLER(sampler_R12Grain);
   #if defined(_R153_NORMAL_MAP)
    TEXTURE2D(_BumpMap);SAMPLER(sampler_BumpMap);
   #endif
   CBUFFER_START(UnityPerMaterial)
    float4 _BaseColor,_BaseMap_ST,_Finish;
    float _BumpScale,_OcclusionStrength,_R154Band;
    float4 _R155Pigment;
    float _R155Layer;
   CBUFFER_END
   #include "R155Paint.cginc"
   float4x4 _R13Local;
   float4 _R144Sky,_R144Bounce,_R144Source,_R144Edges,_R144Beam,_R144Water;
   struct App {
    float4 p:POSITION;float3 n:NORMAL;float2 uv:TEXCOORD0;
    #if defined(_R153_NORMAL_MAP)
     float4 tangent:TANGENT;
    #endif
    UNITY_VERTEX_INPUT_INSTANCE_ID
   };
   struct V {
    float4 clip:SV_POSITION;float3 ws:TEXCOORD0;float3 n:TEXCOORD1;
    float3 local:TEXCOORD2;float2 uv:TEXCOORD3;
    #if defined(_R153_NORMAL_MAP)
     float4 tangent:TEXCOORD4;
    #endif
    UNITY_VERTEX_OUTPUT_STEREO
   };
   V vert(App i){
    V o;UNITY_SETUP_INSTANCE_ID(i);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.ws=TransformObjectToWorld(i.p.xyz);o.clip=TransformWorldToHClip(o.ws);
    o.n=TransformObjectToWorldNormal(i.n);
    o.local=i.p.xyz*length(GetObjectToWorldMatrix()._m00_m10_m20);
    o.uv=TRANSFORM_TEX(i.uv,_BaseMap);
    #if defined(_R153_NORMAL_MAP)
     o.tangent=float4(TransformObjectToWorldDir(i.tangent.xyz,false),i.tangent.w*GetOddNegativeScale());
    #endif
    return o;
   }
   half4 frag(V i):SV_Target{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    float3 sight=GetCameraPositionWS()-i.ws;
    float rangeSq=dot(sight,sight);
    float3 v=sight*rsqrt(max(.000001,rangeSq));
    float3 n=SafeNormalize(i.n);
    #if defined(_R153_NORMAL_MAP)
     float3 detail=UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,i.uv),_BumpScale);
     float3 axis=i.tangent.xyz-n*dot(n,i.tangent.xyz);
     if(dot(axis,axis)>.0001&&abs(i.tangent.w)>.5){
      float3 t=SafeNormalize(axis);
      n=SafeNormalize(t*detail.x+cross(n,t)*sign(i.tangent.w)*detail.y+n*detail.z);
     }
    #endif
    // Preserve the two-sided R08 shell and the separate 812 inner-return AO.
    if(_Finish.z==0&&_Finish.w==0&&dot(n,v)<0)n=-n;
    float3 paint=_BaseColor.rgb,atlas=1;
    float coat=_Finish.x,metal=_Finish.y;
    float ao=1-.82*_Finish.w*smoothstep(.07,1,i.uv.x);
    [branch] if(_Finish.z>.5){
     atlas=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb;
     paint*=atlas;
     [branch] if(_Finish.z>1.5){
      float4 mask=SAMPLE_TEXTURE2D(_MetallicGlossMap,sampler_MetallicGlossMap,i.uv);
      metal=.04+.75*mask.r;coat=.11+.69*mask.a;
      ao=lerp(1,SAMPLE_TEXTURE2D(_OcclusionMap,sampler_OcclusionMap,i.uv).g,_OcclusionStrength);
     }
    }
    #if defined(_R154_LIVERY)
     paint=R154Livery(i.local,_R154Band,_R155Pigment);
     if(_R155Pigment.w>0)metal=_R155Pigment.w;
    #else
     R155Coat(atlas,_BaseColor.rgb,i.uv,coat,paint,metal);
     // Use the final panel colour for the scalar finish, as in R147Finish.
     if(_Finish.z==1)coat+=max(0,.78-coat)*smoothstep(.044,.245,max(paint.r,max(paint.g,paint.b)));
    #endif
    bool wheel=_Finish.z>2.5;
    float clear=smoothstep(.16,.77,coat);
    float pearl=smoothstep(.25,.67,min(paint.r,min(paint.g,paint.b)));
    float3 ray=reflect(-v,n);
    float edge=1-saturate(dot(n,v));
    float grazing=edge*edge*edge*edge*edge;
    float fresnel=.047+.73*grazing;
    // Same grain in metres as R147Finish. Keep it below the clear coat and
    // locked to the source mesh, even several kilometres from the origin.
    float2 uv=(i.local.xy+float2(.72,-.81)*i.local.z)*6.1;
    float2 dx=ddx(uv),dy=ddy(uv);
    float fine=1-smoothstep(1.44,10.24,rangeSq);
    float flake=0;
    [branch] if(!wheel&&fine>0&&_R10Capture.w==0){
     float2 grain=SAMPLE_TEXTURE2D_GRAD(_R12Grain,sampler_R12Grain,uv,dx,dy).ra;
     flake=dot(grain-float2(.594,.510),float2(.66,.34))*fine;
    }
    // Cabin light is evaluated once per car. Its beam is in car axes,
    // whereas doors, bumpers and fenders each have their own mesh axes.
    float active=_R144Edges.w;
    float3 body=mul(_R13Local,float4(i.ws,1)).xyz;
    float3 beam=mul(_R144Beam.xyz,(float3x3)_R13Local);
    Light sun=GetMainLight();
    float3 l=SafeNormalize(lerp(sun.direction,beam,active));
    float3 direct=lerp(min(sun.color,1.6)*R10Night(),_R144Source.rgb,active);
    float3 sky=lerp(R10Night(),_R144Sky.rgb,active);
    float3 bounce=_R144Bounce.rgb*active;
    float top=saturate(.49+.51*n.y);
    float key=saturate(dot(n,l));
    float facing=saturate(dot(ray,l));
    float3 fill=sky*lerp(float3(.14,.116,.095),float3(.54,.56,.60),top);
    fill+=bounce*(.61+.73*top);
    [branch] if(_R144Water.z>.003&&_R144Beam.w>.5){
     float2 w=sin(float2(dot(body,float3(6,2,4)),dot(body,float3(-2,5,7)))+_R144Water.xy);
     float band=saturate(1-abs(w.x*.59+w.y*.52)*2.2);
     fill+=float3(.042,.293,.321)*band*band*top*_R144Water.z;
    }
    float3 lit=paint*(fill+direct*(1.16*key))*(1-.3*metal);
    float transmission=1-clear*(.075+.238*pearl+.67*grazing);
    lit*=transmission*lerp(1,.79+.21*key*key,clear*(1-pearl));
    float scatter=exp2((facing-1)*10);
    lit+=paint*clear*((.18+.27*metal)*scatter*direct+.022*(1-pearl)*(1-key)*sky+
                     flake*(.058*sky+.126*scatter*direct));
    // Filter the two nearest route captures by normal variance. They already
    // contain the night and seabed colours. Restore headroom to bright texels.
    float3 nx=ddx(n),ny=ddy(n);
    float variance=dot(nx,nx)+dot(ny,ny);
    float blur=saturate(variance*145);
    float3 env=R10Env(ray,.68+1.73*blur+3.5*(1-coat)*(1-coat)+.34*edge+(wheel?1.35:0));
    float lum=dot(env,float3(.22,.69,.09));
    env*=1.05+1.66*lum*lum;
    env*=1-.79*_R144Sky.w*active;
    env+=sky*(.055+.26*smoothstep(-.16,.52,ray.y))+bounce*(1.1+edge);
    // In the deep tunnel the probe has almost no horizon. Reflect a broad
    // return from the water above the side panels. Keep the darker wake,
    // the wheel finish and the shallow section's existing highlights.
    [branch] if(_R144Water.z>.003&&!wheel){
     float deep=saturate(_R144Water.z*2.6)*(1-smoothstep(.20,.52,sky.g));
     float shoulder=(1-n.y*n.y)*smoothstep(-.55,.29,ray.y);
     env+=sky*float3(.22,1,.93)*deep*(.09+.64*shoulder);
    }
    float3 spec=env*(.34*coat+.74*clear)*(fresnel+.049*metal*paint);
    // Keep the integrated solar glint bounded at sharp creases in stereo.
    float spread=1+min(30,variance*260);
    float glint=exp2((facing-1)*390/spread)/spread;
    spec+=direct*clear*key*(.147*exp2((facing-1)*47)+2.18*glint);
    [branch] if(wheel){
     // Wheel_02 puts white spokes and sidewall lettering in the same
     // atlas. Only its metallic pixels get a polished return. Wheel_03
     // has a painted hub and a separate occlusion map. Both retain
     // authored tangent normals, tread relief and the printed sidewall.
     float polished=smoothstep(.20,.66,metal);
     float3 incident=fill*.88+direct*(.64*key);
     lit=paint*incident*lerp(.74,.53,polished);
     float3 rubber=sky*(.004+.019*edge*edge)*(.38+.62*top);
     float3 rim=env*(.074+.16*grazing)+direct*(.093*key*scatter);
     spec=lerp(rubber,rim,polished);
    }
    lit+=spec/(1+.42*max(spec.x,max(spec.y,spec.z)));
    lit*=ao*lerp(1,.55+.45*smoothstep(.06,.53,body.y),active);
    float peak=max(lit.r,max(lit.g,lit.b));
    float extra=max(0,peak-.454);
    lit*=(min(peak,.454)+.508*extra/(extra+.508))/max(.0001,peak);
    return half4(lit,1);
   }
   ENDHLSL
  }
  UsePass "Universal Render Pipeline/Lit/DepthOnly"
  UsePass "Universal Render Pipeline/Lit/ShadowCaster"
 }
}
