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
   #include "../Shaders/R148Door.hlsl"
   // R14.8. The entry order matches the two banks of six hanging softboxes.
   float4 _R148Bays[12];
   float4 _R148Welcome;
   int station(float2 xz){
    return 2*(int)clamp(floor(xz.y/6+.5),0,5)+(xz.x>=0?1:0);
   }
   float2 localAxes(float2 d,float side){
    return float2(-.374607*d.x+.927184*side*d.y,-.927184*side*d.x-.374607*d.y);
   }
   float softbox(float2 projected,float lensBlur,out float selected){
    int index=station(projected);
    float4 lightAt=_R148Bays[index];selected=saturate(lightAt.w);
    float2 footprint=localAxes(projected-lightAt.xz,projected.x>=0?1:-1);
    float2 q=abs(footprint)-float2(.56,1.95);
    float sd=length(max(q,0))+min(0,max(q.x,q.y))-.62;
    float sheet=1-smoothstep(.048,.126+lensBlur,abs(sd));
    return sheet+.19*exp2(-abs(sd)*2.17);
   }
   // Body-local lamp centres measured on the source meshes after their gallery offsets.
   // X is half the spacing. Y and Z are height and longitudinal coordinate.
   static const float3 forwardLamp[12]={
    float3(.727,.711,1.919),float3(.626,.647,2.256),float3(.68,.69,1.825),
    float3(.69,.62,1.72),float3(.51,.61,1.905),float3(.685,.65,1.85),
    float3(.65,.673,1.96),float3(.69,.62,1.75),float3(.65,.673,1.96),
    float3(.487,.755,1.917),float3(.535,.771,2.025),float3(.516,.956,2.145)};
   static const float3 rearLamp[12]={
    float3(.638,.904,-2.137),float3(.43,.843,-2.32),float3(.602,.889,-1.91),
    float3(.601,.726,-2.2),float3(.616,.814,-1.95),float3(.69,.869,-2.015),
    float3(.61,.763,-2.198),float3(.601,.726,-2.17),float3(.61,.763,-2.198),
    float3(.552,.837,-2.012),float3(.677,.97,-2.151),float3(.767,.864,-2.082)};
   float patchLight(float3 offset,float3 radii){
    float3 q=offset/radii;
    return 1-smoothstep(.41,1.0,dot(q,q));
   }
   struct A{float4 p:POSITION;float3 n:NORMAL;float2 uv:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID};
   struct V{float4 clip:SV_POSITION;float3 p:TEXCOORD0;float3 n:TEXCOORD1;float2 uv:TEXCOORD2;float3 original:TEXCOORD3;UNITY_VERTEX_OUTPUT_STEREO};
   V vert(A i){
    V o;UNITY_SETUP_INSTANCE_ID(i);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.original=i.p.xyz;
    o.p=TransformObjectToWorld(i.p.xyz);o.clip=TransformWorldToHClip(o.p);
    o.n=TransformObjectToWorldNormal(i.n);o.uv=TRANSFORM_TEX(i.uv,_BaseMap);return o;
   }
   half4 frag(V i):SV_Target{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    R148Clip(i.original);
    float3 n=normalize(i.n),view=normalize(GetCameraPositionWS()-i.p);
    float3 ray=reflect(-view,n);
    float edge=1-saturate(dot(n,view));
    float3 paint=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb*_Tint.rgb;
    float coat=_Pack.x,metal=_Pack.y,glow=_Pack.z;
    float side=i.p.x>=0?1:-1;
    int index=station(i.p.xz);
    float4 bayData=_R148Bays[index];
    float weight=saturate(bayData.w);
    float2 body=localAxes(i.p.xz-bayData.xz,side);
    float3 fixture=float3(abs(body.x),i.p.y,body.y);
    bool front=glow>.37 && body.y>1.1;
    bool back=glow>.3 && body.y< -1.1;
    if(_Pack.w>.5){
     int id=(int)round(i.uv.x);
     if(id==1||id==2||id==3){paint=id==2?.36:.126;metal=.7;}
     if(id==4)paint=float3(.97,.296,.026);
     if(id==5||id==6||id==7)paint=float3(.61,.007,.005);
     if(id==8)paint=float3(.021,.055,.112);
     if(id==9)paint=float3(.61,.835,1);
     front=id==9;back=id==7;
    }
    if(front)paint*=.24;
    // Warm key just ahead of the bonnet, cool rim from the glazed wall. Both
    // move with the assigned bay, so loose doors and fixed panels see the same light.
    float3 keyDir=normalize(bayData.xyz+float3(-side*2.08,4.8,-1.64)-i.p);
    float3 rimDir=normalize(bayData.xyz+float3(side*2.24,3.49,2.53)-i.p);
    float key=saturate(.06+.94*dot(n,keyDir));
    float rim=saturate(dot(n,rimDir));
    float top=saturate(.47+.53*n.y);
    float2 shape=body*float2(.60,.30);
    float pool=exp2(-.61*dot(shape,shape));
    float power=.39+weight*(.65+.33*pool);
    float3 indirect=lerp(float3(.024,.028,.047),float3(.104,.131,.177),top);
    float3 irradiance=indirect+float3(1,.934,.846)*key*power*.84+
                      float3(.472,.672,1)*rim*(.277+.211*weight);
    // Local courtesy lamp underneath the dash. A warm grazing accent reveals
    // the dark trim without raising the illumination of the surrounding hall.
    float3 footwell=float3(body.x,i.p.y-1.19,body.y+.11);
    float courtesy=exp2(-dot(footwell,footwell)*1.66)*weight*saturate(1-coat*2);
    irradiance+=float3(1,.77,.54)*courtesy*(.48+.86*top);
    float3 lit=paint*irradiance*(1-.3*metal);
    // Project the reflected ray onto the actual light height, then filter the
    // rectangular source and ceiling-rib highlights with a finite angular spread.
    float3 hit=i.p+ray*((4.825-i.p.y)/max(.13,ray.y));
    float blur=min(.41,length(fwidth(hit.xz))*.42)+(1-coat)*.173;
    float other;
    float strip=softbox(hit.xz,blur,other)*smoothstep(.155,.52,ray.y);
    float2 arch=i.p.xz+ray.xz*((6.82-i.p.y)/max(.22,ray.y));
    float tube=abs(frac(arch.y/6)-.5);
    float lattice=1-smoothstep(.003,.017+.086*blur,tube);
    float track=1-smoothstep(.027,.113+blur,abs(abs(arch.x)-2.505));
    float3 env=lerp(float3(.016,.02,.026),float3(.102,.151,.227),smoothstep(-.23,.40,ray.y));
    env+=float3(.99,.945,.87)*strip*(1.24+1.74*other);
    env+=float3(1,.789,.547)*(.63*lattice+.98*track)*smoothstep(.29,.68,ray.y);
    env+=float3(.167,.362,.627)*smoothstep(.57,1,abs(ray.x))*(1-smoothstep(.025,.343,abs(ray.y-.16)));
    float fres=.046+.954*edge*edge*edge*edge*edge;
    lit+=env*coat*(fres*(.53+.16*top)+metal*paint*.53);
    lit+=float3(1,.92,.79)*pow(saturate(dot(ray,keyDir)),66)*coat*(.115+.223*weight);
    lit+=float3(.106,.211,.331)*edge*edge*coat*(.22+.48*rim);
    lit*=.38+.62*smoothstep(.01,.57,i.p.y);
    if(front)lit+=float3(.109,.153,.191)*(.25+.45*weight);
    if(back)lit+=float3(.116,.003,.001)*(.43+.39*weight);
    [branch] if(abs(_R148Welcome.x-index)<.35 && abs(body.y)>1.26){
     float blink=saturate(_R148Welcome.y),unlock=saturate(_R148Welcome.z);
     float3 ctr=forwardLamp[index],tail=rearLamp[index];
     float3 delta=fixture-ctr;
     float lens=front?1:0;
     float red=back?1:0;
     float flash=front?smoothstep(-.045,.083,delta.x):0;
     // The three heritage vehicles encode lenses in a common atlas. Restrict
     // their additional light to the corresponding physical lens bounds.
     if(index==9){
        lens=max(lens,patchLight(delta,float3(.142,.071,.105)));
        flash=patchLight(fixture-float3(.62,.593,2.021),float3(.059,.047,.054));
     }else if(index==10){
        lens=max(lens,patchLight(delta,float3(.147,.063,.102)));
        flash=patchLight(fixture-float3(.722,.77,1.891),float3(.057,.056,.047));
     }else if(index==11){
        lens=max(lens,patchLight(delta,float3(.131,.134,.058)));
        flash=patchLight(fixture-float3(.756,.772,2.094),float3(.082,.063,.108));
     }else if(index==0){
        lens=max(lens,patchLight(delta,float3(.066,.044,.082)));
        flash=max(flash,patchLight(fixture-float3(.821,.759,1.776),float3(.049,.044,.10)));
     }
     if(body.y<0){
        float3 r=fixture-tail;
        float3 span=index==11?float3(.049,.037,.049):index==10?float3(.093,.091,.046):
                    index==9?float3(.063,.051,.047):float3(.19,.047,.141);
        red=max(red,patchLight(r,span));
        flash=max(flash,red*smoothstep(-.02,.076,r.x));
        if(index==10)flash=patchLight(fixture-float3(.475,.94,-2.191),float3(.049,.045,.031));
        if(index==9)flash=patchLight(fixture-float3(.652,.837,-1.968),float3(.055,.059,.064));
     }
     float amber=blink*flash;
     lit+=float3(.685,.908,1.18)*(lens*unlock*(1-amber));
     lit+=float3(.886,.008,.003)*(red*unlock*(1-amber));
     lit+=float3(1.63,.384,.021)*amber;
    }
    // Luminance shoulder for white paint. Scale all channels together to keep saturation.
    float peak=max(lit.r,max(lit.g,lit.b));
    float extra=max(0,peak-.454);
    lit*=(min(peak,.454)+.508*extra/(extra+.508))/max(.0001,peak);
    return half4(lit,lerp(_Tint.a,1,edge*edge));
   }
   ENDHLSL
  }
 }
}
