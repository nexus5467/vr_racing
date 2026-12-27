Shader "VRRacing/R169/Smoke" {
 Properties{[HideInInspector]_R169Life("Lifetime",Float)=1}
 SubShader {
 Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent+8" "RenderType"="Transparent"}
 Pass {
 Tags {"LightMode"="SRPDefaultUnlit"}
 ZTest LEqual ZWrite Off Cull Off

 Blend One OneMinusSrcAlpha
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
    float4 pos:SV_POSITION;float4 uv:TEXCOORD0;float2 shade:TEXCOORD1;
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
    p+=i.move.xyz*((1-exp(-5.4*age))*.185);
    p.y+=age*(.26+.35*t);
    float s,c;
    sincos(i.move.w*(3.2+t*1.46),s,c);
    float2 q=i.uv.xy;
    q=float2(q.x*c-q.y*s,q.x*s+q.y*c);
    // Shear along the tread in world space, keeping the long axis on
    // the road. A contact-height fade softens intersections without a
    // scene depth copy. Both eyes share the same physical axis.
    float3 right=UNITY_MATRIX_V[0].xyz,up=UNITY_MATRIX_V[1].xyz;
    float3 flow=float3(i.move.x,0,i.move.z);
    flow*=rsqrt(dot(flow,flow)+.04);
    float2 travel=float2(dot(flow,right),dot(flow,up));
    float2 axis=travel*rsqrt(dot(travel,travel)+.015);
    float2 trail=q*(.218+.041*i.move.w+.68*t);
    p+=right*trail.x+up*trail.y+flow*dot(q,axis)*(.92-.46*t);
    o.shade.y=p.y-i.pos.y;
    o.shade.x=i.uv.z*smoothstep(.7,2.7,range)*saturate((78-range)*.06)*
        saturate(age*17)*(1-t)*(1-t);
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
    float2 p=q*2.1+i.uv.w*8+i.uv.z;
    float billow=.66*grain(p)+.34*grain(p*2.73-.58*i.uv.z);
    float rim=saturate(1-dot(q,q));
    float a=i.shade.x*smoothstep(-.106,.088,i.shade.y)*rim*saturate((rim+billow-.49)*2.1)*(.36+billow*.96);
    float3 light=clamp(float3(unity_SHAr.w,unity_SHAg.w,unity_SHAb.w),.065,.55);
    return half4((.068+.89*light)*a,a);
 }
 ENDHLSL
 }
 }
}
