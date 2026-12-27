Shader "VRRacing/R152/Front optics"
{
 Properties {
  [HideInInspector] _RoadSet("Race",Float)=0
  [HideInInspector] _RoadSignals("Main, brake, left, right",Vector)=(0,0,0,0)
 }
 SubShader
 {
  Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
  Pass
  {
   Cull Off
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma target 3.5
   #pragma multi_compile_instancing
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "../Shaders/R167Panel.hlsl"
   float4 _R148Welcome;
   CBUFFER_START(UnityPerMaterial)
    float4 _RoadSignals;
    float _RoadSet;
   CBUFFER_END
   struct A { float4 p:POSITION; float3 n:NORMAL; float4 uv:TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
   struct V { float4 pos:SV_POSITION; float3 p:TEXCOORD0; float3 n:TEXCOORD1; float4 uv:TEXCOORD2; half turn:TEXCOORD3; UNITY_VERTEX_OUTPUT_STEREO };
   V vert(A i)
   {
    V o;
    UNITY_SETUP_INSTANCE_ID(i);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.p=TransformObjectToWorld(i.p.xyz);
    o.n=TransformObjectToWorldNormal(i.n);
    if(_RoadSet>.5)R167Bend(o.p,o.n,7);
    o.pos=TransformWorldToHClip(o.p);
    o.uv=i.uv;
    o.turn=i.p.x<0?_RoadSignals.z:_RoadSignals.w;
    return o;
   }
   half4 frag(V i):SV_Target
   {
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    float3 n=SafeNormalize(i.n);
    float3 v=GetWorldSpaceNormalizeViewDir(i.p);
    float3 r=reflect(-v,n);
    float f=Pow4(1-saturate(abs(dot(v,n))));
    float stripe=abs(abs(r.y+.16*r.x)-.57);
    float glint=1-smoothstep(.015,.085+fwidth(stripe),stripe);
    float3 env=float3(.42,.60,.82)*(.12+.27*r.y+.18*r.y*r.y)+glint*float3(.88,.87,.83)+.2*f;
    float2 q=i.uv.xy;
    float d=length(q);
    int k=(int)(i.uv.z+.5);
    float2 on=_R148Welcome.yz*(abs(i.uv.w-_R148Welcome.x)<.4?1:0);
    if(_RoadSet>.5){
     on=float2(i.turn,_RoadSignals.x);
     env*=lerp(1,.36,on.y);
    }
    float3 ice=float3(.66,.855,1);
    float3 gold=float3(1,.33,.035);
    if(abs(i.uv.w-5)<.25) on.y*=.73;
    float3 c=.009+.067*env;
    // Only the new 812 shells use IDs 8 and higher. The filament and
    // refracted pupil are evaluated in the physical lens' tangent disk.
    [branch] if(k>=8){
        float facing=saturate(abs(dot(n,v)));
        float3 steel=float3(.72,.81,.93);
        float3 cold=float3(.36,.67,1);
        float3 shell=env*(.23+.43*f)+float3(.018,.024,.036);
        if(k==8)c=.29*shell;
        if(k==9)c=.063+steel*(.72*env+.11*facing);
        if(k==10)c=float3(.019,.025,.039)+.37*env+ice*(.042+.24*on.y);
        if(k==9)c+=steel*(.055+.18*f);
        if(k==11){
            // Project each eye through the aspheric element. Keep the
            // aperture in lamp space when the vehicle changes heading.
            float3 eyeMap=TransformWorldToObjectDir(v);
            float2 uv=q*float2(1,.985)+eyeMap.xy*.186;
            float radial=dot(uv,uv);
            uv*=.89+.17*radial;
            float rho=length(uv);
            float halo=exp2(-36*abs(rho-.667));
            float pupil=1-smoothstep(.06,.58,rho);
            float shoulder=pow(saturate(d),3);
            float catchLight=exp2(-66*dot(uv-float2(-.19,.29),uv-float2(-.19,.29)));
            float cut=1-smoothstep(.017,.049,abs(uv.y+.132-.11*uv.x));
            float arc=exp2(-54*abs(rho-.81));
            float inner=1-smoothstep(.22,.47,rho);
            float coat=saturate(.54+.45*r.y);
            c=float3(.004,.012,.029)+env*(.17+.31*shoulder);
            c+=cold*(.074*shoulder+.24*halo+.045*pupil)+catchLight*ice*.71;
            c+=lerp(float3(.102,.049,.27),float3(.036,.34,.46),coat)*(arc+.15*inner);
            c+=ice*cut*(.11+.16*on.y)*pupil;
            c+=ice*on.y*(.173+1.25*inner+.29*halo);
        }
        if(k==12)c=.19*env+ice*(.133+.52*on.y+.108*_RoadSet);
        if(k==13)c=.024+.33*env;
        if(k==14)c=ice*(.17+.31*_RoadSet+on.y*.56)+.24*env;
        if(k==15)c=gold*(.13+1.24*on.x)+.16*env;
        return half4(_RoadSet>.5?R167Cracked(c,i.p,7):c,1);
    }
    if(k==1) c=.052+.72*env;
    if(k==2) c=(.06+.72*env)*(.56+.44*d)+ice*.09*on.y;
    if(k==3)
    {
     float edge=smoothstep(.68,.96,d);
     float core=1-smoothstep(.08,.61,d);
     c=float3(.009,.029,.061)+.38*env+ice*(.054*core+.047*edge+on.y*(.09+.60*core));
     c+=float3(.18,.38,.68)*exp2(-36*abs(d-.81));
    }
    if(k==4) c=ice*(.106+.73*on.y)+.19*env;
    if(k==5) c=gold*(.16+1.07*on.x)+.24*env;
    if(k==6) c=.019+.21*env;
    if(k==7) c=float3(1,.83,.54)*(.075+.68*on.y)+.23*env;
    if(_RoadSet>.5 && k==4)c+=ice*.31*(1-on.y);
    return half4(_RoadSet>.5?R167Cracked(c,i.p,7):c,1);
   }
   ENDHLSL
  }
 }
}
