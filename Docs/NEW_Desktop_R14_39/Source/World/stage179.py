"""Stage the four R14.39 world edits against a clean R14.38 Assets folder."""
import pathlib,sys
root=pathlib.Path(__file__).resolve().parents[1]/'Assets'
orig=pathlib.Path(sys.argv[1])
def update(name,edits):
 v=(orig/name).read_text("utf-8-sig")
 for f,t in edits:
  if isinstance(f,tuple):
   a,b=f; f=v[v.index(a):v.index(b,v.index(a))]
  assert v.count(f)==1,(f[:40],v.count(f))
  v=v.replace(f,t)
 assert v.count('{')==v.count('}')
 dest=root/name
 dest.parent.mkdir(parents=True,exist_ok=True)
 dest.write_bytes(v.encode())
 print(name)
update('NEW_R10/Runtime/R172City.cs',[
('public R172City(){','''int kerbs,drains;
        public R172City(){'''),
('public void UpperWindows(Mesh m,Vector3[] v,Vector3[] n,Vector2[] u)=>Fit(m,v,n,u,true);','''public void UpperWindows(Mesh m,Vector3[] v,Vector3[] n,Vector2[] u){
            // R179. Source quads run around the curved kerb in pairs. Fit a
            // whole number of coping stones between the two ends. Encode
            // the transverse edge in the high bit of a negative coordinate.
            // Leave all non-matching profiles alone, including upper fascias.
            int changed=0;
            for(int j=0;j+3<u.Length;j++){
                float id=u[j].x;
                bool drain=Mathf.Abs(id-18)<.001f&&n[j].y>.98f&&Mathf.Abs(v[j].y-2.816f)<.003f;
                bool toe=Mathf.Abs(id-18.08f)<.001f;
                bool path=Mathf.Abs(id-15.42f)<.001f;
                bool coping=Mathf.Abs(id-18.45f)<.001f;
                if(!drain&&!toe&&!path&&!coping)continue;
                if(u[j+1].x!=id||u[j+2].x!=id||u[j+3].x!=id)continue;
                float span=Vector3.Distance(v[j],v[j+3]);
                int count=Mathf.Clamp(Mathf.RoundToInt(span*1.07f),1,48);
                if(drain){
                    // Local X follows the long side of the iron cover.
                    u[j].y=-1;u[j+1].y=-2;u[j+2].y=-130;u[j+3].y=-129;
                    drains++;
                }else{
                    u[j].y=-1;u[j+1].y=-129;u[j+2].y=-129-count;u[j+3].y=-1-count;
                    if(toe)kerbs++;
                }
                changed++;j+=3;
            }
            if(changed>0)m.uv=u;
            Fit(m,v,n,u,true);
        }'''),
('profiles+=countBlades*5;','profiles+=countBlades*9;'),
('// Door panes are shorter than the adjacent shop glass.', '''// R179. Pair of stand-offs, brushed metal grip and a low kick plate.
                        Vector3 grip=middle+side*(width*.35f)-Vector3.up*.177f;
                        Rail(grip+Vector3.up*.212f,side*.032f,Vector3.up*.024f,face,.085f,38+style);
                        Rail(grip-Vector3.up*.212f,side*.032f,Vector3.up*.024f,face,.085f,38+style);
                        Rail(grip+face*.072f,side*.019f,Vector3.up*.243f,face,.039f,44+style);
                        Rail(middle-Vector3.up*(height*.5f+.197f),side*(width*.49f),Vector3.up*.174f,face,.039f,44+style);
                        // Door panes are shorter than the adjacent shop glass.'''),
('Debug.Log($"R177 City', '''Debug.Log($"R179 kerbs={kerbs} drains={drains} grips={Blades} addedTriangles={40*Blades}");
            Debug.Log($"R177 City''')
])
update('NEW_R10/Resources/R10Street.shader',[
('o.local.yz=float2(pane-floor(.5*pane)*2,floor(.5*pane));','''o.local.yz=float2(pane-floor(.5*pane)*2,floor(.5*pane));
    if(v.uv.y<0){
     float strip=-1-v.uv.y;
     float across=step(128,strip);
     o.local.yz=float2(strip-128*across,across);
    }'''),
('if(k>=37&&k<=39){','''if(k==44){
      float3 metal=lerp(float3(.23,.28,.29),float3(.46,.276,.113),step(.53,tone));
      float sheen=saturate(dot(n,normalize(GetCameraPositionWS()-p)));
      metal=metal*(.55+.41*GetMainLight().color)*R10Night();
      metal+=float3(.21,.23,.25)*(1-sheen)*(1-sheen);
      return half4(MixFog(metal,i.local.x),1);
    }
    if(k>=37&&k<=39){'''),
(('    if(k==34){','    Light main=GetMainLight();'),'''    // R179. Joint directions follow the actual front of the shop. A warm
    // brick return and ashlar quoins share the same pavement datum.
    if(k==35)col=float3(.485,.431,.341);
    if(k==34)col=float3(.30,.105,.058);
    [branch] if(k>=30&&k<=35&&d<116){
     float2 plane=float2(dot(p.xz,float2(-n.z,n.x)),p.y-2.789);
     float close=1-smoothstep(31,116,d);
     float fine=1-smoothstep(8,32,d);
     float stain=StreetNoise(plane*float2(2.1,.48));
     float weave=.5;
     [branch] if(fine>0 && _R172CityLevel>.5)weave=StreetNoise(plane*39);
     col*=1+close*(.19*(stain-.5)+.13*(weave-.5)*fine);
     if(k>=34&&abs(n.y)<.36){
       float2 cell=plane/(k==34?float2(.31,.0975):float2(1.115,.41475));
       float2 aa=max(.001,fwidth(cell)*.62);
       cell.x+=.5*step(.5,frac(cell.y*.5));
       float2 e=frac(cell);
       float2 cut=k==34?float2(.016,.043):float2(.005,.012);
       float2 edge=1-smoothstep(cut-aa,cut+aa,min(e,1-e));
       float detail=close*(1-smoothstep(.07,.55,max(aa.x,aa.y)));
       float bevel=1-smoothstep(.012,.029+aa.y,abs(e.y-2*cut.y));
       col*=1+detail*((StreetHash(floor(cell))-.5)*(k==34?.41:.139)+.18*bevel);
       float3 grout=k==34?float3(.39,.32,.265):float3(.099,.09,.074);
       col=lerp(col,grout,.78*detail*max(edge.x,edge.y));
       float plinth=1-smoothstep(.287,.319+fwidth(plane.y),plane.y);
       float runoff=1-smoothstep(.14,.76+stain*.27,plane.y);
       col*=1-close*(.41*plinth+runoff*(.14+.28*stain));
     }
    }
'''),
('float detail=lerp(.5,StreetNoise(layer*13.8),1-smoothstep(17,62,d));','''float detail=.5;
     [branch] if(d<62)detail=lerp(.5,StreetNoise(layer*13.8),1-smoothstep(17,62,d));'''),
('     tone=.49;','''     // Higher, colder slopes carry muted conifers, with fresh growth
     // at the outer branch tips. Preserve the existing solid silhouettes.
     float pine=smoothstep(97,484,p.y);
     float bud=smoothstep(.47,.9,canopy*.51+clump*.31+detail*.28);
     float crown=saturate(n.y*.68+.44);
     col*=lerp(float3(1.09,1.023,.93),float3(.71,.89,1.23),pine);
     col*=.71+.35*crown+.19*bud;
     transmit*=.42+.76*crown+.33*bud;
     col+=lerp(float3(.064,.057,.006),float3(.024,.048,.027),pine)*bud*crown;
     tone=.49;'''),
('float grain=lerp(.5,StreetNoise(uv*17),1-smoothstep(18,65,d));','''float grain=.5;
     [branch] if(d<65)grain=lerp(.5,StreetNoise(uv*17),1-smoothstep(18,65,d));'''),
('if(k==18){\n      float joint=', 'if(k==18 && i.uv.y>=0){\n      float joint='),
(('    [branch] if(p.x>1100 && p.y<3.12','    float3 c=(col*'),'''    [branch] if(i.uv.y<0&&d<108){
     float nearCity=R160Range(d)*(1-smoothstep(78,108,d));
     float2 local=i.local.yz;
     float2 aa=max(.001,fwidth(local)*.63);
     float side=local.y;
     float foot=1-smoothstep(.04,.27+aa.y,side);
     float gutter=smoothstep(.64,.98,side);
     if(k==15){
       // Contact shade under the coping and worn stones at the drop.
       col*=1+nearCity*(.17*gutter-.39*foot-.12*_R146Atlas.w);
     }else if(tone<.025){
       // Ribbed, two-bay iron grating, fitted to 1.95 x 0.59 m covers.
       float2 inset=min(local,1-local);
       float rim=min(inset.x*3.305,inset.y);
       float frame=smoothstep(.048,.081+aa.y,rim)*smoothstep(.026,.044+aa.y,abs(side-.5));
       float rib=R160Band(frac(local.x*21)-.5,.276,min(.47,21*aa.x));
       rib=lerp(rib,.55,smoothstep(.009,.031,aa.x));
       float3 iron=lerp(float3(.109,.137,.148),float3(.018,.021,.021),frame*rib);
       iron+=float3(.099,.075,.057)*R160Band(rim-.04,.012,min(.22,aa.y));
       col=lerp(col,iron,nearCity);
     }else{
       // Segment lines run across the kerb, following each curved quad.
       float joint=R160Band(frac(local.x+.5)-.5,.011,aa.x)*(1-smoothstep(.023,.18,aa.x));
       float wet=_R146Atlas.w;
       float toe=tone<.21?1:0;
       float apron=1-.46*gutter-.32*joint+.34*foot-.12*side-.28*wet*gutter;
       col*=lerp(1,apron*(1.36-.30*toe),nearCity);
       col+=nearCity*foot*float3(.053,.05,.037)*(1+.84*wet);
     }
    }
    if(k==19)col*=1+.28*R160Range(d);
''')
])
update('NEW_R10/Resources/R146Facade.shader',[
(('     if(p.x>1100 && p.x<1840','     float3 previous=c.rgb;'),'''     bool city=p.x>1100 && p.x<1840 && p.z>90 && p.z<690;
     float type=max(0,-_Cutoff);
     if(city)c.rgb=R160Wall(c.rgb,p,n,d,type);
     float ground=saturate(n.y);
     float nearDetail=1-smoothstep(35,124,d);
     [branch] if(nearDetail>0){
       float2 face=float2(p.x*.937+p.z*.688,p.y+p.z*.31*ground);
       float tide=R146Noise(face*float2(.87,.26));
       float stain=R146Noise(face*float2(4.2,.58)+tide);
       float foot=1-smoothstep(2.68,3.83+tide*.39,p.y);
       float grime=foot*(.19+.32*stain)+.11*(1-tide)*stain;
       // R179. R160Wall already supplies joints for imported pavement.
       // Use one course of setts, with a darker, rain-soaked plinth.
       if(ground>.45 && foot>.001){
         float pavement=.73+.13*tide+.1*stain-.14*_R146Atlas.w;
         if(!city||type!=4){
           float2 slab=p.xz*float2(1.12,1.56);
           float2 pixel=max(.001,fwidth(slab)*.55);
           slab.x+=floor(slab.y)*.5;
           float2 edge=abs(frac(slab+.5)-.5);
           float2 gap=1-smoothstep(.004-pixel,.012+pixel,edge);
           float fade=1-smoothstep(.055,.28,max(pixel.x,pixel.y));
           pavement+=fade*(.12*(R146Hash(floor(slab))-.5)-.23*max(gap.x,gap.y));
         }
         c.rgb*=lerp(1,lerp(1-grime,pavement,ground*foot),nearDetail);
       }else{
         c.rgb*=1-grime*nearDetail;
       }
       [branch] if(city && abs(n.y)<.26 && (type==0||type==3)){
          // Keep glass, signs and saturated paint intact. Work in the wall
          // tangent so pilasters turn at corners and reveals cast downwards.
          float hi=max(c.r,max(c.g,c.b)),lo=min(c.r,min(c.g,c.b));
          float stone=1-smoothstep(.28,.63,(hi-lo)/max(.02,hi));
          float2 wall=float2(dot(p.xz,float2(-n.z,n.x)),p.y-2.83);
          float2 bond=wall/float2(1.36,.81);
          float2 pix=max(.001,fwidth(bond)*.65);
          float2 cell=frac(bond);
          float2 seam=1-smoothstep(.004-pix,.011+pix,min(cell,1-cell));
          float mortar=max(seam.x,seam.y);
          float cap=R160Band(cell.y-.033,.013,pix.y);
          float detail=nearDetail*stone*(1-smoothstep(.035,.28,max(pix.x,pix.y)));
          float variation=R146Hash(floor(bond))-.5;
          float skirt=1-smoothstep(.38,.42+pix.y,wall.y);
          float sill=R160Band(wall.y-.43,.031,pix.y);
          float water=foot*stain*_R146Atlas.w;
          c.rgb*=1+detail*(.129*variation-.27*mortar+.148*cap-.26*skirt+.32*sill-.36*water);
       }
     }
'''),
('        float type=max(0,-_Cutoff);','        // The opaque material type is shared with the daylight pass.'),
('if(p.x>1100 && p.x<1840 && p.z>90 && p.z<690 && d<165)','if(city && d<165)'),
('float bleach=R146Noise(wall*float2(.87,.34));','float bleach=R146Noise(wall*float2(.87,.34));'),
('float patina=R146Noise(wall*float2(3.51,.45)+bleach);','float patina=bleach;\n          [branch] if(_R172CityLevel>.5 && d<99)patina=lerp(bleach,R146Noise(wall*float2(3.51,.45)+bleach),1-smoothstep(59,99,d));')
])
update('NEW_R08_Highland/Highland.shader',[
('float groove=1-smoothstep(0,.16,sed);','''float groove=(1-smoothstep(0,.16,sed))*(1-smoothstep(.16,1.27,fwidth(ridge)));'''),
('float3 large=planar(TEXTURE2D_ARGS(_Stone,sampler_Stone),grid*.084+float3(.28,.75,.13),w).rgb;', '''float3 large=planar(TEXTURE2D_ARGS(_Stone,sampler_Stone),grid*.084+float3(.28,.75,.13),w).rgb;'''),
('float fault=(1-smoothstep(.003,.033+fwidth(joint),abs(frac(joint)-.5)))*smoothstep(.26,.68,patch);','''float dxFault=max(.001,fwidth(joint));
       float fault=(1-smoothstep(.003,.033+dxFault,abs(frac(joint)-.5)))*smoothstep(.26,.68,patch)*(1-smoothstep(.05,.34,dxFault));'''),
('rock=lerp(rock,rock*float3(1.21,1.23,1.16),altitude*saturate(surface.y)*.51);','''rock=lerp(rock,rock*float3(1.21,1.23,1.16),altitude*saturate(surface.y)*.51);
       // R179. High, fractured slate descends into warmer karst. Let the
       // texture already on the rock interrupt the long bedding planes.
       float fleck=saturate(2.7*albedo.g+.31*dapple);
       float chips=smoothstep(.21,.76,fleck+.23*streak);
       float limestone=karst*smoothstep(.19,.85,broad*.62+.47*gully);
       rock*=lerp(float3(.91,.968,1.04),float3(1.14,1.071,.892),limestone);
       float shelf=readable*tip*chips;
       float tuft=saturate(shoulder*.72+shelf*.59+fault*readable*.31);
       float rooting=smoothstep(.33,.72,moss*.56+gully*.36+.34*chips);
       float fern=tuft*rooting*(1-.72*altitude);
       green=saturate(green+fern*(.45+.29*karst));
       plant*=lerp(float3(.59,.72,.76),float3(1.27,1.18,.67),saturate(chips+.19*fern-.23*altitude));
       strataAO*=1-.23*fern-.16*seam*(1-chips);
       rimStone*=.56+.91*chips;
       [branch] if(_R160Quality>.5 && d<224 && _R171Night.x<.98){
         // Subordinate calcite seams are restrained to exposed rock.
         // Fade by projected footprint as well as view range.
         float fracture=bed*3.21+.57*drain+.142*streak+.08*fleck;
         float width=max(.002,fwidth(fracture));
         float close=readable*(1-smoothstep(86,224,d))*(1-smoothstep(.04,.29,width));
         close*=1-smoothstep(.64,.98,_R171Night.x);
         float lip=frac(fracture)-.5;
         float crack=1-smoothstep(.014,.048+width,abs(lip));
         float vein=1-smoothstep(.008,.032+width,abs(lip-.068));
         float level=close*smoothstep(.19,.74,streak+.19*fleck);
         rock*=1+level*(.31*vein-.37*crack);
         strataAO*=1-.14*level*crack;
         // An offset highlight on one edge reads as relief when passing.
         rimStone+=.49*level*vein;
       }'''),
('float band=1-smoothstep(.006,.041+fwidth(seamDistance),seamDistance);','''float dy=fwidth(seamDistance);
     float band=(1-smoothstep(.006,.041+dy,seamDistance))*(1-smoothstep(.06,.24,dy));'''),
('lit=lerp(lit,nearAir,valley);','''// Short shelves retain a dark toe. A mist band confined to
     // ravines separates them from the next spine without a new pass.
     float foldFog=valleyFog*(1-smoothstep(.23,.79,gully))*(.48+.52*patch);
     float pockets=smoothstep(84,382,d)*(1-smoothstep(591,1050,d))*foldFog;
     lit=lerp(lit,nearAir,valley+.143*pockets);
     lit*=1-.12*foldFog*(1-smoothstep(45,203,d));''')
])
