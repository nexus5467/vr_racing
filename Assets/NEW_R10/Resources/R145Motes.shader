Shader "VRRacing/NEW_R145/Wake"
{
 Properties{[HideInInspector] _Trail193("Tail slip and recoil",Vector)=(0,0,0,0)
  [HideInInspector] _Flow145("Local flow",Vector)=(0,0,0,0)}
 SubShader{
  Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Transparent-18" "RenderType"="Transparent" "DisableBatching"="True"}
  Pass{
   Cull Off ZWrite Off ZTest LEqual Blend SrcAlpha One
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex drift
   #pragma fragment glint
   #pragma multi_compile_instancing
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   CBUFFER_START(UnityPerMaterial)
    float4 _Flow145,_Trail193;
   CBUFFER_END
   struct Spore{
    float3 p:POSITION;float2 uv:TEXCOORD0;
    UNITY_VERTEX_INPUT_INSTANCE_ID
   };
   struct Varyings{
    float4 clip:SV_POSITION;float3 wakeData:TEXCOORD0;
    UNITY_VERTEX_OUTPUT_STEREO
   };
   Varyings drift(Spore s){
    UNITY_SETUP_INSTANCE_ID(s);
    Varyings o;UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    float age=frac(dot(s.p,float3(.137,.356,.142))+_Flow145.x*.168);
    float phase=s.p.z*.3+_Flow145.x*.69;
    float3 local=s.p;
    bool shed=s.uv.x>1.5;
    float2 q=(s.uv-float2(shed?2:0,0))*2-1;
    // Two broad currents through one fixed mesh. No view-space oscillation.
    float plane=saturate(.5+s.p.y*.045);
    float breeze=sin(phase+.21*s.p.y);
    // The existing forty quads split into 24 droplets of entrained
    // plankton and 16 loose motes. The transform follows tail5 to tail7.
    float jet=1;
    [branch] if(shed){
     float flank=s.p.x<0?-1:1;
     float dist=2.9+abs(s.p.x)*.10+age*4;
     float theta=phase+age*4.75;
     float sn,cs;
     sincos(theta,sn,cs);
     float roll=.34+age*1.71;
     float2 offset=float2(flank*(dist+cs*roll),s.p.y*.28-flank*sn*roll);
     // Shed into older water as the fluke reverses. Offset magnitude
     // is limited per actor and both eyes share the same world point.
     local=float3(offset+_Trail193.xy*age*age,age*25-4+2*plane);
     jet=_Trail193.z*(.69+.46*_Trail193.w)*(.48+.52*plane);
    }else{
     local+=float3((age-.5)*(4.8+2.2*plane)+.59*breeze,
                   age*(1.8+1.05*plane)-.5,1.43*breeze);
    }
    float3 pos=TransformObjectToWorld(local);
    float d=length(GetCameraPositionWS()-pos);
    float fade=smoothstep(.015,.27,age)*(1-smoothstep(.66,.99,age));
    fade*=smoothstep(14,28,d)*(1-smoothstep(91,173,d))*smoothstep(12,21,pos.y-_Flow145.w);
    float extent=(.081+.062*(.5+.5*cos(s.p.x)))*(.94+.25*plane);
    // Retain a low-contrast footprint on the distant layer rather than
    // concentrate a bright sub-pixel dot in either eye.
    float far185=smoothstep(74,161,d);
    extent*=1+.35*far185;
    fade*=1-.42*far185;
    // A short, depth-tested filament. No camera-sized distortion quad.
    float3 right=UNITY_MATRIX_V[0].xyz,up=UNITY_MATRIX_V[1].xyz;
    float3 streak193=up;
    if(shed){
     float3 d193=TransformObjectToWorldDir(float3(.035*_Trail193.xy*age,1),false);
     float2 axis=float2(dot(right,d193),dot(up,d193));
     float l2=dot(axis,axis);
     if(l2>.0004){
      axis*=rsqrt(l2);
      streak193=(right*axis.x+up*axis.y)*(1+min(l2,1)*3.8);
      right=up*axis.x-right*axis.y;
     }
    }
    pos+=extent*(right*q.x+streak193*q.y);
    o.clip=TransformWorldToHClip(pos);
    o.wakeData=float3(q,fade*_Flow145.y*jet);
    return o;
   }
   half4 glint(Varyings i):SV_Target{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    float r=dot(i.wakeData.xy,i.wakeData.xy);
    float haze=saturate(1-r);
    float intensity=.17*haze*haze+.35*exp2(-8*r);
    return half4(lerp(float3(.043,.57,.68),float3(.12,.33,.77),_Flow145.z),intensity*i.wakeData.z);
   }
   ENDHLSL
  }
 }
}
