Shader "VRRacing/R12/CabinFinish"
{
 Properties{
  _Accent("Lacquer",Color)=(.8,.23,.14,1)
  _Trim("Dyed hide",Color)=(.25,.18,.16,1)
 }
 SubShader{
  Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" "DisableBatching"="True"}
  Pass{
   Cull Back ZWrite On
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex R13Vert
   #pragma fragment frag
   #pragma multi_compile_instancing
   #include "../Shaders/Light.hlsl"
   #include "../Shaders/R13Light.hlsl"
   TEXTURE2D(_R12Grain);SAMPLER(sampler_R12Grain);
   CBUFFER_START(UnityPerMaterial)
   float4 _Accent,_Trim;
   float4 _R13Pivots[15];
   float4 _R13Inputs,_R13Motion,_R13Selector;
   CBUFFER_END
   #include "../Shaders/R13Motion.hlsl"
   half4 frag(R10Data i):SV_Target{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    float3 view=normalize(GetCameraPositionWS()-i.ws);
    float3 n=normalize(i.n);
    float2 uv=(i.local.xy+i.local.z*float2(.763,-.583));
    float4 micro=SAMPLE_TEXTURE2D(_R12Grain,sampler_R12Grain,uv*4.5)-.5;
    float4 wide=SAMPLE_TEXTURE2D(_R12Grain,sampler_R12Grain,uv*float2(1.53,3.7))-.5;
    float2 holes=uv*208;
    float fade=1-smoothstep(.39,1.04,length(fwidth(holes)));
    float st=(i.local.x+.62*i.local.y+i.local.z)*158;
    float seam=lerp(.71,smoothstep(.12,.24,abs(frac(st)-.5)),1-smoothstep(.2,.85,fwidth(st)));
    int k=(int)round(i.uv.x);
    float3 base=_Trim.rgb*(.72+.23*micro.r);
    float rough=.54-.18*micro.r;
    float metal=0;
    float3 emission=0;
    if(k==1||k==13){base=float3(.018,.021,.026)*(1+.31*micro.r);rough=k==1?.52:.72;}
    if(k==2){base=_Accent.rgb*.70;rough=.32;}
    if(k==3||k==4||k==18){
       base=(k==3?float3(.42,.46,.5):k==4?float3(.082,.095,.111):float3(.59,.36,.146))*(1+.18*micro.g);
       metal=1;rough=(k==4?.405:.285)+.10*micro.g;
    }
    if(k==5){base=float3(.004,.005,.008);rough=.87;}
    if(k==6){base=_Trim.rgb*(1.4+.25*micro.r);rough=.45;}
    if(k==7){base=lerp(_Accent.rgb,.45.xxx,.22)*(.1+.72*seam);rough=.76;}
    if(k==8){base=float3(.022,.027,.036)*(1+.67*micro.a);rough=.27+.14*micro.a;}
    if(k==9||k==10||k==11){
     float3 ink=k==9?float3(.75,.88,1):k==10?float3(.97,.037,.009):float3(.06,.44,1);
     emission=ink*(k==9?.62:.34);base=ink*.30;
    }
    if(k==12){base=lerp(float3(.134,.049,.012),_Trim.rgb,.32)*(1+.95*wide.b);rough=.30+.06*wide.b;}
    if(k==14){base=float3(.54,.57,.61);rough=.44;}
    if(k==15||k==16){
     float hole=1-smoothstep(.20,.29,length(frac(holes)-.5));
     base=(k==15?_Trim.rgb:float3(.05,.059,.066))*(.81+.26*micro.r)*(1-.78*lerp(.19,hole,fade));
     rough=.58;
    }
    if(k==17){base=float3(.009,.018,.026);rough=.20;}
    if(k==19){base=float3(.019,.021,.026)*(1+.42*micro.a);rough=.84;}
    float ao=frac(i.uv.y);
    int response=(int)floor(i.uv.y);
    float active=0;
    if(response>=11&&response<=13)active=step(abs((response-12)-_R13Motion.w),.2);
    if(response==9||response==10)active=_R13Inputs.y;
    if(response==4)active=_R13Inputs.z;
    float nearMetal=1-smoothstep(.002,.011,abs(i.local.x));
    float wear=saturate((.65*wide.r+.40)*(.51+.49*nearMetal));
    if(k==1||k==15||k==13)rough-=wear*.131;
    float3 tileN=normalize(n+.079*(micro.r*float3(.33,-.12,1)+micro.a*float3(1,.24,-.13))*(1-metal));
    n=tileN;
    float nv=saturate(dot(n,view));
    float3 ray=reflect(-view,n);
    float3 env=R10Env(ray,1.1+rough*4.8);
    float ambient=saturate(.52+.4*n.y+.12*dot(n,GetMainLight().direction));
    float3 night=R10Night();
    float edge=pow(1-nv,4);
    float grain=lerp(micro.r,micro.g,metal);
    float spec=exp2(-abs(ray.y-.32+grain*.053)*(11-rough*8));
    float3 incident=env*(.68-.34*rough)+night*spec*(.4-.27*rough);
    float3 f0=lerp(float3(.038,.039,.042),base,metal);
    float3 color=base*(1-metal*.78)*(.39+.65*ambient)*(.22+.78*night);
    color+=lerp(f0,1,edge*.64)*incident*(1-.81*rough);
    if(k==19)color+=float3(.05,.043,.04)*edge*night;
    color*=R13Cabin(i.ws,n,view,ao);
    float grazing=pow(1-nv,3);
    float brushed=exp2(-abs(ray.y-.29+micro.g*.08)*18);
    color+=metal*(1-ao*.8)*night*(.028+.071*brushed+.045*grazing)*(1+micro.g*.4);
    if(k==12||k==8)color+=env*(.024+.033*grazing)*(1-.75*ao);
    emission+=active*float3(.19,.03,.003);
    if(k==9)emission*=.74+.18*_R13Glow.x+.27*_R13Glow.w;
    return half4(color+emission,1);
   }
   ENDHLSL
  }
 }
}
