Shader "VRRacing/R155/812 aerodynamics"
{
 Properties { [HideInInspector] _RoadSet("Track",Float)=0 }
 SubShader
 {
  Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
  Pass
  {
   Cull Off ZWrite On
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex R167Cover
   #pragma fragment frag
   #pragma multi_compile_instancing
   #include "../Shaders/Light.hlsl"
   #include "../Shaders/R167Panel.hlsl"
   CBUFFER_START(UnityPerMaterial)
    float _RoadSet;
   CBUFFER_END
   R10Data R167Cover(R10Vertex i){
    R10Data o=R10Vert(i);
    R167Bend(o.ws,o.n,7);
    o.clip=TransformWorldToHClip(o.ws);
    return o;
   }
   float4 _R148Bays[12];

   half4 frag(R10Data i) : SV_Target
   {
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    float3 v=SafeNormalize(GetCameraPositionWS()-i.ws);
    float3 n=SafeNormalize(i.n);
    float3 ray=reflect(-v,n);
    half grazing=1-saturate(abs(dot(n,v)));
    int id=(int)round(i.uv.x);
    // Evaluate footprint before any surface branch. Fine twill, radiator
    // pleats and reflector facets fade out before they can shimmer in VR.
    float3 p=i.local;
    float3 width=fwidth(p);
    half fade=saturate(1-120*max(width.x,max(width.y,width.z)));
    half3 ambient,light,env;
    half nl;
    if(_RoadSet>.5){
        Light sun=GetMainLight();
        ambient=R10Night();
        nl=saturate(dot(n,sun.direction));
        light=min(sun.color,half3(1.4,1.4,1.4))*ambient;
        env=R10Env(ray,1.95);
    }else{
        half bay=saturate(_R148Bays[0].w);
        half3 key=SafeNormalize(_R148Bays[0].xyz+float3(2.08,4.8,-1.64)-i.ws);
        nl=saturate(dot(key,n));
        ambient=half3(.87,.93,1)*(.67+.39*bay);
        light=half3(1,.915,.81)*(.64+.75*bay);
        float2 h=TransformWorldToObjectDir(ray,false).xz/max(ray.y,.095);
        float2 uv=abs(p.xz+h*(4.825-i.ws.y))-float2(.56,1.95);
        float sd=length(max(uv,0))+min(0,max(uv.x,uv.y))-.62;
        half tube=exp2(-5.2*abs(sd))*smoothstep(.05,.35,ray.y);
        env=half3(.14,.179,.236)*(.75+.44*ray.y)+half3(1,.92,.8)*tube*(.81+bay);
    }

    // R156: separate rolled stainless shell, heat-affected joint, satin
    // return, perforated diffuser sleeve and a recessed, unlit soot trap.
    // Finned exchanger and the valleys in the folded aluminium core.
    [branch] if(id==13||id==14){
        half fan=1-smoothstep(.112,.181,length((p.xy-float2(.026,.36))*float2(1,.81)));
        half slots=.89+.11*fade*cos(1410*p.x+52*p.y);
        half direct=max(.12,.29+nl*.38-.13*fan);
        return half4((id==13?half3(.072,.088,.095):half3(.014,.019,.027))*ambient*slots*direct,1);
    }
    [branch] if(id>=7){
        if(id==12)return half4(half3(.0017,.0016,.00165)*ambient,1);
        float side=sign(p.x+.009);
        float center=abs(p.x+.009)>.631?.687:.575;
        float3 tube=p-float3(center*side-.009,.382,-2.277+(center-.575)*.448+.007*side);
        float z=dot(tube,float3(-.18*side,0,.984));
        half band=exp2(-24*abs(ray.y-.33))+.42*exp2(-37*abs(ray.y+.24));
        half3 steel=half3(.182,.188,.19);
        half3 wrap=half3(.085,.102,.13)*(.8+.6*ray.y)+.65*env;
        half brush=1+.135*fade*cos(z*3370);
        half3 tint=half3(1,.962,.914);
        if(id==11){
            half depth=saturate((i.uv.x-11)*2.5);
            // Staggered sleeves, analytically filtered by the projected
            // size of the steel. No cutout or second draw for perforations.
            float bend=center<.6?.235*side*max(0,z-.018):0;
            float around=atan2(tube.y,tube.x*.984+tube.z*.18*side-bend)*6.36619772;
            float row=z*154;
            float2 cell=frac(float2(around+.5*fmod(floor(row),2),row))-.5;
            half holes=1-smoothstep(.205,.325,length(cell));
            half cover=(1-smoothstep(.002,.005,max(width.x,width.y)))*
                        smoothstep(.01,.016,z)*(1-smoothstep(.061,.070,z));
            half soot=1-depth;
            half3 sleeve=(steel*ambient*(.45+.26*nl)+wrap*.14)*soot*soot;
            sleeve*=lerp(1,.115,cover*holes);
            return half4(sleeve+.0016*ambient,1);
        }
        if(id==7)tint=lerp(half3(.78,.81,.91),half3(.58,.411,.282),smoothstep(.027,.08,z));
        if(id==8)tint=half3(.43,.32,.225);
        half gloss=id==9?.83:id==10?.18:id==7?.46:.27;
        half3 metal=(steel*(ambient*(.35+.28*n.y)+.59*nl*light)+
                      (wrap+band*ambient*.77)*gloss)*tint*brush;
        metal*=id==10?.41:id==7?.76:1;
        return half4(metal/(1+.58*metal),1);
    }
    half3 base=half3(.014,.018,.023);
    half reflectivity=.037;
    if(id==0){
        float pleat=.5+.5*cos(p.x*1310);
        return half4(half3(.005,.007,.010)*ambient*(1+fade*pleat),1);
    }
    if(id==1){base=half3(.029,.036,.044);reflectivity=.085;}
    if(id==2){
        // Satin nickel, long brushed highlights stopped by the rounded shoulders.
        half edgeRoll=saturate(.18+abs(n.y)*.84);
        half brush=.97+.03*fade*cos(1580*p.y+26*p.x);
        base=half3(.121,.133,.147)*brush*(.79+.35*edgeRoll);
        reflectivity=.151+.23*edgeRoll;
    }
    if(id==3){
        float2 t=float2(p.x+p.y+p.z,p.x-p.y-p.z)*795;
        half weave=cos(t.x)*cos(t.y);
        base=half3(.021,.026,.034)*(1+.42*fade*weave);
        reflectivity=.078;
    }
    if(id==4 || id==5){
        float depth=saturate((abs(p.x)-.665)*3.8);
        half fibre=frac(52.982*frac(dot(floor(p*640),float3(.06711,.00583,.0197))))-.5;
        half level=(id==4?.020:.046)*(.205+.795*depth)*(.625+.35*nl+fade*.43*fibre);
        return half4(half3(.8,.91,1)*ambient*level+env*(id==4?.003:.014)*depth,1);
    }
    if(id==6){
        half facet=cos(p.x*1010)*cos(p.y*1110);
        base=half3(.305,.006,.003)*(1+fade*facet*.47);
        reflectivity=.056;
    }
    half3 lit=base*((.63+.24*n.y)*ambient+nl*.86*light);
    half rim=grazing*grazing*grazing;
    lit+=env*(reflectivity*(1+rim*.81));
    return half4(lit/(1+.38*lit),1);
   }
   ENDHLSL
  }
 }
}
