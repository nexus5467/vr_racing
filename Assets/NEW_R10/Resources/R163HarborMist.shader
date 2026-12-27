Shader "VRRacing/NewR163/HarbourVeil" {
 SubShader{
  Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-394" "DisableBatching"="True"}
  Pass{
   Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_instancing
   #include "../../NEW_R08/Shaders/Nocturne.hlsl"
   float _R160Quality;
   struct A {float4 pos:POSITION;float3 n:NORMAL;float2 uv:TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID};
   struct V {float4 clip:SV_POSITION;float3 p:TEXCOORD0;float f:TEXCOORD1;float3 n:TEXCOORD2;UNITY_VERTEX_OUTPUT_STEREO};
   V vert(A i){
     V o;UNITY_SETUP_INSTANCE_ID(i);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
     float3 p=i.pos.xyz;
     float family=floor(i.uv.x);
     // The two descending spray curtains at each fall have |normal.y| < .06.
     // The splash shelves share their material code but all have |normal.y| > .11.
     if(family==1 && abs(i.n.y)<.09){
       o.f=i.uv.x+2;o.n=i.n;
     }else{
       // Remove the convex outline entirely. Each bank has an affine surface
       // with its own pitch and height, below the deck and inside the mesh bounds.
       float2 slope=family==0?float2(.046,-.025):family==1?float2(-.025,.024):float2(.033,.041);
       p.y=(family==0?68:family==1?82:103)+dot(p.xz-float2(530,3100),slope);
       o.n=float3(-slope.x,1,-slope.y);o.f=i.uv.x;
     }
     o.clip=TransformObjectToHClip(p);o.p=p;return o;
   }
   half4 frag(V i):SV_Target{
     UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
     float3 p=i.p;
     float3 ray=route(GetCameraPositionWS())-p;
     float d=max(.01,length(ray));
     float3 view=ray/d;
     int id=(int)floor(i.f);
     bool fall=id==3;
     bool spray=fall || id==1;
     float incidence=abs(dot(i.n,view));
     float facing=smoothstep(.018,fall?.29:.145,incidence);
     float edge=smoothstep(.024,.836,frac(i.f));
     // Two moving weather scales per layer. The falling plume shears away
     // from the lip, then drifts across the shelf below the spillway.
     float2 uv=(p.xz-float2(530,3100))*(id==1?.029:id==2?.009:.0054)+float2(.41,.37)*id;
     float2 drift=_R08Clock*(id==1?float2(.044,.021):id==2?float2(.0082,-.0021):float2(.0037,-.0016));
     if(fall){uv=float2(p.x+.68*p.z,p.y)*float2(.035,.018);drift=_R08Clock*float2(-.017,.128);}
     float4 a=WEATHER(uv+drift);
     float4 b=WEATHER(uv*2.48+.19*(a.gb-.5)+drift*(fall?1.93:1.42));
     float density=.50+1.43*(a.a-.58)+.65*(b.a-.58)+.57*(a.b-.51)+.39*(b.b-.51);
     if(_R160Quality>1.5 && d<175){
       float detail=WEATHER(uv*5.3+b.ag*.19+drift*(fall?3.5:2.14)).b;
       density+=.31*(detail-.5)*(1-smoothstep(65,175,d));
     }
     float silver=saturate(.48+.61*(density-.5)+1.46*(a.g-.5)+.88*(b.r-.5));
     float3 light=lerp(float3(.067,.105,.197),float3(.34,.468,.641),silver);
     if(spray) light=lerp(light,float3(.356,.541,.68),.42);
    // An opposing, moonward density sample gives the cloud bank a silver
    // edge. Bounded extra tap only in the desktop high-quality path.
    float toward179=saturate(dot(-view,MoonDir));
    float lobes179=toward179*toward179;
    float shape179=saturate(.5+.83*(a.a-b.a));
    [branch] if(_R08Lean<.5 && _R160Quality>1.5 && d<258){
      float2 slice179=uv+drift+float2(.047,-.022)+.015*view.xz;
      float upper179=WEATHER(slice179).a;
      shape179=lerp(shape179,saturate(.53+1.76*(a.a-upper179)),1-smoothstep(162,258,d));
    }
    float glow179=lobes179*shape179*(1-saturate(density-.42));
    float floor179=1-smoothstep(77,111,p.y);
    light*=.85+.29*shape179;
    light+=float3(.24,.29,.33)*glow179+float3(.054,.067,.084)*floor179*(spray?1:.42);
     float opacity=lerp(spray?.052:.014,fall?.53:id==1?.59:id==2?.46:.61,smoothstep(.13,.91,density));
     float reach=_R160Quality>1.5?460:328;
     float fade=1-smoothstep(.65*reach,reach,d);
     return display8(air8(light,p,view,d),edge*facing*opacity*fade*smoothstep(.1,9,d));
   }
   ENDHLSL
  }
 }
}
