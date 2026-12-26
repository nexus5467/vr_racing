Shader "VRRacing/R154/Gravel wheels"
{
 Properties { _Gallery("Indoor",Float)=0 }
 SubShader {
  Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
  Pass {
   Cull Back
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_instancing
   #include "../Shaders/Light.hlsl"
   float4 _R148Bays[12];
   float4 _R144Sky,_R144Source,_R144Edges;
   CBUFFER_START(UnityPerMaterial)
    float _Gallery;
   CBUFFER_END
   struct A {float4 p:POSITION;float3 n:NORMAL;half4 c:COLOR;float2 uv:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID};
   struct V {float4 pos:SV_POSITION;float3 ws:TEXCOORD0;float3 n:TEXCOORD1;half4 color:TEXCOORD2;float2 q:TEXCOORD3;float2 uv:TEXCOORD4;UNITY_VERTEX_OUTPUT_STEREO};
   V vert(A i){
    V o;UNITY_SETUP_INSTANCE_ID(i);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.ws=TransformObjectToWorld(i.p.xyz);o.pos=TransformWorldToHClip(o.ws);
    o.n=TransformObjectToWorldNormal(i.n);o.q=i.p.yz;o.uv=i.uv;
    o.color=half4(i.c.rgb*i.c.rgb,i.c.a);
    return o;
   }
   half4 frag(V i):SV_Target{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    float3 n=SafeNormalize(i.n),v=GetWorldSpaceNormalizeViewDir(i.ws),r=reflect(-v,n);
    half3 pigment=i.color.rgb;
    half gloss=i.color.a;
    half ao=i.uv.y;
    float radius=length(i.q);
    // The thin channels fade into the average rubber colour at distance.
    if(i.uv.x>.5&&i.uv.x<2.5){
     float pitch=atan2(i.q.x,i.q.y)*.15915494;
     float dx=max(.00012,fwidth(radius));
     float arc=length(fwidth(i.q))/max(radius,.05);
     if(i.uv.x<1.5){
      float groove=abs(frac((radius-.249)*114)-.5);
      float ribs=smoothstep(.17,.28,groove);
      float block=abs(frac(pitch*54+(radius-.3)*27)-.5);
      float tread=smoothstep(.085,.14,block);
      float side=smoothstep(.295,.313,radius);
      float strength=1-smoothstep(.002,.008,dx+arc*.019);
      pigment*=.82+lerp(lerp(-.08,.085,ribs),lerp(-.6,.11,tread),side)*strength;
      float cord=(1-smoothstep(.0007,.0019+dx,abs(radius-.287)))*(1-smoothstep(.002,.008,dx));
      pigment+=.008*cord;
      pigment*=1-.29*smoothstep(.285,.314,radius)*smoothstep(.42,.93,n.y);
     }else{
      float2 hole=float2((frac(pitch*32+radius*6)-.5)*.029,frac((radius-.111)*54)*.0185-.00925);
      float vent=1-smoothstep(.002,.0034+dx,length(hole));
      pigment*=1-.86*vent*(1-smoothstep(.002,.007,dx+arc*.04));
      pigment*=.93+.055*sin(radius*2600)*(1-smoothstep(.0003,.0018,dx));
     }
    }
    half3 sky,key;
    float3 lightDir;
    if(_Gallery>.5){
     float4 bay=_R148Bays[5];
     lightDir=normalize(bay.xyz+float3(0,4,-1)-i.ws);
     sky=half3(.41,.48,.58)*(.69+.49*bay.w);
     key=half3(.98,.87,.76)*(.4+.77*bay.w);
    }else{
     Light sun=GetMainLight();
     lightDir=sun.direction;
     sky=lerp(R10Night(),_R144Sky.rgb,_R144Edges.w);
     key=lerp(min(sun.color,1.5)*R10Night(),_R144Source.rgb,_R144Edges.w);
    }
    half facing=saturate(dot(n,lightDir));
    half fres=Pow4(1-saturate(dot(n,v)));
    half3 lit=pigment*(sky*(.43+.24*n.y)+key*(.06+.56*facing));
    half strip=exp2(-59*abs(abs(r.y+.1*r.z)-.47));
    half flash=exp2((saturate(dot(r,lightDir))-1)*lerp(14,108,gloss));
    lit+=sky*(.005+.16*gloss*gloss)*(.29+.21*r.y+.18*fres+1.12*strip);
    lit+=key*flash*(.008+.35*gloss);
    lit*=ao*(.91+.09*n.y);
    return half4(lit/(1+.31*lit),1);
   }
   ENDHLSL
  }
 }
}
