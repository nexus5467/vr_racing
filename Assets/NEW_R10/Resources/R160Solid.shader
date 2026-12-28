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
    // R14.48. Ocean_CaveTunnel is the sole stone receiver in this
    // stretch. Exclude painted vehicles and bridge finishes. Reuse the
    // authored texture coordinates and keep the existing URP fog.
    #if defined(_NORMALMAP) && defined(_SPECULARHIGHLIGHTS_OFF) && defined(_ENVIRONMENTREFLECTIONS_OFF)
     float3 p=input.positionWS;
     float3 eye188=GetCameraPositionWS()-p;
     float d2=dot(eye188,eye188);
     float2 duv=ddx(input.uv),dvv=ddy(input.uv);
     UNITY_BRANCH if(_R160Quality>.5 && d2<14400 && p.x < -7545 && p.x > -7870 &&
                     p.y < -46 && p.z < -595 && p.z > -805 && _Smoothness < .15){
       float3 N=SafeNormalize(input.normalWS);
       float3 V=eye188*rsqrt(max(.001,d2));
       float readable=1-smoothstep(1600,14400,d2);
       // A second, rotated mineral scale from the same stone texture.
       // Explicit gradients preserve the mip at the distance cutoff.
       float3 grain=SAMPLE_TEXTURE2D_GRAD(_BaseMap,sampler_BaseMap,
           input.uv.yx*float2(2.31,-2.31),duv.yx*float2(2.31,-2.31),dvv.yx*float2(2.31,-2.31)).rgb;
       float vein=dot(grain,float3(.28,.61,.11));
       float shelf=saturate(.22+.78*N.y);
       float rim=1-saturate(abs(dot(N,V)));
       float fissure=1-smoothstep(.025,.24,vein);
       // R14.49. Cooler mineral reflections break around fissures.
       // Limit the wet lobe to facing ledges, with no extra map lookup.
       float wet=smoothstep(.092,.38,vein);
       float sky=saturate(.18+.82*reflect(-V,N).y);
       float returnLobe=wet*sky*sky*(.19+.81*rim);
       c.rgb*=1+readable*(.34*vein-.27*fissure);
       c.rgb+=float3(.027,.077,.089)*returnLobe*readable;
       c.rgb+=float3(.016,.048,.053)*readable*(.28+.72*vein)*(shelf+.41*rim*rim);
     }
    #endif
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
