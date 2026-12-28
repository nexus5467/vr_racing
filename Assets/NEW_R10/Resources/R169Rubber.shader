Shader "VRRacing/R169/Rubber" {
 Properties{[HideInInspector]_R169Life("Lifetime",Float)=1}
 SubShader {
 Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent-45" "RenderType"="Transparent"}
 Pass {
 Tags {"LightMode"="SRPDefaultUnlit"}
 ZTest LEqual ZWrite Off Cull Off
 Offset -1,-1
 Blend Zero OneMinusSrcAlpha
 HLSLPROGRAM
 #pragma target 3.5
 #pragma multi_compile_instancing
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 CBUFFER_START(UnityPerMaterial)
 float _R169Life;
 CBUFFER_END
 struct In {
    float3 pos:POSITION; float4 uv:TEXCOORD0; float4 move:TEXCOORD1;
    UNITY_VERTEX_INPUT_INSTANCE_ID
 };
 struct Out {
    float4 pos:SV_POSITION;float4 uv:TEXCOORD0;float shade:TEXCOORD1;
    UNITY_VERTEX_OUTPUT_STEREO
 };
 Out vert(In i){
    Out o=(Out)0;
    UNITY_SETUP_INSTANCE_ID(i);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    float age=max(0,_Time.y-i.uv.w), t=age/_R169Life;
    float3 p=i.pos;
    float range=distance(_WorldSpaceCameraPos,p);
    if(t>=1 || range>135 || (i.uv.w==0 && i.uv.z==0)){o.pos=float4(-3,-3,0,1);return o;}
    o.uv=float4(i.uv.xy,t,i.move.w);
    o.shade=i.uv.z*saturate((135-range)*.039)*saturate((1-t)*3.3);
    o.pos=TransformWorldToHClip(p);
    return o;
 }
 float grain(float2 p){
    float2 q=frac(p);q=q*q*(3-2*q);
    float4 a=frac((dot(floor(p),float2(1,57))+float4(0,1,57,58))*.1031);
    a*=a+33.33;a=frac((a+a)*a);
    return lerp(lerp(a.x,a.y,q.x),lerp(a.z,a.w,q.x),q.y);
 }
 half4 frag(Out i):SV_Target {
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    float2 q=i.uv.xy;
    float w=abs(q.x);
    // NEW R14.43. Rubber transfer follows axle pressure and continuous
    // travel distance. Filter both dimensions to stop distant stripes flickering.
    float pressure=saturate(i.uv.w);
    float2 footprint=fwidth(q);
    float fade=1-saturate(max(footprint.x*4,footprint.y*5));
    float shoulder=smoothstep(.64+.17*pressure,1,w);
    float graininess=grain(q*float2(12.8,4.6));
    float groove=min(abs(w-.36),abs(w-.72));
    float tread=1-(.57-.19*pressure)*fade*(1-smoothstep(.016,.074,groove));
    float skips=smoothstep(.11,.39,graininess+.21*pressure);
    float fibre=lerp(.34,.63+.35*graininess,skips);
    float a=i.shade*(1-shoulder)*tread*lerp(.80,fibre,fade);
    return half4(0,0,0,saturate(a));
 }
 ENDHLSL
 }
 }
}
