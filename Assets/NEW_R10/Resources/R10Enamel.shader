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
   float4 _R144Sky, _R144Bounce, _R144Source, _R144Edges;
   half4 frag(R10Data i):SV_Target{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    // Two lobes share a smooth geometric normal. The fine clear layer reflects
    // neutral surroundings while the much wider undercoat carries the red dye.
    float3 n=normalize(i.n);
    float3 v=normalize(GetCameraPositionWS()-i.ws);
    float3 ray=reflect(-v,n);
    float nv=saturate(dot(n,v));
    float f=.041+.959*pow(1-nv,5);
    Light sun=GetMainLight();
    float3 l=sun.direction;
    float nl=saturate(dot(n,l));
    float nh=saturate(dot(n,SafeNormalize(l+v)));
    float3 cycle=R10Night();
    float sky=saturate(.49+.51*n.y);
    float3 hemi=lerp(float3(.138,.095,.092),float3(.49,.575,.72),sky);
    float3 street=lerp(float3(.11,.081,.061),float3(.51,.593,.671),smoothstep(-.21,.63,n.y));
    float3 fill=.63*hemi+.26*street;
    float3 dx=ddx(n),dy=ddy(n);
    float variance=min(.004,(dot(dx,dx)+dot(dy,dy))*.35);
    float lod=saturate(variance*420);
    float3 clear=R10Env(ray,1.17+1.31*lod+.37*(1-nv));
    float3 scatter=R10Env(ray,3.95+.55*lod);
    float lum=dot(clear,float3(.22,.69,.09));
    clear=lerp(lum.xxx,clear,.39);
    // Band limit metallic flake size in object space at oblique angles.
    float3 pos=i.local*640;
    float coverage=1-smoothstep(.35,1.22,length(fwidth(pos)));
    float3 cell=frac(floor(pos)*float3(.1031,.11369,.13787));
    cell+=dot(cell,cell.yzx+19.19);
    float grain=(frac((cell.x+cell.y)*cell.z)-.5)*coverage;
    float3 dye=lerp(float3(.506,.0039,.0028),float3(.625,.0061,.0039),smoothstep(.04,.85,nl));
    float3 diffuse=dye*(fill+.74*nl*min(sun.color,1.6))*cycle;
    float metallic=.012+.084*pow(nh,31)*nl;
    float3 base=diffuse+float3(.95,.095,.033)*(metallic*cycle+scatter*.051)*(1+.137*grain);
    float alpha2= .00164+variance;
    float den=(1-nh*nh)+nh*nh*alpha2;
    float distribution=alpha2/(3.14159*den*den);
    float glint=distribution*.0038*nl/max(.16,nv+.18);
    float3 top=clear*(.76+.39*smoothstep(.11,.92,lum));
    float3 radiance=(base*(1-f)+top*f)+sun.color*cycle*(glint/(1+glint*.72));
    float ground=.55+.45*smoothstep(.06,.53,i.local.y);
    float returnAO=1-.82*smoothstep(.07,1,i.uv.x);
    radiance*=ground*returnAO;
    // Tie the paint visible beyond the lower glass and the mirror shells to
    // the same shelter as the cockpit. Keep the panorama's existing night hue.
    float cover=_R144Sky.w*_R144Edges.w;
    radiance*=lerp(1.0.xxx,float3(.16,.22,.29),cover);
    radiance+=_R144Bounce.rgb*(dye*.24+f*.061)*(_R144Source.w*ground*returnAO);
    return half4(radiance/(1+.21*radiance),1);
   }
   ENDHLSL
  }
  UsePass "Universal Render Pipeline/Lit/DepthOnly"
 }
}
