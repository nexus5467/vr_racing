Shader "VRRacing/NEW_R147/HarbourGallery"
{
 SubShader{
  Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" "DisableBatching"="True"}
  Pass{
   Cull Off ZWrite On
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_instancing
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   struct SurfaceIn {
    float4 pos:POSITION;float3 normal:NORMAL;float2 uv:TEXCOORD0;
    UNITY_VERTEX_INPUT_INSTANCE_ID
   };
   struct Surface {
    float4 clip:SV_POSITION;float3 p:TEXCOORD0;float3 n:TEXCOORD1;float k:TEXCOORD2;
    UNITY_VERTEX_OUTPUT_STEREO
   };
   Surface vert(SurfaceIn v){
    Surface o;UNITY_SETUP_INSTANCE_ID(v);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.clip=TransformObjectToHClip(v.pos.xyz);o.p=v.pos.xyz;
    o.n=v.normal;o.k=v.uv.x;
    return o;
   }
   float hash(float2 p){
    float3 q=frac(p.xyx*float3(.1031,.103,.0973));
    q+=dot(q,q.yzx+33.33);
    return frac((q.x+q.y)*q.z);
   }
   float noise(float2 p){
    float2 cell=floor(p),u=frac(p);u=u*u*(3-2*u);
    return lerp(lerp(hash(cell),hash(cell+float2(1,0)),u.x),
                lerp(hash(cell+float2(0,1)),hash(cell+1),u.x),u.y);
   }
   float boxDistance(float2 uv,float2 extent,float corner){
    float2 q=abs(uv)-extent+corner;
    return length(max(q,0))+min(0,max(q.x,q.y))-corner;
   }
   float band(float d,float width,float aa){
    return 1-smoothstep(max(0,width-aa),width+aa,abs(d));
   }
   float2 bay(float2 p){
    float s=p.x>=0?1:-1;
    p.y-=clamp(floor(p.y/6+.5),0,5)*6;
    p.x-=s*5.2;
    return float2(.92718*p.x+.37461*s*p.y,.92718*p.y-.37461*s*p.x);
   }
   float3 sky(float3 ray){
    float h=saturate(ray.y);
    float3 horizon=lerp(float3(.095,.175,.342),float3(.255,.136,.17),
                           saturate(.55+.5*ray.z-.44*ray.x));
    float3 c=lerp(float3(.009,.026,.083),horizon,exp2(-9*h));
    c=lerp(c,float3(.002,.006,.028),smoothstep(.19,.85,h));
    float3 moon=normalize(float3(-.87,.348,.42));
    float delta=length(ray-moon);
    c+=float3(.28,.61,1)*(.53*exp2(-18*delta)+.12*exp2(-6*delta));
    c+=float3(.73,.84,1)*(1-smoothstep(.026,.027,delta));
    float2 uv=ray.xz/(.57+h)*172;
    float twinkle=hash(floor(uv));
    float blur=length(fwidth(uv));
    float stars=smoothstep(.985,.999,twinkle)*(1-smoothstep(.015,.145+blur,length(frac(uv)-.5)));
    c+=float3(.44,.63,.79)*stars*smoothstep(.145,.412,h)*(1-smoothstep(.37,1.12,blur));
    return c;
   }
   float3 stone(float3 p,float3 view){
    float2 q=p.xz;
    float2 coord=bay(q);
    float ax=abs(p.x);
    float edge=boxDistance(coord,float2(2.84,1.498),.685);
    float2 deriv=max(fwidth(q),.00025);
    float focus=saturate(1-5*max(deriv.x,deriv.y));
    float aa=clamp(fwidth(edge)*.63,.0005,.049);
    float inlay=1-smoothstep(-.006,.006,edge);
    float grain=lerp(.5,hash(floor(q*268)),1-smoothstep(.001,.009,max(deriv.x,deriv.y)));
    float slab=hash(floor(q/float2(1.214,1.50)));
    float3 iron=float3(.092,.113,.147)*(.925+.087*slab+.097*grain);
    float2 seams=abs(frac(q/float2(1.214,1.50)+.5)-.5)*float2(1.214,1.50);
    float grout=max(band(seams.x,.0028,.66*deriv.x),band(seams.y,.0028,.66*deriv.y));
    iron*=1-.53*grout*focus;
    float3 floorTone=lerp(iron,float3(.187,.203,.223)*(.96+.08*grain),inlay);
    floorTone*=.74+.29*saturate((3.-abs(coord.y))*.55);
    float3 brass=float3(.53,.287,.115);
    floorTone=lerp(floorTone,brass,band(edge,.017,aa));
    floorTone=lerp(floorTone,float3(.72,.86,1),.61*band(edge+.057,.008,aa)*focus);
    // The light pools and their reflections are computed in the same frame as the softboxes.
    float3 ray=reflect(-view,float3(0,1,0));
    float2 ceiling=q+ray.xz*min(85,4.83/max(.04,ray.y));
    float2 footprint=bay(ceiling);
    float tube=abs(boxDistance(footprint,float2(2.566,1.18),.618));
    float blur=.117+.29*(1-view.y)+.56*length(deriv);
    float reflected=exp2(-tube/blur);
    float2 soffit=q+ray.xz*min(88,6.64/max(.04,ray.y));
    float ribs=abs(frac(soffit.y/6)-.5);
    float linearLight=exp2(-abs(abs(soffit.x)-2.5)*3.43);
    float crossLight=exp2(-ribs*21)*step(abs(soffit.x),9)*step(abs(soffit.y-14.),23.);
    float warmth=exp2(-abs(ax-9.75)*2.34);
    floorTone+=float3(.097,.147,.22)*reflected*(.7-.48*inlay);
    floorTone+=float3(.18,.134,.081)*(linearLight*.57+crossLight*.38+warmth*.84);
    // Woven centre runner with twin selvedges and a low-contrast chevron weave.
    float central=1-smoothstep(1.31,1.318,ax);
    float thread=frac((p.z+ax*.16)*103);
    float fibre=(thread-.5)*saturate(1-125*deriv.y);
    float3 rug=lerp(float3(.012,.025,.037),float3(.018,.042,.053),.27+.49*grain+.24*fibre);
    rug+=float3(.016,.025,.033)*exp2(-abs(central*ax)*1.9);
    rug+=float3(.022,.044,.05)*reflected;
    rug+=float3(.027,.023,.017)*crossLight;
    floorTone=lerp(floorTone,rug,central);
    float feather=clamp(.58*deriv.x,.0007,.044);
    floorTone=lerp(floorTone,brass,band(ax-1.252,.009,feather));
    floorTone=lerp(floorTone,float3(.63,.83,.89),.78*band(ax-1.335,.015,feather));
    float marker=band(ax-1.449,.038,feather)*band(abs(coord.y),.317,aa);
    floorTone=lerp(floorTone,float3(.19,.61,.68),marker*.66);
    // Soft contact under each vehicle. No decal or coplanar overlay.
    float shadow=boxDistance(coord,float2(1.914,.803),.39);
    float occlusion=.79*(1-smoothstep(-.31,.45,shadow));
    float wheels=length((abs(coord)-float2(1.32,.805))*float2(.86,1.27));
    float contact=1-smoothstep(.038,.282,wheels);
    return floorTone*(1-occlusion)*(1-contact*.81)*(1-.38*smoothstep(9.28,10.18,ax));
   }
   float3 harbour(float3 p,float3 n,float tone){
    tone=floor(tone*64+.5)/64;
    float2 uv=float2(abs(n.x)>.55?p.z:p.x,p.y)*float2(.65,.346)+tone*51;
    float2 unitCell=abs(frac(uv)-.5);
    float2 edge=fwidth(uv)*.5;
    float2 glass=1-smoothstep(float2(.343,.271)-edge,float2(.369,.321)+edge,unitCell);
    float window=glass.x*glass.y*(1-saturate(abs(n.y)));
    float lit=hash(floor(uv));
    float floorSelect=hash(float2(floor(uv.y),tone*181));
    float bright=smoothstep(.57,.72,lit+floorSelect*.157)*lerp(.17,1,floorSelect);
    float3 cast=lerp(float3(.105,.343,.599),float3(.969,.491,.152),smoothstep(.52,.62,lit+.18*tone-.31));
    float3 base=lerp(float3(.007,.016,.043),float3(.023,.052,.088),tone);
    return base+cast*window*bright*(.46+.38*lit);
   }
   float3 display(float3 p){
    float2 uv=p.xy/float2(5.99,2.232)-float2(0,1.139);
    float3 base=lerp(float3(.005,.014,.021),float3(.017,.081,.104),saturate(.84-.45*uv.y+.19*uv.x));
    float glow=exp2(-abs(uv.y-.08)*5.4);
    base+=float3(.017,.049,.051)*glow;
    float ribbon=uv.y+.55-.28*uv.x*uv.x-.12*sin(uv.x*4.26+.4);
    float w=saturate((ribbon+.21)*3.7);
    float contour=abs(frac((ribbon+.16)*41+uv.x*uv.x*7)-.5);
    float trace=1-smoothstep(.037,.145,contour);
    base+=lerp(float3(.024,.26,.285),float3(.25,.155,.055),w)*
          (trace*.79+.13)*exp2(-abs(ribbon)*10);
    base+=float3(.043,.394,.421)*exp2(-abs(ribbon+.047)*130);
    return base;
   }
   half4 frag(Surface i):SV_Target{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    float3 eye=TransformWorldToObject(GetCameraPositionWS());
    float3 p=i.p;
    float3 v=SafeNormalize(eye-p);
    float3 n=normalize(i.n);
    float t=frac(i.k);
    int k=(int)floor(i.k+.005);
    [branch] if(k==0)return half4(stone(p,v),1);
    [branch] if(k==10)return half4(sky(-v),1);
    [branch] if(k==11)return half4(harbour(p,n,t),1);
    [branch] if(k==15)return half4(display(p),1);
    [branch] if(k==16){
        float2 uv=p.xz*float2(.313,2.094);
        float waves=noise(uv+_Time.y*.113);
        float shimmer=hash(floor(uv*.44+waves));
        float stars=pow(max(.0001,shimmer),6)*waves;
        return half4(float3(.004,.019,.043)+float3(.026,.124,.188)*stars,1);
    }
    if(k==7)return half4(1.,.925,.834,1);
    if(k==8)return half4(1.,.61,.265,1);
    if(k==9)return half4(.062,.82,.93,1);
    if(k==13)return half4(.925,.038,.008,1);
    if(k==21)return half4(.31,.72,1.,1);
    if(k==23)return half4(.38,.47,.62,1);
    float edge=1-saturate(abs(dot(n,v)));
    float up=saturate(n.y*.5+.5);
    float3 base=float3(.018,.025,.041);
    if(k==2)base=float3(.35,.37,.38);
    if(k==3)base=float3(.111,.136,.145);
    if(k==4)base=float3(.414,.218,.097);
    if(k==5)base=float3(.187,.090,.044)*(.59+.65*t);
    if(k==6)base=float3(.024,.055,.079);
    if(k==12)base=float3(.066,.109,.161);
    if(k==14)base=lerp(float3(.013,.047,.041),float3(.074,.245,.161),t);
    if(k==18)base=float3(.138,.152,.163);
    if(k==19)base=float3(.125,.172,.209);
    float3 c=base*(.56+.33*up+.29*abs(n.z));
    c+=float3(.041,.075,.115)*edge*edge*(.21+.79*up);
    if(k==3||k==4||k==6){
        float3 ray=reflect(-v,n);
        float strip=exp2(-abs(ray.y-.35)*11.2);
        c+=lerp(float3(.1,.163,.219),float3(.204,.134,.063),step(3.8,k))*strip;
    }
    return half4(c,1);
   }
   ENDHLSL
  }
 }
}
