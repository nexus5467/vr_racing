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
   #include "../Shaders/R14Surface.hlsl"
   TEXTURE2D(_R12Grain);SAMPLER(sampler_R12Grain);
   CBUFFER_START(UnityPerMaterial)
   float _MaterialKind;
   float4x4 _BodyLocal;
   CBUFFER_END
   float _R148Unlit;
   half4 frag(R10Data i):SV_Target{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    float3 q=mul(_BodyLocal,float4(i.ws,1)).xyz;
    float3 n=normalize(i.n),v=normalize(GetCameraPositionWS()-i.ws);
    float nv=saturate(abs(dot(n,v))),fr=pow(1-nv,3);
    float3 field=_MaterialKind>1.5&&_MaterialKind<2.5?R10Night():R144Trim();
    if(_MaterialKind>2.5){
       // The R06 fittings and upholstery are authored in local millimetres.
       bool metal=_MaterialKind==5, button=_MaterialKind==6, suede=_MaterialKind==4;
       float3 p=i.local*.001;
       float2 uv=p.xy+float2(.64,-.90)*p.z;
       float4 g=SAMPLE_TEXTURE2D(_R12Grain,sampler_R12Grain,uv*4.9)-.5;
       R14Detail skin=R14Read(p,n,metal?1:button?2:0,suede?.36:1);
       float3 normal=normalize(skin.normal+(g.r*float3(.29,.11,-.32)+float3(-.13,.2,.05)*g.a)*(metal?.03:.14));
       float facing=saturate(abs(dot(normal,v)));
       float3 ray=reflect(-v,normal);
       float grazing=pow(1-facing,3);
       float3 env=R10Env(ray,(metal?2.52:suede?5.1:4.15)+skin.rough*.55);
       float key=saturate(dot(normal,GetMainLight().direction));
       float3 light=field*(.49+.29*normal.y+.31*key);
       float3 base=button?float3(.013,.016,.020):suede?float3(.045,.039,.038):float3(.027,.024,.023);
       base*=1+g.r*.37+skin.grain*.64;
       if(suede)base*=1+.21*g.a+.092*R14Weave(uv);
       float3 c=base*light+env*(button?.009:suede?.006:.013)*(1+1.57*grazing)*(1-.49*skin.rough);
       // The switch rim and suede bolster have different broad returns.
       // Their fibres remain locked to the existing object-space atlas.
       if(suede) c+=field*float3(.018,.017,.016)*grazing*(.71+.35*g.a)*(.47+.53*key);
       if(button) c+=field*float3(.008,.009,.011)*grazing*(.63+.37*key);
       c=R14Soft(c,normal,v,suede?1:.22,field);
       if(metal){
          // NEW R14.53. Retain a small, soft return on the machined
          // bevels. Filter across the reflection footprint in either eye.
          float dir193=ray.y-.27+g.g*.164;
          float footprint193=min(.36,fwidth(dir193));
          float filter193=rcp(1.+5.5*footprint193);
          float brush=exp2(-abs(dir193)*11*filter193)*filter193;
          c=light*float3(.17,.181,.195)+env*(.19+.24*grazing)+field*(.105*brush);
          c*=1+.24*g.g+.29*skin.grain;
          c+=env*(.043*brush)*saturate(.38+.62*grazing);
       }
       return half4(c*R13Cabin(i.ws,normal,v,0),1);
    }
    if(_MaterialKind>1.5){
       float3 refl=R10Env(reflect(-v,n),4.1);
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
    R14Detail detail=R14Read(q,n,0,1);
    n=detail.normal;
    nv=saturate(abs(dot(n,v)));fr=pow(1-nv,3);
    float3 refl=R10Env(reflect(-v,n),4.46+.95*detail.rough);
    // NEW R14.51. Continue the 812's existing curved top-pad groove.
    // Filter the thread pitch and groove separately in both eyes.
    float across191=max(.00028,fwidth(seam));
    float along191=max(.00028,fwidth(q.x));
    float groove=smoothstep(-.174,-.168,seam)*(1-smoothstep(-.157,-.151,seam))*(1-pillar)*height;
    float3 leather=lerp(float3(.016,.016,.018),float3(.03,.029,.030),height);
    leather=lerp(leather,float3(.053,.051,.049),pillar*.57);
    leather*=(.91+.12*roll)*(1-.17*groove)*(1+.31*grain+.73*detail.grain);
    float direction=saturate(.47+.44*n.y+.1*dot(n,GetMainLight().direction));
    float rollHighlight=pow(saturate(n.y*.52+dot(n,v)*.53),5);
    leather+=float3(.012,.011,.010)*rollHighlight*(1+.13*grain-.48*detail.rough);
    float3 coat=leather*(.22+.78*field)*(.82+.18*direction);
    coat+=refl*(.009+.016*fr)*(1+.28*grain-.34*detail.rough);
    if(_MaterialKind>.5){
      // The lip catches diffuse daylight. Thread is dyed, not emissive.
      float pad191=height*(1-pillar)*smoothstep(.28,.76,n.y);
      float fold191=seam+.152;
      float lip191=saturate(.5+(.0017-abs(fold191))/across191)*saturate(.0034/across191);
      float thread191=saturate(.5+(.00067-abs(fold191-.0061))/across191)*saturate(.00134/across191);
      float pitch191=abs(frac((q.x+.033*q.x*q.x*q.x)*158)-.5);
      float gaps191=lerp(.65,1-smoothstep(.23,.42,pitch191),1-smoothstep(.0012,.0031,along191));
      float3 soft191=field*(.38+.42*direction);
      coat*=1-pad191*(.12+.14*groove);
      coat+=soft191*pad191*(float3(.012,.011,.010)*lip191+
             float3(.138,.032,.018)*thread191*gaps191);
    }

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
      baseTrim=baseTrim*field*intensity+refl*(.014+.044*fr);
      float dash=1-smoothstep(.955,1.012,q.y);
      float leatherZone=smoothstep(.817,.88,q.y)*smoothstep(-.38,-.28,q.z)
       *(1-smoothstep(.47,.56,q.z))*max(dash,pillar);
      coat=lerp(baseTrim,coat,leatherZone);
    }
    float upper=smoothstep(.73,.91,q.y);
    coat*=1-.13*upper*(1-pillar);
    coat=R14Soft(coat,n,v,pillar,field);
    // NEW R14.52. The binnacle shadows the panel under its lip. Carry
    // this contact into the same occlusion term as the baked trim field.
    // The reflected upper pad stays in body space with the aperture.
    float2 pod192=(q.xz-float2(-.38,.055))*float2(4.42,5.32);
    float cowl192=saturate(1.21-dot(pod192,pod192));
    float lip192=1-smoothstep(.836,.972,q.y);
    float joint192=(1-smoothstep(.002,.018,abs(seam+.166)))*(1-pillar)*height;
    float contact192=saturate(.51*cowl192*lip192+.25*joint192);
    float3 indirect=R13Cabin(i.ws,n,v,contact192);
    float localAO=1-smoothstep(.72,.88,abs(q.x));
    // A soft light return on the top of the stitched bolster. Existing
    // sky, upholstery and incident fields provide the entire light budget.
    float3 dir192=mul((float3x3)_BodyLocal,reflect(-v,n));
    float pore192=saturate(.61+.37*dir192.y+.21*dir192.z-.32*detail.rough);
    float lipLight192=height*roll*(1-.72*pillar)*(1-.82*cowl192)*pore192;
    float3 fill192=.17*field+.83*saturate(_R144Sky.rgb);
    // NEW R14.53. The dash top occludes the windscreen return under
    // the curved binnacle. The same sampled sky softens over the seam.
    float fall193=saturate(.71+.36*dir192.z-.48*cowl192);
    float exposure193=saturate(.54+.46*dir192.y-joint192*.50);
    float3 pad193=lerp(fill192,refl,.35*exposure193);
    coat+=pad193*lipLight192*(.0039+.0086*fr)*fall193;
    coat*=lerp(1,indirect,localAO);
    float2 dial=(q.xy-float2(-.38,.87))*float2(5.3,7.8);
    coat+=float3(.041,.009,.002)*exp2(-dot(dial,dial))*exp2(-7*abs(q.z-.15))*(.25+_R13Glow.x)*(1-_R148Unlit);
    return half4(coat,1);
   }
   ENDHLSL
  }
 }
}
