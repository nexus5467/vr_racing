Shader "VRRacing/R153/Tyre contact" {
 SubShader {
  Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Transparent-20" "RenderType"="Transparent" "DisableBatching"="True"}
  Pass {
   Cull Off ZWrite Off Blend DstColor Zero Offset -1,-1
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_instancing
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   CBUFFER_START(UnityPerMaterial)
   float4 _Contacts[4],_Shell;
   CBUFFER_END
   struct InV{float4 pos:POSITION;UNITY_VERTEX_INPUT_INSTANCE_ID};
   struct OutV{float4 pos:SV_POSITION;float2 pt:TEXCOORD0;UNITY_VERTEX_OUTPUT_STEREO};
   OutV vert(InV v){
    OutV o;UNITY_SETUP_INSTANCE_ID(v);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.pos=TransformObjectToHClip(v.pos.xyz);o.pt=v.pos.xz;return o;
   }
   half4 frag(OutV i):SV_Target{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    float2 q=abs(i.pt)-_Shell.xy+.36;
    float edge=length(max(q,0))+min(max(q.x,q.y),0)-.36;
    float shade=.60*(1-smoothstep(-.27,.37,edge))+.21*(1-smoothstep(-.42,.59,edge));
    float tread=0;
    [unroll] for(int j=0;j<4;j++){
     float2 d=max(abs(i.pt-_Contacts[j].xy)-float2(.072,.039),0)*float2(1,.81);
     tread=max(tread,_Contacts[j].z*exp2(-132*dot(d,d)));
    }
    float amount=_Shell.z*(shade+(1-shade)*.92*tread);
    return half4(1-amount*half3(1,.985,.953),1);
   }
   ENDHLSL
  }
 }
}
