Shader "VRRacing/R147/Showroom enamel"{
 Properties{
  _BaseMap("Base",2D)="white"{}
  _Tint("Pigment",Color)=(.2,.2,.2,1)
  _Pack("Coat / Metal / Emission / Kit",Vector)=(.3,0,0,0)
  _Depth("Depth write",Float)=1
  _Blend("Source",Float)=1
  _Back("Destination",Float)=0
 }
 SubShader{
  Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Geometry" "RenderType"="Opaque"}
  Pass{
   Cull Back ZWrite [_Depth] Blend [_Blend] [_Back]
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma target 3.5
   #pragma multi_compile_instancing
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
   CBUFFER_START(UnityPerMaterial)
    float4 _BaseMap_ST,_Tint,_Pack;
   CBUFFER_END
   struct A{float4 p:POSITION;float3 n:NORMAL;float2 uv:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID};
   struct V{float4 clip:SV_POSITION;float3 p:TEXCOORD0;float3 n:TEXCOORD1;float2 uv:TEXCOORD2;UNITY_VERTEX_OUTPUT_STEREO};
   V vert(A i){
    V o;UNITY_SETUP_INSTANCE_ID(i);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.p=TransformObjectToWorld(i.p.xyz);o.clip=TransformWorldToHClip(o.p);
    o.n=TransformObjectToWorldNormal(i.n);o.uv=TRANSFORM_TEX(i.uv,_BaseMap);return o;
   }
   half4 frag(V i):SV_Target{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    float3 n=normalize(i.n),view=normalize(GetCameraPositionWS()-i.p);
    float3 ray=reflect(-view,n);
    float edge=1-saturate(dot(n,view));
    float3 paint=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb*_Tint.rgb;
    float coat=_Pack.x,metal=_Pack.y,glow=_Pack.z;
    if(_Pack.w>.5){
     int id=(int)round(i.uv.x);
     if(id==1||id==2||id==3){paint=id==2?.36:.126;metal=.7;}
     if(id==4)paint=float3(.97,.296,.026);
     if(id==5||id==6||id==7){paint=float3(.61,.007,.005);glow=id==7?.74:0;}
     if(id==8){paint=float3(.021,.055,.112);metal=.41;}
     if(id==9){paint=float3(.61,.835,1);glow=.94;}
    }
    // Long ceiling lights and two banks of windows in the clear coat.
    float3 hit=i.p+ray*((6.5-i.p.y)/max(.13,ray.y));
    float tube=abs(frac(hit.z/6+.5)-.5);
    float track=abs(abs(hit.x)-4.9);
    float soft=.012+min(.22,fwidth(tube)*1.6)+(1-coat)*.11;
    float strip=(1-smoothstep(.018,.018+soft,tube))*smoothstep(.12,.68,ray.y);
    float ribbon=(1-smoothstep(.065,.44+soft,track))*smoothstep(.26,.8,ray.y);
    float3 env=lerp(float3(.039,.034,.04),float3(.26,.338,.46),smoothstep(-.22,.32,ray.y));
    env+=float3(1,.89,.74)*(strip*2.16+ribbon*1.63);
    env+=float3(.38,.61,.97)*smoothstep(.57,1,abs(ray.x))*(1-smoothstep(.02,.38,abs(ray.y-.16)));
    float top=saturate(n.y*.58+.43);
    float3 key=normalize(float3(.63,.82,-.38));
    float first=saturate(dot(n,key));
    float second=saturate(dot(n,normalize(float3(-.72,.73,.25))));
    float3 lit=paint*(float3(.17,.18,.235)+top*float3(.43,.47,.53)+
                first*float3(.76,.671,.578)+second*float3(.48,.53,.74)+glow);
    float fres=.044+.956*pow(edge,5);
    lit+=env*coat*(fres*(.75+.19*top)+metal*paint*.54);
    lit+=pow(saturate(dot(ray,key)),49)*coat*.19;
    lit*=.49+.51*smoothstep(0,.49,i.p.y);
    // Preserve detail in pale finishes and highlights under the nearest softbox.
    float peak=max(lit.r,max(lit.g,lit.b));
    float extra=max(0,peak-.62);
    lit*=(min(peak,.62)+.38*extra/(extra+.38))/max(.0001,peak);
    return half4(lit,lerp(_Tint.a,1,edge*edge));
   }
   ENDHLSL
  }
 }
}
