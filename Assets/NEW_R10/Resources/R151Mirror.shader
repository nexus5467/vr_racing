Shader "VRRacing/R151/Gallery mirror"
{
 Properties { _Native("812 fitted glass",Float)=0 }
 SubShader {
  Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" "DisableBatching"="True"}
  Pass {
   Cull Off ZWrite On
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_instancing
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   CBUFFER_START(UnityPerMaterial)
    float _Native;
   CBUFFER_END
   float _R148Piece;
   float4 _R148Bays[12];
   struct A {
    float3 p:POSITION;float3 n:NORMAL;float2 uv:TEXCOORD0;float2 halfSize:TEXCOORD1;
    UNITY_VERTEX_INPUT_INSTANCE_ID
   };
   struct V {
    float4 clip:SV_POSITION;float3 p:TEXCOORD0;float3 n:TEXCOORD1;float4 rim:TEXCOORD2;
    float side:TEXCOORD3;
    UNITY_VERTEX_OUTPUT_STEREO
   };
   V vert(A v){
    V o;UNITY_SETUP_INSTANCE_ID(v);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.p=TransformObjectToWorld(v.p);o.clip=TransformWorldToHClip(o.p);
    o.side=v.p.x;
    o.rim=float4(v.uv,v.halfSize);
    float3 n=v.n;
    if(_Native>.5){
     bool outer=abs(v.p.x)>.5;
     float3 c=outer?float3(v.p.x<0?-.960:.974,.9595,-.027):float3(.0028,1.09503,-.124);
     float2 delta=v.p.xy-c.xy;
     o.rim=float4(delta,outer?float2(.0895,.068):float2(.099375,.024275));
     float3 aim=float3(outer?.19*sign(c.x):0,.017,-1);
     n=normalize(normalize(float3(-.383,1.067,-.567)-c)+normalize(aim));
     n+=float3(delta,0)*(outer?1.27:.15);
    }
    o.n=TransformObjectToWorldNormal(n);
    return o;
   }
   float box(float2 p,float2 size,float radius){
    float2 d=abs(p)-size+radius;
    return length(max(d,0))+min(max(d.x,d.y),0)-radius;
   }
   float stripe(float d,float w,float aa){
    return (1-smoothstep(w-aa,w+aa,abs(d)))*saturate(2*w/aa);
   }
   // Match R147Hall's paired bays, including the active welcome lights.
   float2 bay(float2 p,out float power){
    float side=p.x<0?-1:1;
    int index=2*(int)clamp(floor(p.y/6+.5),0,5)+(side>0?1:0);
    float4 fixture=_R148Bays[index];
    power=saturate(fixture.w);
    float2 d=p-fixture.xz;
    return float2(-.374607*d.x+.927184*side*d.y,-.927184*side*d.x-.374607*d.y);
   }
   // Analytical projections only. No scene colour, reflection cameras or
   // texture feedback. World-space intersections preserve parallax in XR.
   float3 hall(float3 p,float3 r){
    float3 wall=float3(r.x<0?-10.17:10.17,r.y<0?.012:6.82,r.z<0?-8.95:36);
    float3 t=abs(wall-p)/max(abs(r),.0001);
    float range=min(t.x,min(t.y,t.z));
    float3 hit=p+r*range;
    float aa=clamp(.006+range*(.003+length(fwidth(r))*.58),.007,.42);
    float3 warm=float3(1,.79,.53);
    float3 cool=float3(.45,.76,1);
    float3 col;
    if(t.y<min(t.x,t.z)){
     if(r.y<0){
      float level;
      float2 q=bay(hit.xz,level);
      float d=box(q,float2(1.498,2.84),.685);
      float2 seams=abs(frac(hit.xz/float2(1.214,1.50)+.5)-.5);
      float3 slate=float3(.041,.063,.102)*(1-.65*stripe(min(seams.x,seams.y),.005,aa));
      float3 pad=float3(.092,.116,.157)*(.86+1.18*level);
      col=lerp(pad,slate,smoothstep(-aa,aa,d));
      col+=warm*.72*stripe(d,.022,aa)+cool*.52*stripe(d+.06,.012,aa);
      col+=cool*.14*exp2(-abs(d+.115)*6);
      col*=.43+.57*smoothstep(1.28,1.34,abs(hit.x));
     }else{
      float rib=abs(frac(hit.z/6)-.5)*6;
      col=float3(.024,.043,.072)+warm*.36*stripe(rib,.044,aa);
      col+=warm*.78*stripe(abs(hit.x)-2.505,.066,aa);
     }
    }else{
     float s=t.x<t.z?hit.z+8.95:hit.x;
     float post=abs(frac(s/1.5+.5)-.5)*1.5;
     float h=hit.y;
     float3 horizon=lerp(float3(.15,.32,.56),float3(.54,.26,.17),saturate(.46+.5*r.z-.39*r.x));
     float3 sky=lerp(horizon,float3(.019,.05,.139),smoothstep(.8,4.74,h))*.48;
     // Silhouette of the harbour behind the glazing. Filter the window
     // pattern by angular footprint to prevent tiny lights from sparkling.
     float tower=s*.425;
     float seed=frac(sin(floor(tower)*11.73+2.337)*1542.85);
     float roof=.86+1.98*seed;
     float rise=1-smoothstep(roof-aa,roof+aa,h);
     float shell=1-smoothstep(.406,.499,abs(frac(tower)-.5));
     float unit=abs(frac(s*3.15)-.5);
     float pane=stripe(unit,.11,max(.026,aa*2.8))*stripe(frac(h*3.35)-.5,.15,max(.035,aa*3));
     float3 city=float3(.024,.049,.098)+float3(.24,.176,.112)*pane;
     sky=lerp(sky,city,rise*shell*.92);
     float3 water=float3(.041,.108,.181)+cool*.12*stripe(frac(s*1.7)-.5,.045,aa);
     col=lerp(water,sky,smoothstep(.64-aa,.64+aa,h));
     col=lerp(col,float3(.016,.031,.054),stripe(post,.045,aa));
     col=lerp(col,float3(.016,.024,.041),smoothstep(4.65-aa,4.65+aa,h));
     col+=warm*(.83*stripe(h-.245,.035,aa)+.54*stripe(h-4.63,.031,aa));
     col+=cool*.13*stripe(h-1.04,.025,aa);
    }
    float lampDistance=(4.825-p.y)/max(.001,r.y);
    if(lampDistance<range){
     float level;
     float2 q=bay(p.xz+r.xz*lampDistance,level);
     float d=box(q,float2(1.18,2.566),.618);
     col+=float3(1,.922,.805)*(.77+.57*level)*(stripe(d,.071,aa)+.26*exp2(-8*abs(d)));
    }
    float lowDistance=(3.55-p.y)/max(.001,r.y);
    if(lowDistance<range){
     float level;
     float2 q=bay(p.xz+r.xz*lowDistance,level);
     float2 d=abs(float2(abs(q.x)-1.5,q.y));
     float lamp=stripe(d.x,.07,aa)*(1-smoothstep(1.8-aa,1.8+aa,d.y));
     col+=lerp(float3(1,.876,.734),float3(.728,.882,1),step(0,q.x))*(.255+.72*level)*lamp;
    }
    return col;
   }
   half4 frag(V i):SV_Target{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    // The native 812 slot carries both mirrors in one submesh. A hinged
    // copy draws only the left lens, the original keeps the passenger side.
    if(abs(_R148Piece)>.5)clip(-i.side*_R148Piece);
    float3 eye=GetWorldSpaceNormalizeViewDir(i.p);
    float3 n=SafeNormalize(i.n);
    float3 ray=reflect(-eye,n);
    float edge=-box(i.rim.xy,i.rim.zw,min(.016,i.rim.w*.36));
    float aa=max(.00015,.57*fwidth(edge));
    float3 reflection=hall(i.p,ray)*float3(.82,.934,1);
    float glancing=1-saturate(abs(dot(n,eye)));
    float sideLens=step(.044,i.rim.w);
    float2 lens=i.rim.xy/max(.001,i.rim.zw);
    float fade=saturate(dot(lens,lens)*.51);
    reflection*=lerp(float3(.993,1,.974),float3(.925,.979,1),sideLens)*(1-.102*fade);
    reflection+=float3(.031,.046,.059)*stripe(edge-.0051,.00095,aa);
    reflection+=float3(.021,.033,.051)+float3(.072,.104,.142)*glancing*glancing;
    reflection+=float3(.39,.51,.63)*stripe(edge-.0028,.00062,aa);
    return half4(lerp(float3(.012,.018,.024),reflection,smoothstep(.0016-aa,.0016+aa,edge)),1);
   }
   ENDHLSL
  }
 }
}
