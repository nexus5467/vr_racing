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
   #pragma vertex R10Vert
   #pragma fragment frag
   #pragma multi_compile_instancing
   #include "../Shaders/Light.hlsl"
   CBUFFER_START(UnityPerMaterial)
    float _RoadSet;
   CBUFFER_END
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
    half3 base=half3(.014,.018,.023);
    half reflectivity=.037;
    if(id==0){
        float pleat=.5+.5*cos(p.x*1310);
        return half4(half3(.005,.007,.010)*ambient*(1+fade*pleat),1);
    }
    if(id==1){base=half3(.029,.036,.044);reflectivity=.085;}
    if(id==2){base=half3(.117,.137,.152);reflectivity=.215;}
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
