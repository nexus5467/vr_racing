Shader "VRRacing/R170/Water spray" {
 Properties{[HideInInspector]_R169Life("Lifetime",Float)=1}
 SubShader {
 Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent-14" "RenderType"="Transparent" "DisableBatching"="True"}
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
 float4 _R144Sky,_R144Bounce,_R171Night;
 struct Input {
    float3 pos:POSITION; float4 uv:TEXCOORD0; float4 move:TEXCOORD1;
    UNITY_VERTEX_INPUT_INSTANCE_ID
 };
 struct Output {
    float4 pos:SV_POSITION; float4 shape:TEXCOORD0; float3 fade:TEXCOORD1;
    UNITY_VERTEX_OUTPUT_STEREO
 };
 Output vert(Input i){
    Output o=(Output)0;
    UNITY_SETUP_INSTANCE_ID(i);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    float age=max(0,_Time.y-i.uv.w),t=age/_R169Life;
    float3 p=i.pos;
    float d=length(GetCameraPositionWS()-p);
    if(t>=1||d>70||i.uv.z<=0){o.pos=float4(-3,-3,0,1);return o;}
    float2 q=i.uv.xy;
    float seed=frac(i.move.w);
    o.fade.z=floor(i.move.w);
    // Drag on suspended droplets, then a short ballistic return for coarse spray.
    float drag=age/(1+2.9*age);
    p.xz+=i.move.xz*drag;
    p.y+=age*(i.move.y-3.6*age);
    float3 side=UNITY_MATRIX_V[0].xyz;
    float3 up=UNITY_MATRIX_V[1].xyz;
    float2 drift=float2(dot(i.move.xyz,side),dot(i.move.xyz,up));
    float2 axis=drift*rsqrt(.3+dot(drift,drift));
    float2 xy=q*float2(.225+.82*t,.14+.68*t)+axis*dot(q,axis)*(.26+.31*t);
    p+=side*xy.x+up*xy.y;
    o.fade.x=i.uv.z*smoothstep(1.25,3.1,d)*(1-smoothstep(47,64,d))
        *smoothstep(0,.082,t)*(1-t)*(1-t);
    o.fade.y=p.y-i.pos.y;
    o.shape=float4(q,seed,t);
    o.pos=TransformWorldToHClip(p);
    return o;
 }
 half4 frag(Output i):SV_Target {
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    float2 q=i.shape.xy;
    float2 p=q*3.4+i.shape.z*36+i.shape.w;
    float2 f=frac(p);f=f*f*(3-2*f);
    float4 a=frac((dot(floor(p),float2(1,57))+float4(0,1,57,58))*.1031);
    a=frac((a+33.33)*a*7.71);
    float density=lerp(lerp(a.x,a.y,f.x),lerp(a.z,a.w,f.x),f.y);
    float rim=saturate(1-dot(q,q));
    half alpha=i.fade.x*smoothstep(-.094,.073,i.fade.y)*rim*
        saturate((rim+density-.42)*1.97)*(.44+density*.98);
    half3 light=clamp(.78*_R144Sky.rgb+_R144Bounce.rgb,.072,.69);
    // Red scattered light dissipates as the plume separates from the lens.
    float throwBack=_R171Night.x*step(.5,i.fade.z)*(.47+.55*i.fade.z)*saturate(1-i.shape.w*1.8);
    light+=float3(.94,.045,.018)*throwBack;
    return half4(light*alpha,alpha);
 }
 ENDHLSL
 }
 }
}
