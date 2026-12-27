Shader "VRRacing/R172Ridge" {
 SubShader {
  Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-90"}
  Pass{
   Tags{"LightMode"="SRPDefaultUnlit"}
   Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Off ColorMask RGB
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex RidgeVertex
   #pragma fragment Ridge
   #pragma multi_compile_instancing
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "../Shaders/R146Air.hlsl"
   float _R172CityLevel;
   struct App{float3 p:POSITION;float3 n:NORMAL;float2 uv:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID};
   struct Varying{
     float4 clip:SV_POSITION;
     float3 p:TEXCOORD0;
     float3 n:TEXCOORD1;
     float2 uv:TEXCOORD2;
     UNITY_VERTEX_OUTPUT_STEREO
   };
   Varying RidgeVertex(App i){
     UNITY_SETUP_INSTANCE_ID(i);
     Varying o;UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
     o.p=TransformObjectToWorld(i.p);
     o.clip=TransformWorldToHClip(o.p);
     o.n=TransformObjectToWorldNormal(i.n);
     o.uv=i.uv;
     return o;
   }
   half4 Ridge(Varying i):SV_Target{
     UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
     float3 n=normalize(i.n),p=i.p;
     float facing=dot(n,GetCameraPositionWS()-p);
     n*=facing<0?-1:1;
     float2 v=float2(p.x*.886-p.z*.543+p.y*.113,p.y);
     float h=R146Noise(v*float2(.017,.0033));
     float fog=1-smoothstep(.25,.86,i.uv.x+h*.21);
     float moon=saturate(dot(n,float3(-.38,.66,.643)));
     float groove=R146Noise(float2(v.x*.067+h,v.y*.011-.29*h));
     float crest=smoothstep(.86,1,i.uv.x)*moon*(.34+.66*groove);
     float veil=0;
     [branch] if(_R172CityLevel>.5){
       float w=R146Noise(p.xz*.0107+float2(-.23,.036)*p.y);
       veil=(1-smoothstep(.04,.18,abs(i.uv.x-.58+.21*(h-.5))))*w;
       moon*=.8+.45*w;
       if(_R172CityLevel>1.5)groove+=.22*(R146Noise(v*float2(.18,.037))-.5);
     }
     float3 band=lerp(float3(.017,.033,.063),float3(.006,.014,.029),i.uv.y);
     float3 c=band*(.68+.49*moon+groove*.23);
     c+=float3(.017,.027,.040)*crest;
     c=lerp(c,float3(.046,.068,.102),fog*(.28+.18*h)+veil*.16);
     return half4(c,_R171Night.x*smoothstep(.03,.31,i.uv.x)*(.73+.23*i.uv.y));
   }
   ENDHLSL
  }
 }
}
