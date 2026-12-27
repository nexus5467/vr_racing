Shader "VRRacing/R173/Wake" {
 SubShader {
 Tags {"RenderPipeline"="UniversalPipeline"}
 Pass {
   Name "R173Drainage"
   Tags {"LightMode"="R173Drainage"}
   ZTest Always ZWrite Off Cull Off
   BlendOp Max
   Blend One One
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   float4 _R173Wake;
   struct Input {float3 p:POSITION;float4 data:TEXCOORD0;float4 axis:TEXCOORD1;};
   struct Output {float4 p:SV_POSITION;float4 data:TEXCOORD0;float2 axis:TEXCOORD1;};
   Output vert(Input i){
       Output o;
       float2 xy=(i.p.xz-_R173Wake.xy)*(2*_R173Wake.z);
       #if UNITY_UV_STARTS_AT_TOP
           xy.y=-xy.y;
       #endif
       o.p=float4(xy,.5,1);
       o.data=float4(i.data.x,max(0,_R173Wake.w-i.data.y),i.data.zw);
       o.axis=i.axis.xy;
       return o;
   }
   // R removes water at contact, G is the crest. BA encodes the horizontal
   // normal multiplied by coverage so bilinear interpolation can fade it out.
   half4 frag(Output i):SV_Target{
       float age=i.data.y;
       float decay=1-smoothstep(.035,.72,age);
       float force=i.data.w*decay;
       float x=abs(i.data.x);
       float displaced=1-smoothstep(max(.01,i.data.z-.058),i.data.z+.061,x);
       float centre=i.data.z+.029+age*.416;
       float crest=1-smoothstep(.004,.083+age*.056,abs(x-centre));
       float rebound=.37*(1-smoothstep(.012,.089,abs(x-centre+.136)))*smoothstep(.09,.33,age);
       float edge=force*(crest+rebound)*(1-smoothstep(.47,.55,x));
       float2 slope=sign(i.data.x)*i.axis*(crest-rebound)*force;
       return half4(displaced*force,edge,.5*(edge+clamp(slope,-edge,edge)));
   }
   ENDHLSL
 }
 }
}
