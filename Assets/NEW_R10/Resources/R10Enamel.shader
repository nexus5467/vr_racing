Shader "VRRacing/NewR10/Enamel" {
 SubShader{
  Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
  Pass{
   Cull Back ZWrite On
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex R10Vert
   #pragma fragment frag
   #pragma multi_compile_instancing
   #include "../Shaders/Light.hlsl"
   half4 frag(R10Data i):SV_Target{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    float3 n=normalize(i.n);
    float3 eye=normalize(GetCameraPositionWS()-i.ws);
    float nv=saturate(dot(n,eye));
    float3 ray=reflect(-eye,n);
    float fresnel=.039+.961*pow(1-nv,5);
    Light sun=GetMainLight();
    float3 l=sun.direction;
    float nl=saturate(dot(n,l));
    float3 shift=R10Night();
    // Deep pigment below a transparent dielectric coat. Keep panel curvature visible in broad light.
    float sky=.5+.5*n.y;
    float occlusion=smoothstep(.035,.57,i.local.y);
    float3 irr=lerp(float3(.18,.135,.122),float3(.52,.56,.66),sky);
    float3 pigment=float3(.592,.0057,.0034);
    float3 colour=pigment*(irr*.69+nl*.665*min(sun.color,float3(1.45,1.4,1.39)))*shift;
    float3 flake=normalize(l+eye);
    float nh=saturate(dot(n,flake));
    float glimmer=pow(nh,30)*nl;
    colour+=float3(.047,.005,.002)*glimmer*shift;
    float arch=1.0-smoothstep(.39,.58,length(i.local.yz-float2(.32,1.357)));
    // Variance filtering suppresses subpixel normal changes at panel edges.
    float3 dx=ddx(n),dy=ddy(n);
    float footprint=saturate((dot(dx,dx)+dot(dy,dy))*64);
    float3 env=R10Env(ray,.97+.21*(1-nv)+.61*arch+1.12*footprint);
    float envLuma=dot(env,float3(.22,.68,.10));
    env=lerp(envLuma.xxx,env,.36)*float3(1,.964,.916);
    float reflectance=fresnel*(.72+.24*sky)*(.96-.24*arch);
    float3 reflection=env*(.92+.32*smoothstep(.28,.84,max(env.r,max(env.g,env.b))));
    float roughness=lerp(.19,.31,footprint);
    float a2=roughness*roughness; a2*=a2;
    float d=nh*nh*(a2-1)+1;
    float shine=nl*(a2/(3.14159*d*d))*.0105;
    float3 coated=colour*(1-fresnel*.70)+reflection*reflectance;
    coated+=shift*sun.color*(.54*shine/(.69+shine));
    coated*=.56+.44*occlusion;
    return half4(coated/(1+.27*coated),1);
   }
   ENDHLSL
  }
  UsePass "Universal Render Pipeline/Lit/DepthOnly"
 }
}
