Shader "VRRacing/R13/Windscreen"
{
 Properties{_Layout("Width, length, id, driver",Vector)=(1.4,.8,1,1)}
 SubShader{
  Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Transparent+13" "RenderType"="Transparent" "DisableBatching"="True"}
  Pass{
   Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex paneVert
   #pragma fragment frag
   #pragma multi_compile_instancing
   #include "../Shaders/Light.hlsl"
   CBUFFER_START(UnityPerMaterial)
    float4 _Layout;
   CBUFFER_END
   #include "../Shaders/R170Glass.hlsl"
   float4 _R144Sky, _R144Bounce;
   struct PaneIn {
    float4 p:POSITION;float3 n:NORMAL;float2 uv:TEXCOORD0;float2 trim:TEXCOORD1;
    UNITY_VERTEX_INPUT_INSTANCE_ID
   };
   struct PaneOut {
    float4 clip:SV_POSITION;float3 ws:TEXCOORD0;float3 n:TEXCOORD1;
    float4 pane:TEXCOORD2;float3 body:TEXCOORD3; nointerpolation float4 blades:TEXCOORD4;
    UNITY_VERTEX_OUTPUT_STEREO
   };
   PaneOut paneVert(PaneIn v){
    PaneOut o;UNITY_SETUP_INSTANCE_ID(v);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.ws=TransformObjectToWorld(v.p.xyz);o.clip=TransformWorldToHClip(o.ws);
    o.body=v.p.xyz;
    // Motor position is shared by the whole pane. Only the optical
    // refraction and blade coverage vary per fragment or eye.
    float swing=1-abs(_R170Wipe.x*2-1);
    float slow=min(swing,1-swing);
    float rotation=swing<.5?2*slow*slow:1-2*slow*slow;
    float rise=.08+.05*step(1.04,_Layout.y);
    float2 angle=_Layout.z==19?float2(.118,.118)+1.20*rotation:
      float2(.086,.096)+(float2(1.49,1.27)+rise)*rotation;
    float2 sn,cs;sincos(angle,sn,cs);
    o.blades=float4(-cs.x,sn.x,-cs.y,sn.y);
    o.n=TransformObjectToWorldNormal(v.n);o.pane=float4(v.uv,v.trim);
    return o;
   }
   half4 frag(PaneOut i):SV_Target{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    float2 p=i.pane.xy;
    bool door=abs(i.pane.w)>.5;
    bool bike=_Layout.z==18;
    bool economy=_R10Capture.w>.1;
    float2 fraction=p/_Layout.xy;
    float3 n=normalize(i.n),v=normalize(GetCameraPositionWS()-i.ws);
    float facing=saturate(abs(dot(n,v)));
    float path=rsqrt(.567+.433*facing*facing);
    float f=.042+.958*Pow4(1-facing)*(1-facing);
    float pair=2*f/(1+f);
    // Distance is measured from the source aperture, even on the tapered door panes.
    float dist=(_Layout.z==18||_Layout.z==19||_Layout.z==2||_Layout.z==5||_Layout.z==8||_Layout.z==11||_Layout.z==14||_Layout.z==16)?.25:i.pane.z;
    float aa=clamp(fwidth(dist)*.67,.00035,.0035);
    float sealWidth=door?.0031:.0046;
    float seal=1-smoothstep(sealWidth-aa,sealWidth+aa,dist);
    float polish=1-smoothstep(.0006,.0014+aa,abs(dist-sealWidth-.0013));
    float border=1-smoothstep(.006,.075,dist);
    float top=door?smoothstep(.86,1,p.y):smoothstep(.80,.998,fraction.y);
    float outer=door?border:smoothstep(.345,.495,abs(fraction.x));
    float3 ray=reflect(-v,n);
    float3 sky=_R144Sky.rgb;
    float light=saturate(_R144Bounce.w)*(1-saturate(_R144Sky.w));
    float spread=min(1.6,19*length(fwidth(ray)));
    // NEW R14.42. The bonded edge resolves a thin, clearer sky return.
    // Fade the band by its true aperture footprint. Reuse the existing route lookup
    // and leave the centre of the windscreen and the economy path unchanged.
    float reveal182=(economy?0:1)*border*(1-seal);
    float3 reflected=R10Env(ray,(door?1.19:2.36)+spread-reveal182*(door?.26:.71));
    // Captures already contain dusk and the submarine tunnel. Do not
    // tint them twice. Limit contrast on the front viewing axis.
    float mask=door?1:saturate(.12+.69*outer+.48*top+.34*border);
    reflected=reflected*lerp(.31,.94,light)*(.41+.59*mask)+_R144Bounce.rgb*.54;
    float lamina=1-smoothstep(.0005,.0016+aa,abs(dist-sealWidth-.0032));
    reflected+=float3(.028,.155,.136)*lamina*light;
    // Faint aqua edge on the laminated sheet. Use the current environment only.
    // Bright reflections remain on the side and blue sun strip. In a
    // driver's sight line attenuate the outside probe (it contains no cabin).
    float fres=door?.31*pair:.005+mask*.123*pair;
    fres+=.041*top+.026*outer+.02*border;
    float edge182=(.024+.073*pair)*reveal182;
    fres+=edge182*(.58+.42*lamina);
    float tint=(bike?.23:door?.032:.01)*path+.052*top+.039*border;
    // A restrained interior return above the lower edge, fading before the road.
    float low=door?0:1-smoothstep(.022,.15,fraction.y);
    tint+=low*.031*light;
    // The glass tint multiplies only the transmitted component.
    tint*=1-fres;
    float alpha=tint+fres;
    float3 glassTint=lerp(float3(.052,.119,.134),float3(.011,.042,.065),top);
    float3 col=(glassTint*(sky*(.24+.48*light)+.21)*tint+reflected*fres)/max(alpha,.001);
    // Ceramic dot fade follows the actual outer boundary. Fade to mean coverage when minified.
    float2 lattice=p*167;
    float blur=max(fwidth(lattice.x),fwidth(lattice.y));
    if(!economy&&!door){
        float r=.348*(1-smoothstep(.005,.026,dist));
        float dotMask=1-smoothstep(r-.09,r+.09,length(frac(lattice)-.5));
        dotMask=lerp(dotMask,3.14159*r*r,smoothstep(.25,.86,blur));
        seal=max(seal,dotMask*(1-smoothstep(.009,.028,dist))*.86);
    }
    col=lerp(col,float3(.009,.019,.023)+float3(.037,.15,.124)*polish*.2,seal);
    alpha=lerp(alpha,.91,seal);
    alpha+=polish*.059+lamina*.099;
    col+=lamina*float3(.021,.078,.072)*(.44+.56*light);
    col+=reflected*(reveal182*polish*.19);
    if(door)p=float2(i.body.z,i.body.y);
    [branch] if(_R170Film.x>.001||_R170Film.w>.5){
     float water=_R170Film.x,blade=0,glint=0,residue=0;
     if(!bike&&!door&&_R170Film.w>.5){
      float2 q=p*float2(_Layout.w,1);
      float len=min(_Layout.y*.94,_Layout.x*.536);
      if(_Layout.z==19){
       [unroll] for(int k=0;k<2;k++){
        float2 at=float2(q.x*(1-2*k)+.103,q.y+.046);
        R170Sweep(at,.462,1.20,.118,1,i.blades.xy,water,blade,glint,residue);
       }
      }else{
       float heavy=step(16.5,_Layout.z);
       float rise=.08+.05*step(1.04,_Layout.y);
       bool single=(_Layout.z==4||_Layout.z==5||_Layout.z==10);
       if(single){len=_Layout.x*.721;q.x-=.17*_Layout.x;}
       R170Sweep(q-float2(-_Layout.x*.013,.008),len,1.49+rise,.086,heavy,i.blades.xy,water,blade,glint,residue);
       if(!single)R170Sweep(q-float2(_Layout.x*.432,.008),len*.909,1.27+rise,.096,heavy,i.blades.zw,water,blade,glint,residue);
      }
     }
     R170WetPane(p,door,water,blade,glint,sky*lerp(.37,1,light)+_R144Bounce.rgb,
                 reflected,economy,residue,i.clip.xy,v,col,alpha);
    }
    return half4(col,saturate(alpha));
   }
   ENDHLSL
  }
 }
}
