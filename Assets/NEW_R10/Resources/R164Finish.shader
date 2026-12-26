Shader "VRRacing/NewR164/Arrival" {
 SubShader{
  Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+20" "DisableBatching"="True"}
  Pass{
   Cull Off ZWrite On
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_instancing
   #include "../../NEW_R08/Shaders/Nocturne.hlsl"
   CBUFFER_START(UnityPerMaterial)
   float4 _Dock;
   float4 _R165Bays[7];
   CBUFFER_END
   struct A {float4 p:POSITION;float3 n:NORMAL;float2 uv:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID};
   struct V {float4 clip:SV_POSITION;float3 p:TEXCOORD0;float3 n:TEXCOORD1;float k:TEXCOORD2;UNITY_VERTEX_OUTPUT_STEREO};
   V vert(A i){
    V o;UNITY_SETUP_INSTANCE_ID(i);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.k=floor(i.uv.x);
    // Keep the metal pad below the car's 19 mm contact-shadow mesh.
    if(o.k==8){i.p.y*=.31;i.p.x*=.978;}
    o.clip=TransformObjectToHClip(i.p.xyz);o.p=i.p.xyz;o.n=i.n;
    if(o.k>=11&&o.k<=16&&abs(o.k-10-max(1,_Dock.w))>.3)o.clip=float4(0,0,-2,1);
    if(o.k>=27&&abs(o.k-20-_Dock.w)>.3)o.clip=float4(0,0,-2,1);
    if(o.k>=20&&o.k<=26&&_R165Bays[clamp((int)o.k-20,0,6)].w<.5)o.clip=float4(0,0,-2,1);
    return o;
   }
   half4 frag(V i):SV_Target{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    float3 q=i.p,p=q+float3(529.534,126,3899),v=route(GetCameraPositionWS())-p;
    float d=max(.01,length(v));v/=d;
    float3 n=normalize(i.n);
    int k=(int)round(i.k);
    float rim=saturate(1-abs(dot(n,v)));
    float3 c=float3(.014,.019,.032);
    if(k==1)c=float3(.033,.043,.062);
    if(k==2){
     float side=abs(n.x)>.5 ? q.z:q.x;
     float2 uv=float2(side*.825,q.y*.337);
     float2 edge=abs(frac(uv)-.5);
     float2 behind=uv-float2(dot(v.xz,float2(1,1)),v.y)*float2(.52,.27);
     float2 cell=frac(behind);
     float light=hash2(floor(behind));
     float lamp=smoothstep(.27,.88,light)*smoothstep(.075,.16,cell.x)*
       (1-smoothstep(.77,.98,cell.x))*(.24+.76*cell.y);
     lamp*=1-.55*smoothstep(.57,.63,cell.y)*(1-smoothstep(.68,.78,cell.y));
     float glass=(1-smoothstep(.44,.481,edge.x))*(1-smoothstep(.424,.465,edge.y));
     float3 room=lerp(float3(.009,.027,.044),float3(.68,.259,.074),lamp);
     room+=float3(.07,.103,.137)*(.3+.7*rim)*smoothstep(.26,.73,frac(side*.26+q.y*.11-v.x*.38));
     c=lerp(float3(.009,.014,.026),room,glass);
    }
    if(k==5)c=float3(.40,.225,.112);
    float band=saturate(1-abs(q.y-4)*.13);
    float3 baseLit=c*(.34+.46*abs(dot(n,MoonDir))+.28*band);
    if(k==0||k==1||k==5){
     float beam=saturate(1-abs(q.y-7.3)*.21);
     float x=abs(q.x);
     float fx=min(abs(x-5.7),min(abs(x-10),min(abs(x-15),abs(x-20))));
     float fz=abs(frac((q.z+11.5)/7+.5)-.5)*7;
     float spot=rcp(1+fx*fx*.47+fz*fz*.71);
     float edgeGlow=exp2(-2.2*abs(abs(q.y-5.2)-3.18))*saturate(8-x)*smoothstep(16,19,q.z);
     baseLit+=float3(.22,.11,.04)*spot*beam*beam;
     baseLit+=float3(.015,.125,.192)*edgeGlow;
     baseLit*=.71+.29*smoothstep(.03,.13,frac((q.z+q.x)*.72));
     if(k==5)baseLit*=.71;
     // Narrow blue bounce below the curved roof and warmer jambs.
     float aisle=exp2(-.62*abs(x-3.4)-.87*abs(q.y-5.94))*saturate(6.3-abs(q.z));
     baseLit+=float3(.091,.176,.241)*aisle;
     float3 reflected=reflect(-v,n);
     float rimShade=exp2(-abs(reflected.y-.27)*9.7);
     baseLit+=float3(.116,.088,.064)*rimShade*(k==5?.79:.27)*(.55+rim);
     if(q.z>19&&abs(q.x)<7.33)baseLit*=.67+.33*smoothstep(.0,.53,abs(q.y-5.2));
    }
    c=baseLit+float3(.079,.101,.139)*rim*rim*.45;
    if(k==3)c=float3(.055,.627,.91);
    if(k==4)c=float3(.85,.91,.99);
    if(k==6)c=float3(1,.418,.098);
    if(k==7){
     float wave=.5+.5*cos(q.z*.65-_R08Clock*3.3);
     c=lerp(float3(.092,.675,.93)*(.84+.16*wave),float3(.18,.95,.57),_Dock.x);
    }
    if(k==17||k==18){
     float3 warm=k==17?float3(.95,.742,.525):float3(.536,.826,.975);
     c=warm*(.77+.21*abs(n.y))*(.91+.09*saturate(3.52-abs(q.z)));
    }
    [branch] if(k==8||(k>=20&&k<=26)){
     bool sideBay=k>=20;
     float4 pad=_R165Bays[clamp(k-20,0,6)];
     float2 local=sideBay?q.xz-pad.xy:q.xz;
     float r=length(local);
     float2 tiles=q.xz*float2(.89,.51)+.5;
     float2 seamDist=abs(frac(tiles)-.5);
     float2 aa=max(.002,fwidth(tiles)*.68);
     float2 cuts=smoothstep(.493-aa,.497+aa,seamDist);
     float seams=1-.61*max(cuts.x,cuts.y);
     float brush=hash2(floor(tiles));
     float dyn=saturate(1-abs(r-5.54)*.84);
     float3 bounce=lerp(float3(.034,.212,.328),float3(.043,.315,.192),_Dock.x);
     float2 mirrored=q.xz-8.45*v.xz/max(.14,v.y);
     float glow=exp2(-1.68*abs(length(mirrored)-4.68));
     float shine=pow(saturate(rim),2);
     c=float3(.018,.03,.042)*(.86+.19*brush)+bounce*dyn*dyn*.67;
     c+=float3(.013,.022,.033)*saturate(1-r*.194)+.018*shine;
     float2 l=abs(frac((mirrored+float2(.1,11.5))/float2(5,7)+.5)-.5)*float2(5,7);
     float lamp=rcp(1+1.41*l.x*l.x+4.17*l.y*l.y)*saturate(29-abs(mirrored.x))*saturate(16-abs(mirrored.y));
     c+=float3(.159,.129,.103)*lamp*(.61+shine);
     // The lower lamps run between the steel supports. Their inverse
     // image changes with each eye, and is softened by the tile roughness.
     float2 low=q.xz-5.89*v.xz/max(.095,v.y);
     float lineDistance=abs(abs(low.x)-3.4);
     float shade=max(0,abs(low.y)-3.51);
     float streak=rcp(1+lineDistance*lineDistance*3.3+shade*shade*2);
     float3 source=low.x<0?float3(1,.697,.416):float3(.412,.759,1);
     float gloss=.68+.19*brush+.27*shine;
     c=(c+float3(.246,.31,.314)*glow+source*streak*.181*gloss)*seams;
     if(sideBay){
      float2 a=abs(local);
      float marker=abs(max(a.x-2.39,a.y-3.37));
      float aa=clamp(fwidth(marker),.007,.35);
      float ends=smoothstep(3.45,4.35,a.x+a.y);
      float lineCover=saturate((.067+aa-marker)/(.001+2*aa))*min(1,.072/aa);
      float3 signal=lerp(float3(.73,.341,.121),float3(.087,.625,.533),pad.z);
      float sheen=exp2(-abs(a.x-2.35)*2.75);
      float pool=exp2(-dot(local*local,float2(.127,.072)));
      float3 matt=(float3(.017,.027,.043)+float3(.044,.049,.059)*pool+
                   float3(.17,.118,.076)*lamp+sheen*signal*.064)*seams;
      float apron=smoothstep(0,.49,min(3.57-a.x,4.10-a.y));
      c=matt*(.57+.43*apron)+signal*ends*(lineCover+.23*exp2(-marker*7));
     }
    }
    if((k>=11&&k<=16)||k>=27)c=_Dock.w<.5?float3(.058,.094,.135):float3(1,.56,.162);
    return display8(air8(c,p,v,d),1);
   }
   ENDHLSL
  }
 }
}
