"""Apply R160 city changes to a clean R14.19 NEW_R10 tree."""
from pathlib import Path
import sys
src=Path(sys.argv[1]);dst=Path(sys.argv[2]);dst.mkdir(parents=True,exist_ok=True)
def patch(f,ops):
 s=(src/f).read_text('utf-8-sig')
 for a,b in ops:
  assert s.count(a)==1,a
  s=s.replace(a,b)
 out=dst/Path(f).name
 out.write_bytes(('\n'.join(l.rstrip() for l in s.splitlines()).rstrip()+'\n').encode())
patch('Runtime/R146World.cs',[
 ('settings.z=R10Fleet.Instance&&R10Fleet.Instance.Mode==0&&view&&!view.XrActive?1:2;','settings.z=R160Quality.Tier==0?1:2;'),
 ('        XrViewDirector view;',''),
 ('            view=FindObjectOfType<XrViewDirector>();',''),
 ('readonly Dictionary<Material,Material> finishes=new Dictionary<Material,Material>();','''readonly Dictionary<(Material,int),Material> finishes=new Dictionary<(Material,int),Material>();
        public int ShopWindows {get; private set;}
        public int CityFaces {get; private set;}
        static int CityType(string key,string parent,Material m,int slot){
            if(key=="NEW_R05_City"){
                if(slot==3 && parent.StartsWith("Shop",System.StringComparison.Ordinal))return 1;
                if(slot==3 && (parent.StartsWith("Arcade",System.StringComparison.Ordinal)||
                    parent.StartsWith("Block",System.StringComparison.Ordinal)))return 2;
                if(slot==2 && parent.StartsWith("Skyline",System.StringComparison.Ordinal))return 2;
            }
            if(key=="CitySite_Buildings_Random"||key=="Sixpercentstreet"){
                string n=m.name;
                if(n.Contains("Building")||n.Contains("Wall_"))return 3;
                if(n.Contains("Sidewalk")||n.Contains("Pavement"))return 4;
            }
            return key=="CitySite_Deck" && m.name.Contains("Pavement")?4:0;
        }'''),
 ('Debug.Log("R146 sunlight ready materials="+finishes.Count);','Debug.Log("R146 sunlight ready materials="+finishes.Count+" R160 windows="+ShopWindows+" facades="+CityFaces);'),
 ('var slots=r.sharedMaterials;','var slots=r.sharedMaterials;\n                    string parent=r.transform.parent?r.transform.parent.name:string.Empty;'),
 ('if(!finishes.TryGetValue(m,out var copy)){','''int type=CityType(key,parent,m,i);
                        if(type==1)ShopWindows++;
                        if(type!=0)CityFaces++;
                        if(!finishes.TryGetValue((m,type),out var copy)){'''),
 ('finishes.Add(m,copy);','''// Opaque only. _Cutoff is unused, and already occupies a slot in
                            // URP LitInput's fixed UnityPerMaterial layout.
                            if(type!=0)copy.SetFloat("_Cutoff",-type);
                            finishes.Add((m,type),copy);''')])
patch('Resources/R146Facade.shader',[
 ('#include "../Shaders/R146Air.hlsl"','''#include "../Shaders/R146Air.hlsl"
   #include "../Shaders/Light.hlsl"
   #include "R160City.cginc"'''),
 ('     float ground=saturate(n.y);','''     if(p.x>1100 && p.x<1840 && p.z>90 && p.z<690)
       c.rgb=R160Wall(c.rgb,p,n,d,max(0,-_Cutoff));
     float ground=saturate(n.y);''')])
patch('Resources/R10Street.shader',[
 ('#include "../Shaders/R146Air.hlsl"','''#include "../Shaders/R146Air.hlsl"
   #include "R160City.cginc"'''),
 ('     return half4(MixFog(interior+sky*(.19+.43*edge*edge),i.local.x),1);','''     float3 c0=interior+sky*(.19+.43*edge*edge);
     if(p.x>1100 && d<128 && abs(n.y)<.25){
      float2 across=float2(-n.z,n.x);
      float2 eye=float2(dot(v.xz,across),v.y);
      float high=step(7.0,p.y);
      float2 uv=float2(dot(p.xz,across)/lerp(1.09,1.91,high)+tone,
         lerp((p.y-3.292)/1.93,(p.y-7.7565)/3.35,high));
      float2 q=float2(frac(uv.x),lerp(saturate(uv.y),frac(uv.y),high));
      c0=R160Pane(sky,n,v,q,eye,tone,1-high,d,c0);
     }
     if(d<95)c0=R160Receiver(c0,p,n,interior);
     return half4(MixFog(c0,i.local.x),1);'''),
 ('    float3 c=(col*','''    [branch] if(p.x>1100 && p.y<3.12 && d<92 && (k==15||k==18||k==19)){
     float nearCity=R160Range(d);
     // Stone coping, dipped return and tactile blocks share the original kerb.
     float2 q=p.xz*float2(.915,1.07);
     float2 aa=min(.45,fwidth(q));
     if(k==18){
      float top=smoothstep(2.928,2.99,p.y);
      float edge=R160Band(p.y-2.956,.008,.005+fwidth(p.y)*.45);
      float2 cuts=1-smoothstep(.01-aa,.017+aa,abs(frac(q+.5)-.5));
      col*=1+nearCity*(.42*top-.18*edge-.16*max(cuts.x,cuts.y)-.18*(1-top));
     }
     if(k==15){
      float2 curb=abs(frac((p.xz+3.15)/2.84)-.5);
      float inset=R160Band(max(curb.x,curb.y)-.46,.012,.005+max(aa.x,aa.y)*.24);
      col*=1+nearCity*(.16*inset-.072);
     }
     if(k==19)col*=1+.28*nearCity;
    }
    float3 c=(col*'''),
 ('    if(k==36)c+=', '''    if(d<95 && p.x>1100)c=R160Receiver(c,p,n,col);
    if(k==36)c+=''')])
inc=Path(__file__).with_name("R160City.cginc")
if (dst/inc.name).resolve()!=inc.resolve():(dst/inc.name).write_bytes(inc.read_bytes())
