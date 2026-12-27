Shader "VRRacing/NewR08/LaminatedWindshield"
{
 Properties{
  _Clarity("Central tint",Range(0,.2))=.046
  _Glare("Dashboard reflection",Range(0,1))=.32
 }
 SubShader{
  Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Transparent+10" "RenderType"="Transparent" "DisableBatching"="True"}
  Pass{
   Cull Back ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_instancing
   #include "../../NEW_R10/Shaders/Light.hlsl"
   CBUFFER_START(UnityPerMaterial)
   float _Clarity,_Glare;
   CBUFFER_END
   float4 _R11Wet;
   float4 _R144Sky, _R144Bounce;
   float3 Buckets(float2 p){
    float3 h=frac(p.xyx*float3(.1031,.103,.0973));
    h+=dot(h,h.yxz+33.33);
    return frac((h.xxy+h.yzz)*h.zyx);
   }
   // Two parallel linkages. Track the last blade crossing in the local plane of the curved glass.
   float Sweep(float2 p,float a,float phase,inout float wet){
    float2 dir=float2(-cos(a),sin(a));
    float along=dot(p,dir);
    float aa=max(.001,fwidth(along));
    float rad=length(p);
    float crossing=acos(clamp(1-2*(atan2(max(p.y,.0001),-p.x)-.11)/1.34,-1,1))*.159155;
    float age=min(frac(phase-crossing),frac(phase+crossing));
    float wedge=smoothstep(.022,.085,p.y)*(1-smoothstep(.68,.71,rad))*smoothstep(.085,.112,rad)
      *smoothstep(-.005,.024,-p.x-.12*p.y);
    wet*=lerp(1,.016+.76*smoothstep(.056,.65,age),wedge);
    float z=dot(p,dir.yx*float2(1,-1));
    float blade=(1-smoothstep(.007,.007+aa,abs(z)))*smoothstep(.089,.10,along)*(1-smoothstep(.69,.70,along));
    float arm=(1-smoothstep(.005,.005+aa,abs(z-.011*sin(saturate(along/.43)*3.14))))*step(0,along)*step(along,.43);
    return max(blade,arm);
   }
   struct MeshData{float4 v:POSITION;UNITY_VERTEX_INPUT_INSTANCE_ID};
   struct Varyings{float4 p:SV_POSITION;float3 pos:TEXCOORD0;float3 eye:TEXCOORD1;float3 w:TEXCOORD2;UNITY_VERTEX_OUTPUT_STEREO};
   Varyings vert(MeshData v){
    Varyings o;UNITY_SETUP_INSTANCE_ID(v);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.p=TransformObjectToHClip(v.v.xyz);
    o.w=TransformObjectToWorld(v.v.xyz);
    o.pos=v.v.xyz;o.eye=TransformWorldToObject(GetCameraPositionWS());
    return o;
   }
   half4 frag(Varyings i):SV_Target{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    float3 p=i.pos;float3 v=normalize(i.eye-p);
    // The 812 source shell has inside and outside faces. Use its local dimensions in metres.
    float t=saturate((p.y-.824)/.394);
    float x=p.x-.011+.004*t;
    float u=x/(.804-.212*t);
    float side=(1-abs(u))*.69;
    float top=1.215-.063*x*x-p.y;
    float edge=min(2.15*top,min(side,2.15*(p.y-.832)));
    float a=max(.00075,fwidth(edge));
    float enamel=1-smoothstep(.039-a,.039+a,edge);
    float2 stamp=float2(x,p.y*2.18)*153;
    float aa=max(fwidth(stamp.x),fwidth(stamp.y));
    float radius=.36*(1-smoothstep(.04,.081,edge));
    float dots=1-smoothstep(radius-aa*.45,radius+aa*.45,length(frac(stamp)-.5));
    dots=lerp(dots,3.14*radius*radius,smoothstep(.55,1.35,aa));
    float seal=max(enamel,dots*(1-smoothstep(.04,.085,edge)));
    float3 n=normalize(float3(x*(.61-.14*t),2.06+.21*(1-t),1));
    float fr=Pow4(1-saturate(abs(dot(n,v))));
    float3 ray=reflect(-v,n);
    float3 q=p+ray*clamp((p.y-.862)/max(-ray.y,.005),0,1.5);
    float sheen=exp2(-abs(q.z-.272+.42*q.x*q.x)*65)+.53*exp2(-abs(q.z-.195+.27*q.x*q.x)*147);
    float dome=length((q.xz-float2(-.38,.044))*float2(4.32,7.13));
    float dial=exp2(-abs(dome-1)*22)*(1-smoothstep(.12,.6,abs(q.x+.38)));
    float topTint=1-smoothstep(.024,.202,top*2.12);
    float fringe=1-smoothstep(.028,.23,edge);
    // R14.28. The instrument cowl reflects on the cabin side only.
    // Filter the narrow features in the reflected surface rather than
    // increasing windshield opacity over the centre of the road.
    float2 cone=fwidth(q.xz);
    float instrument=(.46*sheen+.24*dial)/(1+13*max(cone.x,cone.y));
    float cabinSide=smoothstep(0,.22,-dot(n,v));
    float reflectance=(_Glare*instrument+.11*fr)*smoothstep(0,.31,-ray.y)*cabinSide;
    float light=saturate(_R144Bounce.w)*(1-saturate(_R144Sky.w));
    float aperture=saturate(.35+.65*light);
    reflectance*=aperture;
    float alpha=saturate(_Clarity*.71+.108*topTint+.070*fringe+.165*fr+reflectance);
    float3 tint=lerp(float3(.075,.195,.239),float3(.015,.067,.098),topTint);
    float bevel=1-smoothstep(.0006,.0017+a,abs(edge-.0425));
    tint+=float3(.018,.079,.073)*bevel*aperture;
    alpha+=bevel*.081;
    tint+=float3(.166,.19,.219)*reflectance/max(.04,alpha);
    tint*=.16+_R144Sky.rgb*(.23+.61*light);
    tint+=_R144Bounce.rgb*(.1+.24*fringe);
    // R10. One low-contrast sky reflection, kept away from the central sight line.
    // Adjust incident and reflected lobes independently for the two sides.
    // Resolve the inner ceramic print through a 4.8 mm laminate.
    // Snell tangential displacement is measured in pane coordinates.
    float mu=saturate(abs(dot(n,v)));
    float secT=rsqrt(.567+.433*mu*mu);
    float2 displacement=.0048*.658*secT*float2(v.x,dot(v,normalize(float3(0,1,-2.13))));
    float innerEdge=min(edge+displacement.y*sign(1.026-p.y),side-displacement.x*sign(x));
    float reveal=1-smoothstep(.001,.0021+a,abs(innerEdge-.048));
    float path=secT*(.35+.65*fringe);
    float fres=.042+.958*Pow4(1-mu)*(1-mu);
    float outerSide=smoothstep(.015,.25,dot(n,v));
    float absorb=(1-exp2(-.22*path))*outerSide;
    tint=lerp(tint,float3(.015,.095,.108)*(.14+_R144Sky.rgb),absorb);
    tint+=float3(.027,.11,.106)*reveal*(.33+.67*outerSide)*aperture;
    alpha=saturate(alpha+.56*absorb+.15*reveal);
    float glossMip=.88+min(1.95,length(fwidth(ray))*19);
    if(_R10Capture.x+_R10Capture.y>.5){
     float3 reflected=R10Env(TransformObjectToWorldDir(ray),glossMip+cabinSide*.86);
     reflected=reflected*(.44+.59*light)+.44*_R144Bounce.rgb;
     // Two interface reflections, combined before alpha blending.
     float outer=min(.78,2*fres/(1+fres))+.054*topTint;
     reflected*=float3(.92,.99,1.035)*1.08;
     float inner=.004+(.014+.11*fres)*fringe+.03*topTint+.013*abs(u);
     float amount=lerp(outer,inner,cabinSide)*saturate(1-seal);
     alpha*=1-amount;
     tint=(tint*alpha+reflected*amount)/max(.012,alpha+amount);
     alpha=saturate(alpha+amount);
    }
    if(_R11Wet.x>.001){
     float phase=_R11Wet.z;
     float angle=.11+.67*(1-cos(6.283185*phase));
     float2 glass=float2(x,(p.y-.828)*2.23);
     float accum=_R11Wet.x;
     float blade=Sweep(glass-float2(-.061,.018),angle,phase,accum);
     blade=max(blade,Sweep(glass-float2(.565,.015),angle,phase,accum));
     float2 grid=glass*float2(59,50);
     float3 seeds=Buckets(floor(grid));
     float age=frac(seeds.z+_Time.y*(.17+.09*seeds.x));
     float2 d=frac(grid)-.5-(seeds.xy-.5)*.53;
     d.y+=.134*(age-.5);d.y*=.82;
     float r=length(d);
     float sz=.045+seeds.y*.127;
     float disk=(1-smoothstep(sz-.044,sz+.04,r))*smoothstep(0,.1,age)*(1-smoothstep(.8,1,age));
     float bead=disk*accum*(.36+.51*seeds.z);
     float3 glint=lerp(float3(.026,.082,.13),float3(.76,.91,.98),smoothstep(-.03,.07,d.y-.6*d.x));
     glint*=aperture*_R144Sky.rgb+_R144Bounce.rgb;
     float A=bead+(1-bead)*alpha;
     tint=(alpha*tint*(1-bead)+glint*bead)/max(.002,A);
     alpha=A;
     blade*=smoothstep(0,.25,_R11Wet.x);
     tint=lerp(tint,float3(.014,.022,.031),blade);alpha=lerp(alpha,.994,blade);
    }
    float3 rgb=lerp(tint,float3(.004,.008,.014)+.014*fr,seal);
    return half4(rgb,lerp(alpha,.96,seal));
   }
   ENDHLSL
  }
 }
}
