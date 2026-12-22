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
   #include "../Shaders/R13Light.hlsl"
   TEXTURE2D(_R12Grain);SAMPLER(sampler_R12Grain);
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
    float pillar=smoothstep(.46,.71,abs(q.x-.01));
    float seam=q.z+.219*(q.x-.011)*(q.x-.011)+.006*q.x;
    float roll=smoothstep(-.25,-.07,seam)*(1-smoothstep(.19,.46,seam));
    float height=smoothstep(.69,.94,q.y);
    float2 hideUV=q.xy+float2(.63,-.94)*q.z;
    float grain=SAMPLE_TEXTURE2D(_R12Grain,sampler_R12Grain,hideUV*3.72).r-.5;
    float groove=smoothstep(-.174,-.168,seam)*(1-smoothstep(-.157,-.151,seam))*(1-pillar)*height;
    float3 leather=lerp(float3(.022,.018,.017),float3(.043,.036,.034),height);
    leather=lerp(leather,float3(.053,.051,.049),pillar*.57);
    leather*=(.91+.12*roll)*(1-.17*groove)*(1+.30*grain);
    float direction=saturate(.47+.44*n.y+.1*dot(n,GetMainLight().direction));
    float rollHighlight=pow(saturate(n.y*.52+dot(n,v)*.53),5);
    leather+=float3(.018,.015,.012)*rollHighlight*(1+.18*grain);
    float3 coat=leather*(.22+.78*field)*(.82+.18*direction);
    coat+=refl*(.010+.024*fr)*(1+.65*grain);

    if(_MaterialKind<.5){
      float originalPillar=saturate((abs(q.x-.01)-.51)*8);
      float lip=smoothstep(-.173,-.168,seam)*(1-smoothstep(-.155,-.15,seam))*(1-originalPillar);
      bool band=q.y>.87&&q.z>-.31&&q.z<.54;
      float grade=band?(.69+.16*originalPillar+.19*sin(seam*39)):0;
      float3 baseTrim=lerp(float3(.009,.012,.017),float3(.045,.054,.067),saturate(grade));
      baseTrim=lerp(baseTrim,float3(.022,.028,.033),lip);
      if(q.z<-.28||q.y<.83)baseTrim*=.61;
      float2 warp=(q.xy+float2(.87,1.44)*q.z)*496;
      float originalGrain=smoothstep(.05,.49,length(abs(frac(warp)-.5)));
      baseTrim*=1+.18*(originalGrain-.55)*(1-smoothstep(.32,1.4,length(fwidth(warp))));
      float intensity=.54+.46*saturate(.35+.65*n.y+.2*dot(n,GetMainLight().direction));
      baseTrim=baseTrim*field*intensity+refl*(.022+.092*fr);
      float dash=1-smoothstep(.955,1.012,q.y);
      float leatherZone=smoothstep(.817,.88,q.y)*smoothstep(-.38,-.28,q.z)
       *(1-smoothstep(.47,.56,q.z))*max(dash,pillar);
      coat=lerp(baseTrim,coat,leatherZone);
    }
    float3 indirect=R13Cabin(i.ws,n,v,0);
    float localAO=1-smoothstep(.72,.88,abs(q.x));
    coat*=lerp(1,indirect,localAO);
    float2 dial=(q.xy-float2(-.38,.87))*float2(5.3,7.8);
    coat+=float3(.041,.009,.002)*exp2(-dot(dial,dial))*exp2(-7*abs(q.z-.15))*(.25+_R13Glow.x);
    return half4(coat,1);
   }
   ENDHLSL
  }
 }
}
