Shader "VRRacing/R160Mist" {
 Properties{ _Dose("Scattering",Vector)=(0,0,0,0) }
 SubShader {
 Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Transparent-3" "RenderType"="Transparent"}
 Pass{
 Tags{"LightMode"="SRPDefaultUnlit"}
 Blend One One
 ZWrite Off ZTest LEqual Cull Off ColorMask RGB
 HLSLPROGRAM
 #pragma target 3.5
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_instancing
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "../Shaders/R160Light.hlsl"
 #ifndef R171_STATE
 #define R171_STATE
 float4 _R171Night;
 #endif
 CBUFFER_START(UnityPerMaterial)
 float4 _Dose;
 CBUFFER_END
 struct App {float3 p:POSITION;UNITY_VERTEX_INPUT_INSTANCE_ID};
 struct Vis {float4 clip:SV_POSITION; float3 p:TEXCOORD0;float3 radial:TEXCOORD1;UNITY_VERTEX_OUTPUT_STEREO};
 Vis vert(App i){
     Vis o;UNITY_SETUP_INSTANCE_ID(i);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
     float d=lerp(.04,25+20*_Dose.y,abs(i.p.z)-1);
     float2 spread=float2(.092+.139*d,.071+(.036+.019*_Dose.y)*d);
     float3 p=float3(sign(i.p.z)*(_R159Aim.x+.017*d),_R159Aim.w-.015*d,_R159Aim.y+d);
     p.xy+=i.p.xy*spread;
     o.clip=TransformObjectToHClip(p);
     o.p=p;
     o.radial=float3(i.p.xy,dot(i.p.xy,i.p.xy));
     return o;
 }
 half4 frag(Vis i):SV_Target{
     UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
     float3 eye=mul(_R159Frame,float4(GetCameraPositionWS(),1)).xyz;
     float3 v=eye-i.p;
     float dist2=max(1e-4,dot(v,v));
     float d=i.p.z-_R159Aim.y;
     float width=25+20*_Dose.y;
     float axial=smoothstep(.04,.39,d)*(1-smoothstep(.16*width,width,d))/(1+.24*d);
     float radius=saturate(1-dot(i.radial.xy,i.radial.xy));
     radius=lerp(saturate(1-i.radial.z),radius*radius,_R171Night.x);
     // Soft phase function, attenuated when viewed from the driver's seat.
     float toViewer=v.z*rsqrt(dist2);
     float phase=.23+.66*smoothstep(-.97,-.04,toViewer)+.45*saturate(toViewer);
     float fog=(.173-.053*_R171Night.x)*axial*radius*phase*_Dose.x*smoothstep(.07,.75,dist2);
     return half4(float3(.82,.935,1.07)*fog,0);
 }
 ENDHLSL
 }
 }
}
