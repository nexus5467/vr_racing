Shader "VRRacing/R171/Scattering"
{
 SubShader{
  Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Transparent-9" "RenderType"="Transparent" "DisableBatching"="True"}
  Pass{
   Tags{"LightMode"="SRPDefaultUnlit"}
   Cull Off ZWrite Off ZTest LEqual Blend One One ColorMask RGB
   HLSLPROGRAM
   #pragma target 3.5
   #pragma multi_compile_instancing
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   float4x4 _R159Frame;
   float4 _R171Night,_R171P[30],_R171C[30];
   struct A{float3 pos:POSITION;UNITY_VERTEX_INPUT_INSTANCE_ID};
   struct V{float4 clip:SV_POSITION;float3 xy:TEXCOORD0;half3 color:TEXCOORD1;UNITY_VERTEX_OUTPUT_STEREO};
   V vert(A i){
    V o=(V)0;UNITY_SETUP_INSTANCE_ID(i);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    int n=(int)round(i.pos.z);
    float4 p=_R171P[n],c=_R171C[n];
    if(c.w<=0||n>=_R171Night.z){o.clip=float4(-2,-2,0,1);return o;}
    float3 eye=GetCameraPositionWS()-p.xyz;
    float d=length(eye);
    float car=step(5.5,p.w);
    if(p.w>7.5){
        float localZ=dot(_R159Frame[2].xyz,eye);
        c.w*=smoothstep(.01,.52,(p.w<8.5?localZ:-localZ)/max(.01,d));
    }
    // Avoid submitting a large additive quad to both eyes when its
    // projector faces the opposite direction (all four vertices agree).
    if(c.w<=0||d<=.68){o.clip=float4(-2,-2,0,1);return o;}
    float shop=step(2.5,p.w)*(1-car);
    float radius=lerp(p.w<1.5?2.4:1.24,.79,car)+min(1.08,d*.012);
    float2 q=i.pos.xy;
    float2 size=lerp(float2(1,.92),float2(1.24,.55),shop);
    float3 ws=p.xyz+radius*(UNITY_MATRIX_V[0].xyz*q.x*size.x+UNITY_MATRIX_V[1].xyz*q.y*size.y);
    ws+=eye*min(.027,(.045+.095*car)/max(.1,d));
    o.clip=TransformWorldToHClip(ws);
    o.xy=float3(q,shop);
    float intensity=lerp(1.16,.72,car)*smoothstep(.68,2.25,d)*(1-smoothstep(31,73,d)*.68);
    o.color=c.rgb*(c.w*intensity*_R171Night.x);
    return o;
   }
   half4 frag(V i):SV_Target{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    float2 q=i.xy.xy;
    float r2=dot(q,q);
    float cloud=saturate(1-r2);
    float core=exp2(-r2*139);
    float shaft=exp2(-q.y*q.y*1472-q.x*q.x*5.3);
    float response=cloud*cloud*(.043+.27*exp2(-r2*15)+(.84*core+.115*shaft)*(1-.83*i.xy.z));
    return half4(i.color*response,0);
   }
   ENDHLSL
  }
 }
}
