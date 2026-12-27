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
   float4 _R11Wet;
   float3 seedAt(float2 uv){
    float3 x=frac(uv.xyx*float3(.1031,.103,.0973));x+=dot(x,x.yzx+33.33);return frac((x.xxy+x.yzz)*x.zyx);
   }
   // The point is expressed in metres in the local windshield plane.
   float wiper(float2 p,float lengthM,float stroke,float start,float phase,float heavy,inout float wet,out float rim){
    float a=start+stroke*(.5-.5*cos(6.283185*phase));
    float2 dir=float2(-cos(a),sin(a));
    float along=dot(p,dir);
    float ortho=dot(p,float2(dir.y,-dir.x));
    float aa=max(.0007,fwidth(ortho));
    float radius=length(p);
    float u=(atan2(max(.0001,p.y),-p.x)-start)/stroke;
    float crossing=acos(clamp(1-2*u,-1,1))*.15915494;
    float elapsed=min(frac(phase-crossing),frac(phase+crossing));
    float cleaned=smoothstep(-.006,.006,u)*(1-smoothstep(.993,1.007,u))*
         smoothstep(.128,.158,radius/lengthM)*(1-smoothstep(.985,1.003,radius/lengthM));
    wet*=lerp(1,.018+.86*smoothstep(.075,.87,elapsed),cleaned);
    float width=.0065+.003*heavy;
    float blade=smoothstep(.13,.15,along/lengthM)*(1-smoothstep(.986,1,along/lengthM));
    float metal=abs(ortho-.018*sin(saturate(along/lengthM/.56)*3.141593));
    float arm=step(0,along)*step(along,.56*lengthM);
    float body=blade*(1-smoothstep(width-aa,width+aa,abs(ortho)));
    float joint=1-smoothstep(.011,.016,length(float2(ortho,along-.55*lengthM)));
    rim=arm*(1-smoothstep(.0008,.0025+aa,abs(metal-.003)));
    return max(joint,max(body,arm*(1-smoothstep(.004,.0065+aa,metal))));
   }
   float4 _R144Sky, _R144Bounce;
   struct PaneIn {
    float4 p:POSITION;float3 n:NORMAL;float2 uv:TEXCOORD0;float2 trim:TEXCOORD1;
    UNITY_VERTEX_INPUT_INSTANCE_ID
   };
   struct PaneOut {
    float4 clip:SV_POSITION;float3 ws:TEXCOORD0;float3 n:TEXCOORD1;
    float4 pane:TEXCOORD2;float3 body:TEXCOORD3;
    UNITY_VERTEX_OUTPUT_STEREO
   };
   PaneOut paneVert(PaneIn v){
    PaneOut o;UNITY_SETUP_INSTANCE_ID(v);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.ws=TransformObjectToWorld(v.p.xyz);o.clip=TransformWorldToHClip(o.ws);
    o.body=v.p.xyz;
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
    float3 reflected=R10Env(ray,(door?1.19:2.36)+spread);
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
    if(door)p=float2(i.body.z,i.body.y);
    if(_R11Wet.x>.001){
     float amount=_R11Wet.x,mask=0,glint=0;
     if(!bike&&!door){
      float side=_Layout.w;float van=step(16.5,_Layout.z);
      float len=min(_Layout.y*.94,_Layout.x*.536);
      float2 q=p*float2(side,1);float edgeR;
      if(_Layout.z==19){
       len=.462;
       [unroll] for(int k=0;k<2;k++){
        float2 at=float2(q.x*(1-2*k)+.103,q.y+.046);
        mask=max(mask,wiper(at,len,1.20,.118,_R11Wet.z,1,amount,edgeR));
        glint=max(glint,edgeR);
       }
      }else{
       float longGlass=step(1.04,_Layout.y);
       float rise=.08+.05*longGlass;
       bool single=(_Layout.z==4||_Layout.z==5||_Layout.z==10);
       if(single){len=_Layout.x*.721;q.x-=.17*_Layout.x;}
       mask=wiper(q-float2(-_Layout.x*.013,.008),len,1.49+rise,.086,_R11Wet.z,van,amount,edgeR);
       glint=edgeR;
       if(!single)mask=max(mask,wiper(q-float2(_Layout.x*.432,.008),len*.909,1.27+rise,.096,_R11Wet.z,van,amount,edgeR));
       glint=max(glint,edgeR);
      }
     }
     // Wipers stay on the front only. A softer, more vertical runoff remains on the side windows.
     if(door){p.x+=p.y*.112*sign(i.pane.w);amount*=.62;}
     float2 grid=p*(door?float2(52,46):float2(59,52));
     float3 seed=seedAt(floor(grid));
     float age=frac(_Time.y*(.18+.055*seed.x)+seed.z);
     float2 d=frac(grid)-.5-(seed.xy-.5)*.556;
     d.y=(door?.69:.81)*d.y+(door?.246:.125)*(age-.5);
     float sz=.047+.141*seed.y;
     float disk=(1-smoothstep(sz-.046,sz+.044,length(d)))*smoothstep(0,.08,age)*(1-smoothstep(.83,1,age));
     float bead=disk*amount*(.38+.38*seed.z);
     float3 l=lerp(float3(.011,.032,.044),float3(.74,.87,.94),smoothstep(-.03,.09,d.y-.6*d.x));
     l*=lerp(.37,1,light)*sky+_R144Bounce.rgb;
     float ap=bead+(1-bead)*alpha;
     col=(alpha*col*(1-bead)+l*bead)/max(.002,ap);alpha=ap;
     mask*=smoothstep(.01,.25,_R11Wet.x);
     col=lerp(col,float3(.008,.014,.022)+glint*.083,mask);
     alpha=lerp(alpha,1,mask);
    }
    return half4(col,saturate(alpha));
   }
   ENDHLSL
  }
 }
}
