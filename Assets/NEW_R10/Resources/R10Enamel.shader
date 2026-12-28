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
  Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry-10"}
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
   #include "R156Paint.cginc"
   #include "../Shaders/R172Coat.hlsl"
   #include "../Shaders/R166Marks.hlsl"
   #include "../Shaders/R167Panel.hlsl"
   #include "R156BodySeam.cginc"
   float4x4 _R13Local;
   float4 _R144Sky,_R144Bounce,_R144Source,_R144Edges,_R144Beam,_R144Water;
   // R165. Camera-free local reflection of the real terminal light planes.
   // No extra texture or per-car material is required. The uniform branch
   // stays closed everywhere before the original apron.
   float4 _R165Arrival,_R165Axes;
   float3 pierLocal(float3 d){
    return float3(dot(d.xz,_R165Axes.xy),d.y,dot(d.xz,_R165Axes.zw));
   }
   float pierRibbon(float sdf,float radius,float rough){
    float w=rough+.62*fwidth(sdf);
    return saturate((radius+w-abs(sdf))/(2*w))*min(1,2*radius/(radius+w));
   }
   void pierLight(float3 ws,float3 n,float3 ray,float coat,float3 paint,
                  inout float3 env,inout float3 color){
    float3 p=pierLocal(ws-_R165Arrival.xyz);
    float3 r=pierLocal(ray);
    float3 axis=pierLocal(n);
    float gate=_R165Arrival.w*(1-smoothstep(3.5,7.4,abs(p.x)))*(1-smoothstep(4.1,11.1,abs(p.z)));
    float rough=.054+.55*(1-coat)*(1-coat);
    float2 slope=r.xz/max(.115,r.y);
    float upper=smoothstep(.12,.35,r.y);
    // A pair of neutral diffusers straddle the car beneath the circular frame.
    float2 rail=p.xz+slope*(5.89-p.y);
    float sd=abs(rail.x)-3.4;
    float atten=1-smoothstep(3.19,3.84+rough,abs(rail.y));
    float hot=pierRibbon(sd,.1215,rough)*6.87+1.66*exp2(-abs(sd)*2.52);
    float3 panel=rail.x<0?float3(1,.763,.573):float3(.592,.828,1);
    float3 light=panel*(hot*upper*atten);
    float2 top=p.xz+slope*(8.37-p.y);
    float rad=length(top);
    float band=pierRibbon(rad-4.75,.111,rough+.065);
    float inner=pierRibbon(rad-3.7,.108,rough+.065);
    light+=upper*(float3(.86,.94,1)*(band*5.26+.75*exp2(-abs(rad-4.75)*1.9))+
               float3(1,.48,.162)*(2.72*inner+.31*exp2(-abs(rad-3.7)*1.9)));
    // Directional return from the rear glazing, with a cooler open apron.
    float travel=(19.8-p.z)/max(.21,r.z);
    float2 facade=p.xy+travel*r.xy;
    float wall=smoothstep(.24,.63,r.z)*(1-smoothstep(21,27,abs(facade.x)));
    float row=exp2(-1.6*abs(facade.y-8.4))+.41*exp2(-1.94*abs(facade.y-2.02));
    float windows=smoothstep(6.7,9.2,abs(facade.x))*(1-smoothstep(7,9,abs(facade.y-5.4)));
    light+=wall*(float3(.063,.72,1.17)*row+float3(.77,.391,.164)*windows);
    float2 tile=p.xz+r.xz*(p.y/max(.073,-r.y));
    float rim=length(tile)-5.57;
    light+=float3(.122,.72,.617)*smoothstep(.062,.25,-r.y)*
        (1.87*pierRibbon(rim,.066,rough+.11)+.54*exp2(-abs(rim)*1.8));
    float cool=saturate(dot(axis,float3(.55,.809,.21)));
    float warm=saturate(dot(axis,float3(-.51,.755,-.4)));
    float3 diffuse=float3(.188,.146,.106)*warm+float3(.104,.166,.243)*cool;
    color+=paint*gate*diffuse*(.64+.36*smoothstep(.2,.82,p.y));
    env=env*(1-.22*gate*upper)+gate*light;
   }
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
    o.ws=TransformObjectToWorld(i.p.xyz);
    o.n=TransformObjectToWorldNormal(i.n);
    if(_Finish.z<2.5)R167Bend(o.ws,o.n,7);
    o.clip=TransformWorldToHClip(o.ws);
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
    float3 panel=n;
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
    // Same grain in metres as R147Finish. Keep it below the clear coat and
    // locked to the source mesh, even several kilometres from the origin.
    float2 uv=i.local.xy+float2(.72,-.81)*i.local.z;
    float2 dx=ddx(uv),dy=ddy(uv);
    float fine=1-smoothstep(1.44,10.24,rangeSq);
    float flake=0;float2 mica178=0;
    // Filter base-layer tangent relief beneath the sprayed varnish.
    float3 film=wheel?n:SafeNormalize(lerp(n,panel,.42*clear*step(.5,_Finish.z)));
    [branch] if(!wheel&&fine>0&&_R10Capture.w==0){
     float2 grain=SAMPLE_TEXTURE2D_GRAD(_R12Grain,sampler_R12Grain,uv*5.4,dx*5.4,dy*5.4).ra;
     grain=(grain-float2(.594,.510))*fine;
     flake=dot(grain,float2(.66,.34));mica178=grain;
     // Convert car-space relief to world axes, independent of eye and heading.
     film=SafeNormalize(film+mul(R156Peel(grain,dx,dy),(float3x3)_R13Local)*clear*(1-.78*_Finish.w));
    }
    if(_Finish.w>.5)film=R174FoldNormal(film,i.local);
    float3 ray=reflect(-v,film);
    float edge=1-saturate(dot(n,v));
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
    float scatter=exp2((facing-1)*10);
    float3 lit=R156Base(paint,fill+direct*(1.16*key),direct,sky,metal,clear,edge,
                       key,scatter,flake,lerp(1,body.y,active),n.y);
    // The 160 px faces subtend about 93 degrees. Match the mip to the
    // reflected angular footprint including the view direction at close range.
    float3 nx=ddx(film),ny=ddy(film);
    float variance=dot(nx,nx)+dot(ny,ny);
    float3 rx=ddx(ray),ry=ddy(ray);
    float footprint=max(dot(rx,rx),dot(ry,ry));
    float mip=.42+.5*log2(1+7300*footprint)+3.4*(1-coat)*(1-coat)+.32*edge;
    float wheelMip=2.03+1.73*saturate(variance*145)+3.5*(1-coat)*(1-coat)+.34*edge;
    // Reuse the filtered route sample. A smoother film has a tighter
    // angular response on the 812, without sharpening high-variance edges.
    // Give every painted body a readable skyline on wide panels. High
    // gradients use the original footprint to keep the silhouette stable.
    mip-= (.16+.075*_Finish.w)*clear/(1+4200*footprint);
    float lip=0;
    [branch] if(_Finish.w>.5){
        lip=R168Return(i.local,n.y);
        mip+=1.48*lip;
        // The long side panels are polished, but their very narrow skyline
        // bands should not resolve as hard stripes from the 160-pixel atlas.
        mip+=.39*(1-smoothstep(.23,.71,abs(n.y)));
    }
    float3 env=R10Env(ray,wheel?wheelMip:min(4.6,mip));
    float lum=dot(env,float3(.22,.69,.09));
    // Lift the actual skyline in the LDR captures, preserving the relative
    // brightness of the dark road, warm city windows and tunnel lights.
    env*=wheel?1.05+1.66*lum*lum:1.33+1.54*smoothstep(.092,.49,lum)+.79*lum*lum;
    env*=1-.79*_R144Sky.w*active;
    env+=sky*(wheel?.055+.26*smoothstep(-.16,.52,ray.y):.018+.32*smoothstep(-.045,.24,ray.y))+bounce*(1.1+edge);
    // In the deep tunnel the probe has almost no horizon. Reflect a broad
    // return from the water above the side panels. Keep the darker wake,
    // the wheel finish and the shallow section's existing highlights.
    [branch] if(_R144Water.z>.003&&!wheel){
     float deep=saturate(_R144Water.z*2.6)*(1-smoothstep(.20,.52,sky.g));
     float shoulder=(1-n.y*n.y)*smoothstep(-.55,.29,ray.y);
     env+=sky*float3(.22,1,.93)*deep*(.09+.64*shoulder);
    }
    [branch] if(_R165Arrival.w>0&&!wheel)
        pierLight(i.ws,n,ray,coat,paint,env,lit);
    [branch] if(_Finish.w>.5){
        env=R172Local(env,i.ws,ray,mip,lip);
        env+=R172Lights(i.ws,ray,footprint+variance)*(1-.67*lip)*_R171Night.x;
    }
    float3 spec=R156Reflection(env,paint,metal,coat,clear,edge);
    [branch] if(_Finish.w>.5)
        spec=R172Clear(env,paint,metal,clear,edge,footprint);
    [branch] if(wheel){
     // Wheel_02 puts white spokes and sidewall lettering in the same
     // atlas. Only its metallic pixels get a polished return. Wheel_03
     // has a painted hub and a separate occlusion map. Both retain
     // authored tangent normals, tread relief and the printed sidewall.
     float polished=smoothstep(.20,.66,metal);
     float3 incident=fill*.88+direct*(.64*key);
     lit=paint*incident*lerp(.74,.53,polished);
     float3 rubber=sky*(.004+.019*edge*edge)*(.38+.62*top);
     float3 rim=env*(.074+.16*edge*edge*edge*edge*edge)+direct*(.093*key*scatter);
     spec=lerp(rubber,rim,polished);
    }else{
     // The factory clear coat already includes the air interface. Do
     // not apply a second white rim to the 812 at grazing incidence.
     spec+=R168Varnish(direct,paint,facing,key,coat,metal,clear,
                        variance*1.3+footprint*.34,_Finish.w);
    }
    spec*=1-.82*lip;
    [branch] if(_Finish.w>.5){
       spec=R174Coat(spec,paint,flake,edge,fine,footprint);
       float width178=max(dot(dx,dx),dot(dy,dy));
       float micro=fine*(1-smoothstep(.00000018,.000004,width178));
       lit+=clear*R178Mica(paint,mica178,micro,facing,edge,metal,
          .56*(fill+direct*key)+min(env,2)*.33)*(1-lip);
    }
    [branch] if(!wheel&&fine>0&&_R10Capture.w==0){
       float shell182=(_R155Layer>1.5&&_R155Layer<3.5)?step(410.0/2048.0,frac(i.uv.y)):1;
       spec=R182Polish(spec,uv,dx,dy,fine*clear*(1-lip)*shell182,
                       .62*(fill+direct*key)+.38*min(env,2),facing,edge,footprint);
    }
    lit+=wheel?spec/(1+.42*max(spec.x,max(spec.y,spec.z))):R156Shoulder(spec);
    lit*=ao*lerp(1,.55+.45*smoothstep(.06,.53,body.y),active);
    if(_Finish.w>.5)lit=R156DoorFold(lit,i.local);
    if(!wheel)lit=R166Score(lit,i.ws,n,-1);
    float peak=max(lit.r,max(lit.g,lit.b));
    float extra=max(0,peak-.454);
    lit*=(min(peak,.454)+.508*extra/(extra+.508))/max(.0001,peak);
    return half4(lit,1);
   }
   ENDHLSL
  }
  // Keep a primed camera depth buffer aligned with the bent painted shell.
  Pass {
   Name "DepthOnly"
   Tags { "LightMode"="DepthOnly" }
   Cull [_Cull] ZWrite On ColorMask R
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex depth167
   #pragma fragment depth167Frag
   #pragma multi_compile_instancing
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "../Shaders/R167Panel.hlsl"
   CBUFFER_START(UnityPerMaterial)
    float4 _BaseColor,_BaseMap_ST,_Finish;
    float _BumpScale,_OcclusionStrength,_R154Band;
    float4 _R155Pigment;
    float _R155Layer;
   CBUFFER_END
   struct AD {float4 p:POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
   struct BD {float4 clip:SV_POSITION; UNITY_VERTEX_OUTPUT_STEREO };
   BD depth167(AD i){
    BD o; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    float3 p=TransformObjectToWorld(i.p.xyz),n=0;
    if(_Finish.z<2.5)R167Bend(p,n,7);
    o.clip=TransformWorldToHClip(p);return o;
   }
   half depth167Frag(BD i):SV_Target{return i.clip.z;}
   ENDHLSL
  }
  UsePass "Universal Render Pipeline/Lit/ShadowCaster"
 }
}
