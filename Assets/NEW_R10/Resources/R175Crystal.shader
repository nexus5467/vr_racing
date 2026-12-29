Shader "VRRacing/Showroom/812 optical shells" {
 SubShader{
  Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Transparent+2" "RenderType"="Transparent"}
  Pass{
   Cull Back ZWrite Off ZTest LEqual Blend One OneMinusSrcAlpha
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma target 3.5
   #pragma multi_compile_instancing
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
   #include "R176Room.cginc"
   float4 _R148Bays[12];
   float _R176GlassCopy;
   struct App { float3 p:POSITION;float3 n:NORMAL;float2 tag:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID };
   struct V { float4 clip:SV_POSITION;float3 p:TEXCOORD0;float3 n:TEXCOORD1;float3 local:TEXCOORD2;float code:TEXCOORD3;UNITY_VERTEX_OUTPUT_STEREO };
   V vert(App i){
    V o;UNITY_SETUP_INSTANCE_ID(i);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.p=TransformObjectToWorld(i.p);o.n=TransformObjectToWorldNormal(i.n);
    o.clip=TransformWorldToHClip(o.p);o.local=i.p;o.code=i.tag.x;return o;
   }
   half4 frag(V i):SV_Target{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    float3 v=SafeNormalize(GetCameraPositionWS()-i.p);
    float3 n=SafeNormalize(i.n);
    float screen=step(2.5,i.code);
    float layer=i.code-screen*3;
    float rim=step(1.5,layer),inside=step(.5,layer)*(1-rim);
    float mu=saturate(dot(v,n));
    float ior=lerp(1.586,1.52,screen);
    float r=(ior-1)/(ior+1);
    float q=1-mu;
    float F=r*r+(1-r*r)*q*q*q*q*q;
    float path=rsqrt(1-(1-mu*mu)/(ior*ior));
    // The visible interface accounts for the second surface analytically.
    // The rear geometry is visible from the seat, never blended twice.
    float fresnel=2*F/(1+F);
    float3 ray=reflect(-v,n);
    float h=max(.10,ray.y);
    float2 ceiling=i.p.xz+ray.xz*((4.825-i.p.y)/h)-_R148Bays[0].xz;
    float2 hit=float2(-.374607*ceiling.x-.927184*ceiling.y,.927184*ceiling.x-.374607*ceiling.y);
    float2 corner=abs(hit)-float2(.56,1.95);
    float signedD=length(max(corner,0))+min(0,max(corner.x,corner.y))-.62;
    float width=clamp(fwidth(signedD)*.58,.026,.50);
    float loopLight=(1-smoothstep(.024,.128+width,abs(signedD)))*smoothstep(.16,.42,ray.y);
    float2 side=abs(i.p.xz+ray.xz*((3.55-i.p.y)/h)-_R148Bays[0].xz);
    float tube=1-smoothstep(.05,.19+width,abs(length(side*float2(.43,.63))-1));
    float key=(loopLight*1.65+tube*.32*smoothstep(.15,.5,ray.y))*(.61+.39*saturate(_R148Bays[0].w));
    float3 env=lerp(float3(.018,.026,.038),float3(.064,.103,.153),smoothstep(-.3,.78,ray.y));
    // Reflected curtain-wall caps and the two long oak coves are tied
    // to the room, separately for each eye. Keep the inside face quiet.
    float2 vault=i.p.xz+ray.xz*((6.87-i.p.y)/h);
    float vaultGap=abs(abs(vault.x)-2.54);
    float cover=smoothstep(.16,.41,ray.y)*(1-smoothstep(19.,23.,abs(vault.y-14)));
    float strip=exp2(-abs(vaultGap)*2.5)*cover;
    float rib=abs(frac(vault.y/6+.5)-.5);
    float canopy=(1-smoothstep(.012,.028+min(.1,fwidth(vault.y)*.15),rib))*cover;
    float t=(10.17-sign(ray.x)*i.p.x)/max(.035,abs(ray.x));
    float2 wall=i.p.yz+t*ray.yz;
    float pane=smoothstep(.25,1.,wall.x)*(1-smoothstep(4.18,4.75,wall.x))*(1-smoothstep(19.,23.,abs(wall.y-14)));
    float fin=abs(frac((wall.y+8.95)/1.5+.5)-.5);
    float seal=1-smoothstep(.018,.074+min(.21,fwidth(wall.y)*.49),fin);
    float3 outside=float3(.125,.221,.353)*pane*(1-.80*seal);
    env+=float3(1,.924,.82)*key*lerp(1,.65,screen);
    env+=(outside+float3(.35,.218,.13)*strip+float3(.076,.093,.12)*canopy)*(1-.93*inside);
    // Thin ceramic margin, following the leaning header and scuttle.
    float sceneWeight=R176Weight(_R148Bays[0].xz);
    [branch] if(sceneWeight>.001){
        float broad=length(fwidth(ray));
        float3 room=R176Room(i.p,ray,.65+min(2.3,broad*93));
        float3 baseLight=float3(.019,.033,.049)+room*(1.03+.35*rim);
        env=lerp(env,baseLight+env*.53,sceneWeight*.84*(1-.54*inside));
    }
    float s=saturate((i.local.y-.874)/.394);
    float margin=min(.76*(.802-.209*s-abs(i.local.x-.002)),min(i.local.y-.876,1.276-.062*i.local.x*i.local.x-i.local.y));
    float edgePixel182=max(.0006,fwidth(margin));
    // NEW R14.52. Code 5..6 carries fractional through-thickness
    // position only on the cut edge. 2.245 / 0.76 / 2.245 mm laminate.
    // Filter the interlayer in thickness space, never across the road.
    float cut192=screen*rim;
    float depth192=abs(i.code-5.5)*5.25;
    float blur192=clamp(fwidth(i.code)*5.25,.045,16.);
    float polymer192=saturate(.5+(.38-depth192)/blur192)*min(1.,.76/blur192);
    float band=screen*(1-smoothstep(.007,.031+edgePixel182,margin));
    // NEW R14.42. Thin bevel at the frit edge. Reflected brightness
    // follows the existing bay capture rather than a painted border.
    float width182=.0016+.68*edgePixel182;
    float bevel182=screen*saturate(1-abs(margin-.028)/width182)*(.0016/width182);
    float glint182=(.045+.11*fresnel)*(bevel182+.64*rim*screen)*(1-.71*inside);
    float absorption=1-exp2(-lerp(.026,.092,screen)*path);
    float alpha=saturate(lerp(absorption+fresnel*(1-absorption),.62,rim));
    alpha=lerp(alpha,.83,band);
    float3 tint=lerp(float3(.019,.038,.050),float3(.015,.059,.067),screen);
    float3 c=lerp(tint*absorption+env*fresnel*(1-inside*.54),float3(.022,.077,.083)+env*(.25+.22*fresnel),rim);
    c=lerp(c,float3(.007,.013,.019)+env*fresnel*.34,band);
    c+=env*float3(.81,.972,1)*glint182;
    alpha+=glint182*(1-alpha);
    float3 edge192=lerp(float3(.008,.032,.032),float3(.005,.010,.013),polymer192);
    float3 return192=env*(.078+.13*fresnel)*(1-.57*polymer192);
    c=lerp(c,edge192+return192,cut192*.82);
    alpha=lerp(alpha,.79+.16*polymer192,cut192);

    // Trace a ray through the finite slab. Project its lateral
    // displacement onto the camera plane; never pull from offscreen.
    // The opaque input excludes the shell itself. The ordinary premultiplied
    // pass remains available without a camera colour copy (including XR).
    [branch] if(_R176GlassCopy>.5 && band<.995 && inside<.5){
        float3 transmitted=refract(-v,n,rcp(ior));
        float thickness=lerp(.0027,.00525,screen);
        float3 exitPoint=i.p+transmitted*thickness*path;
        float4 clipEnd=TransformWorldToHClip(exitPoint);
        float2 screenUV=GetNormalizedScreenSpaceUV(i.clip);
        float4 projected=ComputeScreenPos(clipEnd);
        float2 delta=projected.xy/max(.03,projected.w)-screenUV;
        float2 uv=screenUV+clamp(delta,-.0025,.0025);
        float border=1-smoothstep(.485,.498,max(abs(uv.x-.5),abs(uv.y-.5)));
        float confidence=border*(1-band)*(.35+.51*q+.14*rim);
        float3 through=SampleSceneColor(saturate(uv));
        float3 absorp=lerp(float3(.995,.999,1.),float3(.951,.992,.986),screen);
        c+=through*absorp*confidence*(1-alpha);
        alpha+=confidence*(1-alpha);
    }
    return half4(min(c,.997),alpha);
   }
   ENDHLSL
  }
 }
}
