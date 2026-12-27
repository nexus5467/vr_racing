"""Regenerate the R14.41 city source changes in a separate staging directory from R14.40.
Pass the original Assets directory. The source tree is read-only."""
from pathlib import Path
import sys
src=Path(sys.argv[1]).resolve()/'NEW_R10'
dst=Path(__file__).resolve().parents[1]/'Assets/NEW_R10'
assert src!=dst
def read(path):return (src/path).read_text('utf-8-sig')
def write(path,data):
 p=dst/path;p.parent.mkdir(parents=True,exist_ok=True);p.write_bytes((data.rstrip()+'\n').encode())
f='Runtime/R172City.cs'
s=read(f)
assert 'R181' not in s and 'boxesHere=0' in s
s=s.replace('        int kerbs,drains;', '''        int kerbs,drains;
        static readonly int[] counters=new int[8];
        static readonly int AtlasID=Shader.PropertyToID("_R181ShopAtlas");
        // Quantized door key, shared by the awning, wall board, blade and case.
        // Store selection is independent of tile order and camera position.
        static int Category(Vector3 c){
            uint key=(uint)(Mathf.RoundToInt(c.x*10)*10000+Mathf.RoundToInt(c.z*10));
            return (int)(((key*13)^(key>>4)^(key>>10))&7);
        }''')
s=s.replace('public R172City(){boxes=', 'public R172City(){System.Array.Clear(counters,0,8);boxes=')
s=s.replace('profiles+=countBlades*9+seatsHere*3+boxesHere*2;', '''profiles+=countBlades*9+seatsHere*7+boxesHere*2;
            int panels=countBlades*2;''')
s=s.replace('limit=nv+profiles*8+boxesHere*leaves*4;', 'limit=nv+profiles*8+boxesHere*leaves*4+panels*4;')
s=s.replace('nt+profiles*faces.Length+boxesHere*leaves*6', 'nt+profiles*faces.Length+boxesHere*leaves*6+panels*6')
s=s.replace('            for(int j=0;j<nv;j++){','''            void Panel(Vector3 mid,Vector3 across,Vector3 nrm,float halfHeight,float id){
                int start=at;
                var up=Vector3.up*halfHeight;
                v[at]=mid-across-up;v[at+1]=mid+across-up;
                v[at+2]=mid+across+up;v[at+3]=mid-across+up;
                for(int k=0;k<4;k++){
                    n[at]=nrm;u[at++]=new Vector2(id,k<2?k+1:6-k);
                }
                for(int k=0;k<6;k++)index[nt++]=start+faces[k];
            }
            int kind=0,display=0;
            float trade=.0625f;
            for(int j=0;j<nv;j++){''')
s=s.replace('                    // One mounting bracket, folded fabric or anodised metal return,', '''                    // R181. All opening types have a single doorway first.
                    // Store tint in three high fractional bits, bay in the remainder.
                    if(height<1.86f){
                        kind=Category(middle);counters[kind]++;display=0;
                        trade=(kind+.5f)*.125f;
                    }
                    style=trade;
                    float merch=(kind+(display==0?.125f:display==2?.875f:.375f))*.125f;
                    display++;
                    for(int k=0;k<4;k++)u[j+k].x=26+merch;
                    // One mounting bracket, folded fabric or anodised metal return,''')
s=s.replace('                        // Door panes are shorter than the adjacent shop glass.', '''                        // Single or triple display on either side. Position the new
                        // enamel faces just outside the original lettering and trim.
                        bool compact=true;
                        float handed=1;
                        int next=j+4;
                        while(next+3<nv&&(int)u[next].x!=26)next++;
                        if(next+3<nv&&Mathf.Abs(v[next].y-v[next+2].y)>1.86f){
                            Vector3 first=(v[next]+v[next+2])*.5f-middle;
                            compact=first.sqrMagnitude<2;handed=Mathf.Sign(Vector3.Dot(first,side));
                        }
                        var board=middle+face*.17f+side*((compact?.446f:1.433f)*handed);
                        board.y=5.662f;
                        Panel(board,side*(compact?1.026f:2.011f),face,.224f,(compact?46:45)+trade);
                        Panel(middle+face*.027f+Vector3.up*.29f,side*.246f,face,.048f,47+trade);
                        // Door panes are shorter than the adjacent shop glass.''')
s=s.replace('face*.385f,up*.645f,side*sign,.015f,43+style','face*(-sign*.385f),up*.645f,side*sign,.015f,43+trade')
s=s.replace('                        }else{\n                            Rail(ground+up*.183f,', '''                            // A parcel or stack of field guides on one end only.
                            var parcel=ground+face*.099f+side*(style>.48f?.218f:-.218f);
                            if(kind==3||kind==5||kind==7){
                                for(int p=0;p<4;p++){
                                    var offset=side*((p%2)*.014f)+face*(p*.005f);
                                    Rail(parcel+up*(.486f+.036f*p)+offset,side*.123f,up*.018f,face,.167f,(p%2==0?23:38)+style);
                                }
                            }else{
                                Rail(parcel+up*.585f,side*.107f,up*.117f,face,.12f,23+style);
                                var handle=parcel+face*.054f+up*.732f;
                                Rail(handle+side*.054f,side*.007f,up*.032f,face,.013f,38+style);
                                Rail(handle-side*.054f,side*.007f,up*.032f,face,.013f,38+style);
                                Rail(handle+up*.034f,side*.061f,up*.006f,face,.013f,38+style);
                            }
                        }else{
                            Rail(ground+up*.183f,''')
s=s.replace('DetailTriangles+=profiles*faces.Length/3+boxesHere*leaves*2;', 'DetailTriangles+=profiles*faces.Length/3+boxesHere*leaves*2+panels*2;')
s=s.replace('            var shader=Shader.Find("VRRacing/R172Ridge");', '''            var atlas=Resources.Load<Texture2D>("R181Shops");
            Shader.SetGlobalTexture(AtlasID,atlas?atlas:Texture2D.grayTexture);
            Debug.Log($"R181 shops atlas={(atlas?atlas.width:0)} rows={string.Join(",",counters)} signs={Blades} parcels={seats} addedTriangles={40*seats+4*Blades}");
            var shader=Shader.Find("VRRacing/R172Ridge");''')
s=s.replace('RidgeVisible=false;Shader.SetGlobalFloat(CityLevel,0);','RidgeVisible=false;Shader.SetGlobalFloat(CityLevel,0);Shader.SetGlobalTexture(AtlasID,null);')
assert 'Rail(handle' in s and 'Panel(board' in s
write(f,s)
f='Resources/R10Street.shader'
s=read(f).replace('   #include "R160City.cginc"', '''   // R181. A single shared sRGB atlas. Authoring coordinates start top left.
   TEXTURE2D(_R181ShopAtlas);
   SAMPLER(sampler_R181ShopAtlas);
   #define R181_STOCK 1
   half4 ShopSheet(float2 pixel,float lod) {
      float2 uv=float2(pixel.x,1024-pixel.y)*(1.0/1024.0);
      return SAMPLE_TEXTURE2D_LOD(_R181ShopAtlas,sampler_R181ShopAtlas,uv,lod);
   }
   #include "R160City.cginc"''')
a=s.index('    [branch] if(k==43){')
b=s.index('    [branch] if(k>=40&&k<=42){',a)
s=s[:a]+'''    [branch] if(k==43 || (k>=45&&k<=47)){
      // Horizontal enamel, reversible bracket, or an opening-hours placard.
      // Bound the last mip to its own cell, fading type before it aliases.
      float2 uv=float2(i.local.y,1-i.local.z);
      float2 page=k==43?float2(582,2):k==47?float2(5,104):float2(5,3);
      float2 size=k==43?float2(92,124):k==47?float2(209,22):
                  k==46?float2(234,98):float2(554,98);
      float2 pixel=page+uv*size;
      float span=max(1,length(fwidth(pixel))*.69);
      float lod=min(k==47?2.0:3.6,log2(span));
      float row=floor(tone*8)*128;
      float2 inside=k==47?float2(120,115):k==43?float2(628,64):float2(102,26);
      float fade=smoothstep(6,18,span);
      float3 enamel=ShopSheet(pixel+float2(0,row),lod).rgb;
      // Distant lettering resolves to a broad lit fascia, not strips from adjacent shops.
      float lum=dot(enamel,float3(.21,.71,.08));
      float3 signColour=lerp(enamel,float3(.098,.108,.106),fade*.67);
      signColour*=lerp(.72+.26*GetMainLight().color,.29+1.15*smoothstep(.07,.53,lum),_R171Night.x);
      return half4(MixFog(signColour,i.local.x),1);
    }
''' +s[b:]
s=s.replace('      float2 inside=k==47?float2(120,115):k==43?float2(628,64):float2(102,26);\n','')
s=s.replace('      float3 textile=lerp(ink,','''      float3 textile=lerp(ink,''')
write(f,s)
f='Resources/R160City.cginc'
s=read(f)
a=s.index('    // A small illuminated placard,')
b=s.index('    c=lerp(c,dark+.037*seed',a)
s=s[:a]+'''    #ifdef R181_STOCK
    // Merchandise is co-planar with the foreground counter. The door remains
    // transparent to this layer. Restrict the footprint in both low and XR modes.
    float bay=frac(seed*8);
    float stockEnd=level<.5?31:level<1.5?51:67;
    [branch] if(bay>.25 && d<stockEnd){
        float2 coord=float2((front.x-.5)*1.13+.5,(.611-front.y)*2.89);
        float2 atlas=float2(701+159*step(.65,bay),7+128*floor(seed*8));
        float2 pixel=atlas+saturate(coord)*float2(148,108);
        float4 display=ShopSheet(pixel,clamp(log2(max(1,456*aa)),0,3.4));
        float fade=(1-smoothstep(.66*stockEnd,stockEnd,d))*(1-smoothstep(.024,.067,aa));
        float gate=R160Box(coord-.5,.494,aa*2);
        float anchor=1-smoothstep(.016,.105+aa,front.y-.26);
        c*=1-.43*anchor*gate*fade;
        c=lerp(c,display.rgb*(.83+lamp*.32),display.a*gate*fade);
    }
    #else
''' +s[a:b]+'''    #endif
''' +s[b:]
write(f,s)
