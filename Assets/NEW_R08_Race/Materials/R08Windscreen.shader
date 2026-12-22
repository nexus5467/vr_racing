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
    float fr=pow(1-saturate(abs(dot(n,v))),4);
    float3 ray=reflect(-v,n);
    float3 q=p+ray*clamp((p.y-.862)/max(-ray.y,.005),0,1.5);
    float sheen=exp2(-abs(q.z-.272+.42*q.x*q.x)*65)+.53*exp2(-abs(q.z-.195+.27*q.x*q.x)*147);
    float dome=length((q.xz-float2(-.38,.044))*float2(4.32,7.13));
    float dial=exp2(-abs(dome-1)*22)*(1-smoothstep(.12,.6,abs(q.x+.38)));
    float topTint=1-smoothstep(.024,.202,top*2.12);
    float fringe=1-smoothstep(.028,.23,edge);
    float reflectance=(_Glare*(.46*sheen+.24*dial)+.11*fr)*smoothstep(0,.31,-ray.y);
    float alpha=saturate(_Clarity+.118*topTint+.09*fringe+.23*fr+reflectance);
    float3 tint=lerp(float3(.075,.195,.239),float3(.015,.067,.098),topTint);
    float ribbon=exp2(-abs(u+.79-.24*t)*28);
    tint+=float3(.112,.165,.185)*ribbon;
    tint+=float3(.166,.19,.219)*reflectance/max(.04,alpha);
    // R10. One low-contrast sky reflection, kept away from the central sight line.
    if(_R10Capture.x+_R10Capture.y>.5){
     float3 reflected=R10Env(TransformObjectToWorldDir(ray),2.36);
     float amount=(.006+.016*fringe+.026*topTint+.013*abs(u))*saturate(1-seal);
     float cabinSide=smoothstep(0,.22,-dot(n,v));
     amount*=lerp(3.3,.82,cabinSide);
     tint=(tint*alpha+reflected*amount)/max(.012,alpha+amount);
     alpha=saturate(alpha+amount);
    }
    float3 rgb=lerp(tint,float3(.004,.008,.014)+.014*fr,seal);
    return half4(rgb,lerp(alpha,.96,seal));
   }
   ENDHLSL
  }
 }
}
