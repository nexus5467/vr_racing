Shader "VRRacing/R13/Windscreen"
{
 Properties{_Layout("Width, length, id, driver",Vector)=(1.4,.8,1,1)}
 SubShader{
  Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Transparent+13" "RenderType"="Transparent" "DisableBatching"="True"}
  Pass{
   Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex R10Vert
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
   half4 frag(R10Data i):SV_Target{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    float2 p=i.uv;
    float2 fraction=float2(p.x/_Layout.x,p.y/_Layout.y);
    bool bike=_Layout.z==18;
    float3 n=normalize(i.n),v=normalize(GetCameraPositionWS()-i.ws);
    float fr=pow(1-saturate(abs(dot(n,v))),4);
    float top=smoothstep(.792,.995,fraction.y);
    float edge=smoothstep(.363,.495,abs(fraction.x));
    float fres=.012+fr*.036+top*.015+.015*edge;
    float3 reflected=R10Env(reflect(-v,n),3.36);
    float tint=(bike?.23:.033)+.089*top+.032*edge;
    float alpha=tint+fres;
    float3 col=(lerp(float3(.063,.135,.16),float3(.015,.046,.084),top)*tint+reflected*fres)/alpha;
    if(_R11Wet.x>.001){
     float amount=_R11Wet.x,mask=0,glint=0;
     if(!bike){
      float side=_Layout.w;float van=step(16.5,_Layout.z);
      float len=min(_Layout.y*.94,_Layout.x*.536);
      float2 q=p*float2(side,1);float edgeR;
      if(_Layout.z==19){
       len=.462;
       for(int k=0;k<2;k++){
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
     float2 grid=p*float2(59,52);
     float3 seed=seedAt(floor(grid));
     float age=frac(_Time.y*(.18+.055*seed.x)+seed.z);
     float2 d=frac(grid)-.5-(seed.xy-.5)*.556;
     d.y=.81*d.y+.125*(age-.5);
     float sz=.047+.141*seed.y;
     float disk=(1-smoothstep(sz-.046,sz+.044,length(d)))*smoothstep(0,.08,age)*(1-smoothstep(.83,1,age));
     float bead=disk*amount*(.38+.38*seed.z);
     float3 l=lerp(float3(.011,.032,.044),float3(.74,.87,.94),smoothstep(-.03,.09,d.y-.6*d.x));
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
