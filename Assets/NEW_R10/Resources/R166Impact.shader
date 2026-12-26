Shader "VRRacing/R166/Impact" {
 SubShader{
 Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Transparent+12" "RenderType"="Transparent"}
 Pass{
  Tags{"LightMode"="SRPDefaultUnlit"}
  ZWrite Off ZTest LEqual Cull Off
  Blend One OneMinusSrcAlpha
  HLSLPROGRAM
  #pragma target 3.5
  #pragma vertex vert
  #pragma fragment frag
  #pragma multi_compile_instancing
  #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
  struct In {
   float4 pos:POSITION; float2 uv:TEXCOORD0;float4 velocity:TEXCOORD1;float4 birth:TEXCOORD2;
   UNITY_VERTEX_INPUT_INSTANCE_ID
  };
  struct V {
    float4 clip:SV_POSITION; float4 uv:TEXCOORD0;float3 aux:TEXCOORD1;
    UNITY_VERTEX_OUTPUT_STEREO
  };
  V vert(In i){
   V o=(V)0;
   UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
   float age=max(0,_Time.y-i.birth.x);
   float u=age/max(.0001,abs(i.birth.y));
   if(u>=1||i.birth.y==0){o.clip=float4(-3,-3,0,1);return o;}
   bool spark=i.birth.y<0;
   float3 right=UNITY_MATRIX_V[0].xyz,up=UNITY_MATRIX_V[1].xyz;
   float3 p=i.pos.xyz;
   float3 vel=i.velocity.xyz;
   float damp=spark?3.3:5.5;
   float drag=exp(-damp*age);
   p+=vel*((1-drag)/damp);
   float3 toward=_WorldSpaceCameraPos-p;
   float distance=length(toward);
   float w=i.birth.z;
   float fade=smoothstep(.45,1.6,distance)*saturate((76-distance)*.05);
   if(spark){
    // Slip away from the moving body and cool before reaching the deck.
    float dy=4.905*age*age;
    p.y-=dy;
    float3 axis=vel*drag-float3(0,9.81*age,0);
    float len=max(.001,length(axis));
    float3 side=cross(toward,axis/len);
    side*=rsqrt(max(.00001,dot(side,side)));
    p+=axis/len*(i.uv.x*clamp(.007*len,.026,.22))+side*i.uv.y*max(w,distance*.00082);
    fade*=saturate(1.32-1.3*u)*saturate((i.birth.w-dy+vel.y*((1-drag)/damp))/.075);
   }else{
    p.y+=age*(.46+.46*u);
    float s,c;sincos(i.velocity.w*9.0+age*(i.velocity.w-.5)*2,s,c);
    float2 offset=float2(c*i.uv.x-s*i.uv.y,s*i.uv.x+c*i.uv.y);
    p+=(right*offset.x+up*offset.y)*(w+.48*u);
    fade*=saturate(age*22)*(1-u)*(1-u);
   }
   o.clip=TransformWorldToHClip(p);
   o.uv=float4(i.uv,u,spark?1:0);
   o.aux=float3(i.velocity.w,fade,i.birth.w);
   return o;
  }
  float puff(float2 p){
    float2 f=frac(p);p=floor(p);f=f*f*(3-2*f);
    float4 h=frac(float4(0,1,57,58)+p.x+p.y*57);
    float4 id=p.x+p.y*57+float4(0,1,57,58);
    h=frac(id*.1031);h*=h+33.33;h=frac((h+h)*h);
    return lerp(lerp(h.x,h.y,f.x),lerp(h.z,h.w,f.x),f.y);
  }
  half4 frag(V i):SV_Target{
   UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
   float2 q=i.uv.xy;float r=dot(q,q);
   float t=i.uv.z;
   if(i.uv.w>.5){
    float energy=saturate(1-r)*i.aux.y;
    float3 c=lerp(float3(2.5,1.24,.42),float3(.96,.17,.018),saturate(t+i.aux.x*.36));
    return half4(c*energy*(1.24+q.x*.76),0);
   }
   float2 noise=q*2.15+i.aux.x*8+t;
   float f=puff(noise)*.64+puff(noise*2.9-.47*t)*.36;
   float a=saturate(1-r+(f-.56)*.54)*saturate((1-r)*2.8)*(.22+f*.76)*i.aux.y*i.aux.z;
   return half4(float3(.48,.49,.51)*a,a);
  }
  ENDHLSL
 }
 }
}
