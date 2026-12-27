Shader "VRRacing/R152/Front optics"
{
 Properties {
  [HideInInspector] _RoadSet("Race",Float)=0
  [HideInInspector] _RoadSignals("Main, brake, left, right",Vector)=(0,0,0,0)
 }
 SubShader
 {
  Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
  Pass
  {
   Cull Off
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma target 3.5
   #pragma multi_compile_instancing
   #include "../Shaders/Light.hlsl"
   #include "../Shaders/R172Coat.hlsl"
   #include "../Shaders/R167Panel.hlsl"
   float4 _R148Welcome;
   CBUFFER_START(UnityPerMaterial)
    float4 _RoadSignals;
    float _RoadSet;
   CBUFFER_END
   struct A { float4 p:POSITION; float3 n:NORMAL; float4 uv:TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
   struct V { float4 pos:SV_POSITION; float3 p:TEXCOORD0; float3 n:TEXCOORD1; float4 uv:TEXCOORD2; half turn:TEXCOORD3; half side:TEXCOORD4; UNITY_VERTEX_OUTPUT_STEREO };
   V vert(A i)
   {
    V o;
    UNITY_SETUP_INSTANCE_ID(i);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.p=TransformObjectToWorld(i.p.xyz);
    o.n=TransformObjectToWorldNormal(i.n);
    if(_RoadSet>.5)R167Bend(o.p,o.n,7);
    o.pos=TransformWorldToHClip(o.p);
    o.uv=i.uv;
    // NEW R14.40. The 812 ribbon and indicator have unused disk UVs.
    // Project the guide in fixed housing space in both race and showroom.
    if(i.uv.z>13.5 && i.uv.z<15.5){
        float3 lamp=i.p.xyz+float3(-.006969452,.05169989,.016266823)*_RoadSet;
        o.uv.x=dot(lamp.yz-float2(.618,2.173),float2(28.,-59.));
    }
    o.side=i.p.x<0?-1:1;
    o.turn=i.p.x<0?_RoadSignals.z:_RoadSignals.w;
    return o;
   }
   half4 frag(V i):SV_Target
   {
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    float3 n=SafeNormalize(i.n);
    float3 v=GetWorldSpaceNormalizeViewDir(i.p);
    float3 r=reflect(-v,n);
    float f=Pow4(1-saturate(abs(dot(v,n))));
    float stripe=abs(abs(r.y+.16*r.x)-.57);
    float glint=1-smoothstep(.015,.085+fwidth(stripe),stripe);
    float3 env=float3(.42,.60,.82)*(.12+.27*r.y+.18*r.y*r.y)+glint*float3(.88,.87,.83)+.2*f;
    float2 q=i.uv.xy;
    float d=length(q);
    int k=(int)(i.uv.z+.5);
    float2 on=_R148Welcome.yz*(abs(i.uv.w-_R148Welcome.x)<.4?1:0);
    if(_RoadSet>.5){
     on=float2(i.turn,_RoadSignals.x);
     env*=lerp(1,.36,on.y);
    }
    float3 ice=float3(.66,.855,1);
    float3 gold=float3(1,.33,.035);
    if(abs(i.uv.w-5)<.25) on.y*=.73;
    float3 c=.009+.067*env;
    // Only the new 812 shells use IDs 8 and higher. The filament and
    // refracted pupil are evaluated in the physical lens' tangent disk.
    [branch] if(k>=8){
        float facing=saturate(abs(dot(n,v)));
        float spread=dot(fwidth(r),fwidth(r));
        // The projector, reflector cups and perimeter share the same light
        // field as the enamel instead of an always-on studio strip.
        [branch] if(_RoadSet>.5){
            float mip=.92+.5*log2(1+1800*spread);
            float3 sky=R10Env(r,min(4.35,mip));
            env=R172Local(sky,i.p,r,mip,0);
            env+=R172Lights(i.p,r,spread)*_R171Night.x;
            env*=.91-.28*on.y;
        }
        float3 steel=float3(.72,.81,.93);
        float3 cold=float3(.36,.67,1);
        float3 shell=env*(.23+.43*f)+float3(.018,.024,.036);
        if(k>=16){
            // R14.34. Black mask, nickel lip and the two alternating groups of
            // reflector facets. Angular filtering keeps the radial grooves stable.
            float teeth=abs(frac(atan2(q.y,q.x)*4.456338)-.5);
            float detail=1-smoothstep(.044,.24,length(fwidth(q)));
            float shoulder=pow(1-facing,3);
            float3 metal=lerp(float3(.072,.088,.112),float3(.28,.32,.36),facing);
            float3 iris=lerp(float3(.085,.129,.19),float3(.20,.146,.112),.42+.41*r.x);
            float3 blade=lerp(iris,metal,.54+.36*detail*smoothstep(.08,.32,teeth));
            c=blade*(.26+.63*env)+float3(.059,.106,.154)*shoulder;
            if(k==16)c=steel*(.16+.60*env+.18*shoulder);
            if(k==17)c=float3(.008,.012,.019)+env*.083;
            if(k==19)c*=.64;
            if(k>=18)c+=on.y*ice*(.13+facing*.5);
        }
        if(k==8)c=.29*shell;
        if(k==9)c=.063+steel*(.72*env+.11*facing);
        if(k==10)c=float3(.019,.025,.039)+.37*env+ice*(.042+.24*on.y);
        if(k==9)c+=steel*(.055+.18*f);
        if(k==11){
            // Project each eye through the aspheric element. Keep the
            // aperture in lamp space when the vehicle changes heading.
            float3 eyeMap=TransformWorldToObjectDir(v);
            // R152FrontOptics. Fitted local disk basis (26 mm per UV).
            // Both lenses yaw out and tilt up. The vertex disk has 16.06
            // mm of quadratic sag per unit radius squared.
            float3 ex=float3(.98699,0,-.16078*i.side);
            float3 ey=float3(-.02374*i.side,.98912,-.14531);
            float3 axis=cross(ex,ey);
            float3 eye=float3(dot(eyeMap,ex),dot(eyeMap,ey),dot(eyeMap,axis));
            float3 capN=normalize(float3(q*1.235,1));
            float3 path=refract(-eye,capN,1.0/1.517);
            float gap=max(.09,.845-.617*dot(q,q));
            float2 uv=q+path.xy*gap/max(.19,-path.z);
            float radial=dot(uv,uv);
            uv*=.78+.13*min(1,radial);
            float rho=length(uv);
            float aperture=max(.006,.6*fwidth(rho));
            float halo=exp2(-abs(rho-.667)/(.027+aperture))*(.027/(.027+aperture));
            float pupil=1-smoothstep(.06,.58,rho);
            float shoulder=pow(saturate(d),3);
            float2 glintUV=q-(-.37*eye.xy+float2(-.19,.29));
            float catchLight=exp2(-68*dot(glintUV,glintUV));
            float fres=.042+.958*pow(1-saturate(dot(eye,capN)),5);
            float gate=saturate((eye.z+.18)*2.15);
            float2 sep=float2(q.x*1.9,q.y*2.1);
            float twin=exp2(-53*dot(sep+eye.xy,sep+eye.xy));
            // The knife edge of a stepped low-beam shield sits behind
            // the curved glass. Fade the projected bevel below pixel size.
            float shield=uv.y+.155-.082*smoothstep(-.11,.07,uv.x);
            float blur180=max(.006,.53*fwidth(shield));
            float cut=(1-smoothstep(.009,.029+blur180,abs(shield)))*(.037/(.037+blur180));
            float pass180=smoothstep(-blur180,.023+blur180,shield);
            float arc=exp2(-abs(rho-.81)/(.019+aperture))*(.019/(.019+aperture));
            float inner=1-smoothstep(.22,.47,rho);
            float coat=saturate(.54+.45*r.y);
            c=float3(.004,.012,.029)+env*(.17+.31*shoulder);
            c+=cold*(.074*shoulder+.24*halo+.045*pupil)+catchLight*ice*.71;
            c+=lerp(float3(.102,.049,.27),float3(.036,.34,.46),coat)*(arc+.15*inner);
            // Reflect the cutoff shield underneath the asphere, independently of its coating.
            float bloom=exp2(-12*abs(rho-.54));
            float arcStop=smoothstep(-.12,.23,uv.y+.15*uv.x);
            float3 coating=lerp(float3(.027,.16,.22),float3(.27,.087,.042),saturate(r.x*.5+.5));
            c=lerp(c,c*float3(.55,.65,.76),pupil*.64);
            c+=coating*bloom*(.26+.58*arcStop)+ice*cut*(.16+.24*on.y)*pupil;
            c+=ice*exp2(-86*dot(glintUV+float2(.20,-.12),glintUV+float2(.20,-.12)))*.36;
            c*=.77+.23*pass180;
            c+=ice*on.y*(.153+(.56+.91*pass180)*inner+.29*halo);
            float3 ar=lerp(float3(.71,.33,.97),float3(.24,.94,1),saturate(.14+.83*facing));
            float ring=1-smoothstep(.018,.039+fwidth(d),abs(d-.866));
            c*=gate*(1-.69*fres);
            c+=env*(.12+.76*fres)+ar*(ring*(.078+.32*fres)+.085*twin);
            c+=float3(1,.893,.724)*.16*catchLight*on.y;
        }
        if(k==12)c=.19*env+ice*(.133+.52*on.y+.108*_RoadSet);
        if(k==13)c=.024+.33*env;
        if(k==14 || k==15){
            // Recessed dies feed a continuous guide. The bright centre
            // and dark bridges average back to a strip at oblique angles.
            float phase=q.x*(k==14?1.:1.77);
            float dist=abs(frac(phase)-.5);
            float aa180=fwidth(phase);
            float resolve=1-smoothstep(.095,.55,aa180);
            float cell=1-smoothstep(.035,.32,dist);
            float diffuser=1+resolve*(cell-.355)*.78;
            float3 energy=k==14?ice*(.17+.31*_RoadSet+on.y*.56):gold*(.13+1.24*on.x);
            c=energy*diffuser*(.79+.21*facing)+env*(.138+.22*f);
        }
        return half4(_RoadSet>.5?R167Cracked(c,i.p,7):c,1);
    }
    if(k==1) c=.052+.72*env;
    if(k==2) c=(.06+.72*env)*(.56+.44*d)+ice*.09*on.y;
    if(k==3)
    {
     float edge=smoothstep(.68,.96,d);
     float core=1-smoothstep(.08,.61,d);
     c=float3(.009,.029,.061)+.38*env+ice*(.054*core+.047*edge+on.y*(.09+.60*core));
     c+=float3(.18,.38,.68)*exp2(-36*abs(d-.81));
    }
    if(k==4) c=ice*(.106+.73*on.y)+.19*env;
    if(k==5) c=gold*(.16+1.07*on.x)+.24*env;
    if(k==6) c=.019+.21*env;
    if(k==7) c=float3(1,.83,.54)*(.075+.68*on.y)+.23*env;
    if(_RoadSet>.5 && k==4)c+=ice*.31*(1-on.y);
    return half4(_RoadSet>.5?R167Cracked(c,i.p,7):c,1);
   }
   ENDHLSL
  }
 }
}
