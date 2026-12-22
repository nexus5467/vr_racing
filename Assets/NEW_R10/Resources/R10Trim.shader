Shader "VRRacing/NewR10/Trim" {
 Properties{_MaterialKind("Role",Float)=0}
 SubShader{
  Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
  Pass{
   Cull Off ZWrite On
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex R10Vert
   #pragma fragment frag
   #pragma multi_compile_instancing
   #include "../Shaders/Light.hlsl"
   CBUFFER_START(UnityPerMaterial)
   float _MaterialKind;
   float4x4 _BodyLocal;
   CBUFFER_END
   half4 frag(R10Data i):SV_Target{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    float3 q=mul(_BodyLocal,float4(i.ws,1)).xyz;
    float3 n=normalize(i.n),v=normalize(GetCameraPositionWS()-i.ws);
    float nv=abs(dot(n,v)),fr=pow(1-nv,3);
    float3 refl=R10Env(reflect(-v,n),4.1);
    float3 field=R10Night();
    if(_MaterialKind>1.5){
       float3 rubber=float3(.019,.021,.023)*(.52+.53*saturate(n.y+.32));
       rubber*=lerp(1.0,.44,step(.5,abs(i.uv.x-14.0)));
       return half4(rubber*field+refl*(.009+.013*fr),1);
    }
    float intensity=.54+.46*saturate(.35+.65*n.y+.2*dot(n,GetMainLight().direction));
    float3 colour;
    if(_MaterialKind<.5){
      bool band=q.y>.87 && q.z>-.31 && q.z<.54;
      float pillar=saturate((abs(q.x-.01)-.51)*8);
      float seam=q.z+.219*(q.x-.011)*(q.x-.011)+.006*q.x;
      float lip=smoothstep(-.173,-.168,seam)*(1-smoothstep(-.155,-.15,seam))*(1-pillar);
      float grade=band?(.69+.16*pillar+.19*sin(seam*39)):0;
      colour=lerp(float3(.009,.012,.017),float3(.045,.054,.067),saturate(grade));
      colour=lerp(colour,float3(.022,.028,.033),lip);
      if(q.z<-.28||q.y<.83)colour*=.61;
    }else{
      colour=float3(.028,.034,.041);
      float slope=abs(q.z-.154-.088*q.x*q.x);
      colour*=.68+.32*smoothstep(.0,.014,slope);
      colour*=.59+.41*smoothstep(.76,.94,q.y);
    }
    float2 warp=(q.xy+float2(.87,1.44)*q.z)*496;
    float2 f=abs(frac(warp)-.5);
    float grain=smoothstep(.05,.49,length(f));
    colour*=1+.18*(grain-.55)*(1-smoothstep(.32,1.4,length(fwidth(warp))));
    return half4(colour*field*intensity+refl*(.022+.092*fr),1);
   }
   ENDHLSL
  }
 }
}
