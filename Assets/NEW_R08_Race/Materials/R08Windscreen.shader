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
   #define R193_812_PANE 1
   #include "../../NEW_R10/Shaders/R170Glass.hlsl"
   float4 _R144Sky, _R144Bounce;
   struct MeshData{float4 v:POSITION;UNITY_VERTEX_INPUT_INSTANCE_ID};
   struct Varyings{float4 p:SV_POSITION;float3 pos:TEXCOORD0;float3 eye:TEXCOORD1;float3 w:TEXCOORD2;nointerpolation float2 armDir:TEXCOORD3;UNITY_VERTEX_OUTPUT_STEREO};
   Varyings vert(MeshData v){
    Varyings o;UNITY_SETUP_INSTANCE_ID(v);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.p=TransformObjectToHClip(v.v.xyz);
    o.w=TransformObjectToWorld(v.v.xyz);
    o.pos=v.v.xyz;o.eye=TransformWorldToObject(GetCameraPositionWS());
    // R14.38. Both parallel wiper arms use the same eased motor angle.
    float swing=1-abs(_R170Wipe.x*2-1);
    float slow=min(swing,1-swing);
    float angle=.11+1.34*(swing<.5?2*slow*slow:1-2*slow*slow);
    o.armDir=float2(-cos(angle),sin(angle));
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
    // NEW R14.53. Track the horizon of the curved stitched pad rather
    // than tracing a second screen-space camera. Use the same seat-space
    // coordinates, in metres, as the 812 instrument trim.
    float2 cone=fwidth(q.xz);
    float fold193=q.z+.219*(q.x-.011)*(q.x-.011)+.006*q.x+.156;
    float blur193=.009+.84*cone.y+.43*abs(q.x)*cone.x;
    float return193=saturate(1.-abs(fold193)/blur193)*(.009/blur193);
    float cowl193=1.-smoothstep(.69,1.08,dome);
    float show193=(1.-smoothstep(.48,.72,abs(q.x)))*smoothstep(.02,.15,p.y-.862);
    float instrument=(.46*sheen+.24*dial)/(1+13*max(cone.x,cone.y));
    instrument=instrument*(1.-.29*cowl193)+.094*return193*show193;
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
    // NEW R14.52. Match the 5.25 mm showroom stack. The inner sheet
    // and outer ceramic print remain separate, using a per-eye ray.
    // Snell tangential displacement is measured in pane coordinates.
    float mu=saturate(abs(dot(n,v)));
    float secT=rsqrt(.567+.433*mu*mu);
    // Project the ray onto the local sloped pane before measuring the
    // distance to each cut. Side curvature changes the tangent basis.
    float3 side192=normalize(float3(n.z,0,-n.x));
    float3 up192=cross(n,side192);
    float2 displacement=.00525*.658*secT*float2(dot(v,side192),dot(v,up192));
    // The glass absorbs a little energy on the path back from the
    // second surface. Do not leave a bright detached line in the centre.
    float top192=2.15*top-displacement.y-.27*x*displacement.x;
    float base192=2.15*(p.y-.832)+displacement.y;
    float sideCut192=side-displacement.x*sign(x)-.24*abs(u)*displacement.y;
    float innerEdge=min(min(top192,base192),sideCut192);
    float reveal=(1-smoothstep(.001,.0021+a,abs(innerEdge-.048)))*saturate(.0031/a);
    // Return through the far glass sheet is attenuated by the adhesive.
    // Both highlights sit behind the original dots, outside central vision.
    float return192=saturate(.5+(.00083-abs(innerEdge-.0438))/a)*saturate(.00166/a);
    return192*=.64+.36*mu;
    float thickness192=return192*fringe*(1-seal)*aperture;
    tint+=float3(.019,.076,.063)*thickness192;
    alpha+=.071*thickness192;
    float path=secT*(.35+.65*fringe);
    float fres=.042+.958*Pow4(1-mu)*(1-mu);
    float outerSide=smoothstep(.015,.25,dot(n,v));
    float absorb=(1-exp2(-.22*path))*outerSide;
    tint=lerp(tint,float3(.015,.095,.108)*(.14+_R144Sky.rgb),absorb);
    tint+=float3(.027,.11,.106)*reveal*(.33+.67*outerSide)*aperture;
    alpha=saturate(alpha+.56*absorb+.15*reveal);
    float glossMip=.88+min(1.95,length(fwidth(ray))*19);
    if(_R10Capture.x+_R10Capture.y>.5){
     // NEW R14.42. Catch the environment along the exposed laminate
     // behind the black frit using the existing route lookup.
     float polish182=(1-smoothstep(.048,.109,edge))*step(_R10Capture.w,.001);
     float3 reflected=R10Env(TransformObjectToWorldDir(ray),glossMip+cabinSide*.86-.43*polish182);
     reflected=reflected*(.44+.59*light)+.44*_R144Bounce.rgb;
     // Two interface reflections, combined before alpha blending.
     float outer=min(.78,2*fres/(1+fres))+.054*topTint;
     reflected*=float3(.92,.99,1.035)*1.08;
     float inner=.004+(.014+.11*fres)*fringe+.03*topTint+.013*abs(u);
     float light182=(.021+.074*fres+.041*reveal)*polish182;
     float amount=(lerp(outer,inner,cabinSide)+light182)*saturate(1-seal);
     alpha*=1-amount;
     tint=(tint*alpha+reflected*amount)/max(.012,alpha+amount);
     alpha=saturate(alpha+amount);
    }
    [branch] if(_R170Film.x>.001||_R170Film.w>.5){
     float2 glass=float2(x,(p.y-.828)*2.23);
     float water=_R170Film.x,blade=0,glint=0,residue=0;
     if(_R170Film.w>.5){
      R170Sweep(glass-float2(-.061,.018),.703,1.34,.11,0,i.armDir,water,blade,glint,residue);
      R170Sweep(glass-float2(.565,.015),.703,1.34,.11,0,i.armDir,water,blade,glint,residue);
     }
     R170WetPane(glass,false,water,blade,glint,aperture*_R144Sky.rgb+_R144Bounce.rgb,
                 _R144Bounce.rgb,_R10Capture.w>.1,residue,i.p.xy,TransformObjectToWorldDir(v),n,side192,up192,tint,alpha);
    }
    float3 rgb=lerp(tint,float3(.004,.008,.014)+.014*fr,seal);
    return half4(rgb,lerp(alpha,.96,seal));
   }
   ENDHLSL
  }
 }
}
