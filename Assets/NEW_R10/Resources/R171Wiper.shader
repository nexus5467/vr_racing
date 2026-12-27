Shader "VRRacing/R171/Blade"
{
 SubShader{
  Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Geometry+465" "RenderType"="Opaque" "DisableBatching"="True"}
  Pass{
   Cull Off ZWrite On
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex bladeVert
   #pragma fragment frag
   #pragma multi_compile_instancing
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   CBUFFER_START(UnityPerMaterial)
    float4 _First, _Second, _Stroke, _Ya, _Yb, _Za, _Zb, _End;
   CBUFFER_END
   float4 _R170Wipe,_R144Sky,_R144Bounce;
   struct Blade {float4 p:POSITION;float2 id:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID};
   struct Varying {float4 clip:SV_POSITION;float3 ws:TEXCOORD0;float tone:TEXCOORD1;UNITY_VERTEX_OUTPUT_STEREO};
   Varying bladeVert(Blade v){
    Varying o;UNITY_SETUP_INSTANCE_ID(v);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    float4 pivot=lerp(_First,_Second,v.id.x);
    float swing=1-abs(2*_R170Wipe.x-1);
    float slow=min(swing,1-swing);
    float theta=pivot.w+lerp(_Stroke.x,_Stroke.y,v.id.x)*(swing<.5?2*slow*slow:1-2*slow*slow);
    float s,c;sincos(theta,s,c);
    float2 p=pivot.xy+v.p.x*pivot.z*float2(-c,s)+v.p.y*float2(s,c);
    float u=p.x*_Stroke.z,t=p.y,x=u+_Stroke.w*(.011-.004*saturate((t/2.23+.004)/.394));
    float4 a=float4(1,t,t*t,t*t*t);
    float4 b=float4(t*t*t*t,u*u,u*u*t,u*u*t*t);
    float2 yz=float2(dot(a,_Ya)+dot(b,_Yb),dot(a,_Za)+dot(b,_Zb))+_End.xy*(u*u*u*u);
    float3 n=normalize(float3(u*.35,-_Za.y,_Ya.y));
    float3 pos=float3(x,yz)+n*(_End.z+v.p.z);
    o.ws=TransformObjectToWorld(pos);o.clip=TransformWorldToHClip(o.ws);
    o.tone=v.id.y;
    return o;
   }
   half4 frag(Varying i):SV_Target{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    float3 normal=normalize(cross(ddx(i.ws),ddy(i.ws)));
    float3 eye=normalize(GetCameraPositionWS()-i.ws);
    float edge=1-saturate(abs(dot(normal,eye)));
    float key=.32+.68*abs(normal.y);
    float3 lit=.038+_R144Sky.rgb*.085+_R144Bounce.rgb*.26;
    float3 graphite=(.003+lit*i.tone*(key+.5*edge*edge))*float3(.85,.935,1);
    return half4(graphite,1);
   }
   ENDHLSL
  }
 }
}
