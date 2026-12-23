Shader "VRRacing/R149/Instructions" {
 Properties { [PerRendererData] _MainTex("Glyphs",2D)="white"{} }
 SubShader{
  Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Overlay+100" "RenderType"="Transparent" "CanUseSpriteAtlas"="True"}
  Pass{
   Blend SrcAlpha OneMinusSrcAlpha Cull Off ZWrite Off ZTest Always
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma target 3.5
   #pragma multi_compile_instancing
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
   float4 _TextureSampleAdd;
   struct A{float4 p:POSITION;float2 uv:TEXCOORD0;half4 col:COLOR;UNITY_VERTEX_INPUT_INSTANCE_ID};
   struct V{float4 p:SV_POSITION;float2 uv:TEXCOORD0;half4 col:COLOR;UNITY_VERTEX_OUTPUT_STEREO};
   V vert(A a){
    V v;UNITY_SETUP_INSTANCE_ID(a);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(v);
    v.p=TransformObjectToHClip(a.p.xyz);v.uv=a.uv;v.col=a.col;return v;
   }
   half4 frag(V i):SV_Target{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    half4 sampleColour=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv)+_TextureSampleAdd;
    return sampleColour*i.col;
   }
   ENDHLSL
  }
 }
}
