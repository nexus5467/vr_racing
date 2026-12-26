Shader "VRRacing/R160Solid" {
 Properties{
 [MainTexture] _BaseMap("Albedo",2D)="white"{}
 [MainColor] _BaseColor("Tint",Color)=(1,1,1,1)
 _BumpMap("Normal",2D)="bump"{}
 _BumpScale("Scale",Float)=1
 _Metallic("Metallic",Float)=0
 _Smoothness("Gloss",Float)=.5
 _MetallicGlossMap("Metal",2D)="white"{}
 _EmissionColor("Light",Color)=(0,0,0,0)
 _EmissionMap("Light Map",2D)="white"{}
 _OcclusionMap("Occlusion",2D)="white"{}
 _OcclusionStrength("Occlusion Weight",Float)=1
 _Cutoff("Clip",Float)=.5
 _Cull("Sides",Float)=2
 _Surface("Surface",Float)=0
 }
 SubShader{
 Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Geometry" "RenderType"="Opaque"}
 Pass{
 Name "ForwardLit"
 Tags{"LightMode"="UniversalForward"}
 Cull [_Cull]
 HLSLPROGRAM
 #pragma target 3.5
 #pragma vertex LitPassVertex
 #pragma fragment frag
 #pragma multi_compile_instancing
 #pragma multi_compile_fog
 #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
 #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
 #pragma multi_compile_fragment _ _SHADOWS_SOFT
 #pragma multi_compile_local _ _NORMALMAP
 #pragma multi_compile_local_fragment _ _SPECULARHIGHLIGHTS_OFF
 #pragma multi_compile_local_fragment _ _ENVIRONMENTREFLECTIONS_OFF
 #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
 #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"
 #include "../Shaders/R160Light.hlsl"
 half4 frag(Varyings input):SV_Target{
    half4 c=0;
    LitPassFragment(input,c);
    c.rgb=R160Receiver(c.rgb,input.positionWS,normalize(input.normalWS),_BaseColor.rgb);
    return c;
 }
 ENDHLSL
 }
 UsePass "Universal Render Pipeline/Lit/ShadowCaster"
 UsePass "Universal Render Pipeline/Lit/DepthOnly"
 UsePass "Universal Render Pipeline/Lit/DepthNormals"
 }
}
