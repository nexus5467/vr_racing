Shader "VRRacing/NEW_R145/Wake"
{
 Properties{[HideInInspector] _Flow145("Local flow",Vector)=(0,0,0,0)}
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
    float4 _Flow145;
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
    float3 pos=TransformObjectToWorld(s.p);
    // Two broad currents through one fixed mesh. No view-space oscillation.
    float plane=saturate(.5+s.p.y*.045);
    float breeze=sin(phase+.21*s.p.y);
    pos+=float3((age-.5)*(4.8+2.2*plane)+.59*breeze,
                age*(1.8+1.05*plane)-.5,1.43*breeze);
    float d=length(GetCameraPositionWS()-pos);
    float fade=smoothstep(.015,.27,age)*(1-smoothstep(.66,.99,age));
    fade*=smoothstep(14,28,d)*(1-smoothstep(91,173,d))*smoothstep(12,21,pos.y-_Flow145.w);
    float2 q=s.uv*2-1;
    float extent=(.081+.062*(.5+.5*cos(s.p.x)))*(.94+.25*plane);
    // Retain a low-contrast footprint on the distant layer rather than
    // concentrate a bright sub-pixel dot in either eye.
    float far185=smoothstep(74,161,d);
    extent*=1+.35*far185;
    fade*=1-.42*far185;
    pos+=extent*(UNITY_MATRIX_V[0].xyz*q.x+UNITY_MATRIX_V[1].xyz*q.y);
    o.clip=TransformWorldToHClip(pos);
    o.wakeData=float3(q,fade*_Flow145.y);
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
