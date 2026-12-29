Shader "VRRacing/NewR10/Street" {
 Properties{[HideInInspector] _R11Harbour("Harbour material",Float)=0}
 SubShader{
  Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
  Pass{
   Cull Off ZWrite On
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex StreetVertex
   #pragma fragment frag
   #pragma multi_compile_fog
   #pragma multi_compile_instancing
   #include "../Shaders/Light.hlsl"
   #include "../Shaders/R146Air.hlsl"
   // R181. A single shared sRGB atlas. Authoring coordinates start top left.
   TEXTURE2D(_R181ShopAtlas);
   SAMPLER(sampler_R181ShopAtlas);
   #define R181_STOCK 1
   half4 ShopSheet(float2 pixel,float lod) {
      float2 uv=float2(pixel.x,1024-pixel.y)*(1.0/1024.0);
      return SAMPLE_TEXTURE2D_LOD(_R181ShopAtlas,sampler_R181ShopAtlas,uv,lod);
   }
   #include "R160City.cginc"
   CBUFFER_START(UnityPerMaterial)
    float _R11Harbour;
   CBUFFER_END
   R10Data StreetVertex(R10Vertex v){
    R10Data o=R10Vert(v);
    o.local.x=ComputeFogFactor(o.clip.z);
    float pane=max(0,v.uv.y-1);
    o.local.yz=float2(pane-floor(.5*pane)*2,floor(.5*pane));
    if(v.uv.y<0){
     float strip=-1-v.uv.y;
     float across=step(128,strip);
     o.local.yz=float2(strip-128*across,across);
    }
    return o;
   }
   float StreetHash(float2 p){
    p=frac(p*float2(.1031,.1099));
    p+=dot(p,p.yx+19.19);
    return frac((p.x+p.y)*p.x);
   }
   float StreetNoise(float2 p){
    float2 cell=floor(p),f=frac(p);
    f=f*f*(3-2*f);
    return lerp(lerp(StreetHash(cell),StreetHash(cell+float2(1,0)),f.x),
                lerp(StreetHash(cell+float2(0,1)),StreetHash(cell+1),f.x),f.y);
   }
   float PaverJoint(float2 uv,float thickness){
    float2 edge=min(frac(uv),1-frac(uv));
    float2 aa=max(fwidth(uv)*.65,.001);
    float2 grout=1-smoothstep(thickness-aa,thickness+aa,edge);
    return max(grout.x,grout.y)*(1-smoothstep(.21,.71,max(aa.x,aa.y)));
   }
   half4 HarbourStreet(R10Data i,int k,float3 n,float d){
    float3 col=float3(.052,.062,.079);
    if(k==2)col=float3(.067,.093,.105);
    if(k==3)col=float3(.021,.24,.291);
    if(k==4)col=float3(.971,.53,.14);
    if(k==5)col=float3(.603,.112,.044);
    if(k==6)return half4(1,.812,.481,1);
    if(k==13)col=float3(.85,.565,.211);
    if(k==14)return half4(.85,.37,.079,1);
    Light main=GetMainLight();
    float3 c=col*(.71+.60*frac(i.uv.x))*(.62+.28*n.y+.78*saturate(dot(n,main.direction))*main.color)*R10Night();
    c=lerp(c,float3(.22,.33,.42),.47*smoothstep(125,640,d)*(1-_R09Environment.y));
    return half4(MixFog(c,i.local.x),1);
   }
   half4 frag(R10Data i):SV_Target{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    int k=(int)floor(i.uv.x+.01);
    float3 n=normalize(i.n);
    float3 p=i.ws;
    float tone=frac(i.uv.x);
    float d=distance(p,GetCameraPositionWS());
    [branch] if(_R11Harbour>.5)return HarbourStreet(i,k,n,d);
    float3 col=float3(.093,.115,.123);
    if(k==0)col=float3(.011,.017,.023);
    if(k==2)col=float3(.038,.067,.072);
    if(k==3)col=float3(.029,.209,.212);
    if(k==4)col=float3(.971,.53,.14);
    if(k==5)col=float3(.38,.079,.045);
    if(k==6)return half4(MixFog(lerp(float3(1,.812,.481),float3(2.7,1.56,.59),_R171Night.x),i.local.x),1);
    if(k==8)col=float3(.29,.31,.294);
    if(k==12)col=float3(.116,.141,.166);
    if(k==13)col=float3(.85,.565,.211);
    if(k==14)return half4(.85,.37,.079,1);
    if(k==16)col=float3(.075,.058,.037);
    if(k==17)col=float3(.64,.183,.055);
    if(k==22)col=float3(.035,.162,.179);
    [branch] if(k==43 || (k>=45&&k<=47)){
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
      float fade=smoothstep(6,18,span);
      float3 enamel=ShopSheet(pixel+float2(0,row),lod).rgb;
      // Distant lettering resolves to a broad lit fascia, not strips from adjacent shops.
      float lum=dot(enamel,float3(.21,.71,.08));
      float3 signColour=lerp(enamel,float3(.098,.108,.106),fade*.67);
      signColour*=lerp(.72+.26*GetMainLight().color,.29+1.15*smoothstep(.07,.53,lum),_R171Night.x);
      return half4(MixFog(signColour,i.local.x),1);
    }
    [branch] if(k>=40&&k<=42){
      float3 ink=tone<.25?float3(.011,.095,.095):tone<.54?float3(.27,.061,.02):tone<.76?float3(.114,.153,.207):float3(.41,.25,.109);
      float3 glow=lerp(float3(1,.526,.214),float3(.22,.776,.84),step(.57,tone));
      float t177=dot(p.xz,float2(-n.z,n.x))*3.14;
      float ribbon=1-smoothstep(.40,.46+fwidth(t177)*.65,abs(frac(t177)-.5));
      float banding=(1-smoothstep(.12,.48,fwidth(t177)))*step(.27,tone)*step(tone,.52);
      float3 textile=lerp(ink,float3(.48,.35,.219),banding*(1-ribbon)*.64);
      float3 valance=textile*(.52+.38*GetMainLight().color)*R10Night();
      if(k==40)valance*=.56;
      if(k==42)valance=glow*(.31+1.85*_R171Night.x);
      else valance+=glow*_R171Night.x*.056;
      return half4(MixFog(valance,i.local.x),1);
    }
    if(k==44){
      float3 metal=lerp(float3(.23,.28,.29),float3(.46,.276,.113),step(.53,tone));
      float sheen=saturate(dot(n,normalize(GetCameraPositionWS()-p)));
      metal=metal*(.55+.41*GetMainLight().color)*R10Night();
      metal+=float3(.21,.23,.25)*(1-sheen)*(1-sheen);
      return half4(MixFog(metal,i.local.x),1);
    }
    if(k>=37&&k<=39){
      float latched=step(38.5,k);
      float3 lacquer=lerp(float3(.057,.073,.083),float3(.135,.093,.048),tone);
      lacquer*=.58+.33*GetMainLight().color;
      float3 accent=lerp(float3(.122,.55,.69),float3(.91,.402,.136),step(.33,tone));
      float3 trim=lerp(lacquer,lerp(lacquer*.49+.014,accent*1.39,latched),_R171Night.x);
      return half4(MixFog(trim,i.local.x),1);
    }
    [branch] if(k==26){
     float3 v=normalize(GetCameraPositionWS()-p);
     float3 sky=R10Env(reflect(-v,n),2.32);
     float stripe=p.y*8.12+tone;
     float slats=(.5+.5*cos(6.283185*stripe))*(1-smoothstep(.14,.76,fwidth(stripe)));
     float inside=smoothstep(.32,.82,tone);
     float3 interior=lerp(float3(.017,.035,.047),float3(.14,.091,.056),inside)*(.73+.36*slats);
     float edge=1-saturate(abs(dot(n,v)));
     float3 c0=interior+sky*(.19+.43*edge*edge);
     // R180. Ground-floor panes use one interior in both light regimes.
     // Keep the real reflection and the headlight contribution on the glass.
     [branch] if(i.uv.y>.5 && p.y<7 && abs(n.y)<.24){
       float2 eye=float2(dot(v.xz,float2(-n.z,n.x)),v.y);
       float3 old=lerp(c0,c0*.36+float3(.033,.044,.062),_R171Night.x);
       float3 pane=R172Room(old,n,v,i.local.yz,eye,tone,1,d);
       pane+=min(sky,1.4)*(.077+.14*edge*edge)*R160Range(d);
       if(d<95)pane=R160Receiver(pane,p,n,interior);
       return half4(MixFog(pane,i.local.x),1);
     }
     bool furnished=i.uv.y>.5 && _R171Night.x>.998 && abs(n.y)<.24;
     [branch] if(p.x>1100 && d<128 && abs(n.y)<.25 && !furnished){
      float2 across=float2(-n.z,n.x);
      float2 eye=float2(dot(v.xz,across),v.y);
      float high=step(7.0,p.y);
      float2 uv=float2(dot(p.xz,across)/lerp(1.09,1.91,high)+tone,
         lerp((p.y-3.292)/1.93,(p.y-7.7565)/3.35,high));
      float2 q=float2(frac(uv.x),lerp(saturate(uv.y),frac(uv.y),high));
      if(i.uv.y>.5)q=i.local.yz;
      float3 dayPane=R160Pane(sky,n,v,q,eye,tone,1-high,d,c0);
      float daylight=(i.uv.y>.5&&abs(n.y)<.24)?1-smoothstep(.68,.998,_R171Night.x):1;
      c0=lerp(c0,dayPane,daylight);
     }
     if(d<95)c0=R160Receiver(c0,p,n,interior);
     float3 windowGlow=lerp(float3(.005,.021,.054),float3(.24,.103,.042),
         smoothstep(.38,.79,StreetHash(floor(p.xz*float2(.16,.19))+floor(p.y*.3))));
     c0=lerp(c0,c0*.47+windowGlow*(.76+.24*slats),_R171Night.x);
     [branch] if(_R171Night.x>.001&&i.uv.y>.5&&abs(n.y)<.24){
      float2 across=float2(-n.z,n.x);
      float2 eye=float2(dot(v.xz,across),v.y);
      float3 shop=R172Room(c0,n,v,i.local.yz,eye,tone,0,d);
      c0=lerp(c0,shop,_R171Night.x);
     }
     return half4(MixFog(c0,i.local.x),1);
    }
    if(k==23)col=float3(.47,.405,.289);
    if(k==30)col=float3(.77,.66,.47);
    if(k==31)col=float3(.027,.064,.135);
    if(k==32)col=float3(.457,.049,.032);
    if(k==33)col=float3(.025,.245,.214);
    // R179. Joint directions follow the actual front of the shop. A warm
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
    Light main=GetMainLight();
    float3 shade=lerp(float3(.37,.43,.48),float3(.73,.76,.75),saturate(n.y*.56+.44));
    float direct=saturate(dot(n,main.direction));
    float3 transmit=0;
    [branch] if(k==7||k==9||k==11||k==21||k==25){
     float2 layer=float2(p.x+.62*p.z,p.y+.49*p.z+.22*p.x);
     // NEW R14.52. Filter the branch pattern in the distance
     // independently from the leaf grain. Reuse the two noise layers.
     float layerSpread=max(length(ddx(layer)),length(ddy(layer)));
     float leafDetail=1-smoothstep(.034,.10,layerSpread);
     float clump=lerp(.50,StreetNoise(layer*2.7),1-smoothstep(.16,.46,layerSpread));
     float detail=.5;
     [branch] if(d<62 && leafDetail>.01)detail=lerp(.5,StreetNoise(layer*13.8),leafDetail*(1-smoothstep(17,62,d)));
     float canopy=saturate(tone*.73+n.y*.19+clump*.31);
     float3 low=k==11 ? float3(.016,.046,.034) : float3(.028,.058,.029);
     float3 tip=k==9 ? float3(.204,.283,.086) :
                k==25 ? float3(.080,.178,.102) :
                k==11 ? float3(.067,.126,.066) : float3(.114,.215,.055);
     col=lerp(low,tip,canopy)*(.79+.39*detail);
     float pockets=smoothstep(.25,.72,detail*.58+.42*clump);
     col*=.66+.44*pockets+.185*smoothstep(.10,.84,clump);
     col+=float3(.019,.014,.004)*smoothstep(.59,.92,clump)*canopy;
     direct=saturate(dot(n,main.direction)*.67+.21);
     float through=saturate(-dot(n,main.direction))*(.23+.38*canopy);
     transmit=tip*float3(.96,.78,.28)*through*main.color;
     // Higher, colder slopes carry muted conifers, with fresh growth
     // at the outer branch tips. Preserve the existing solid silhouettes.
     float pine=smoothstep(97,484,p.y);
     float bud=smoothstep(.47,.9,canopy*.51+clump*.31+detail*.28);
     float crown=saturate(n.y*.68+.44);
     col*=lerp(float3(1.09,1.023,.93),float3(.71,.89,1.23),pine);
     col*=.71+.35*crown+.19*bud;
     transmit*=.42+.76*crown+.33*bud;
     col+=lerp(float3(.064,.057,.006),float3(.024,.048,.027),pine)*bud*crown;
     float sheltered=(1-crown)*saturate(.95-clump+.2*pine);
     col*=1-.16*sheltered;
     transmit*=1-.38*sheltered;
     tone=.49;
    }
    [branch] if(k==15||k==18||k==19){
     float2 uv=float2(p.x*.948+p.z*.318,p.z*.948-p.x*.318);
     float grain=.5;
     [branch] if(d<65)grain=lerp(.5,StreetNoise(uv*17),1-smoothstep(18,65,d));
     if(k==15){
      float2 tiles=uv/float2(.63,.36);
      tiles.x+=.5*fmod(floor(tiles.y)+2048,2);
      float mortar=PaverJoint(tiles,.025)*saturate(n.y*1.28);
      float weather=StreetNoise(uv*.68);
      col=lerp(float3(.155,.149,.135),float3(.32,.283,.235),.32*weather+.68*StreetHash(floor(tiles)));
      col=lerp(col,float3(.073,.074,.071),.50*mortar);
     }else if(k==18){
      col=lerp(float3(.094,.101,.102),float3(.23,.216,.189),tone);
     }else{
      float2 repeats=uv*13.4;
      float bumps=1-smoothstep(.18,.33+fwidth(repeats.x),length(frac(repeats)-.5));
      col=lerp(float3(.31,.173,.035),float3(.62,.368,.084),bumps);
     }
     float wash=StreetNoise(uv*.81+float2(.19,.71));
     col*=(.84+.25*grain)*(.94+.14*wash);
     if(k==18 && i.uv.y>=0){
      float joint=PaverJoint(uv/float2(1.27,.94),.019);
      float apronWet=saturate(_R146Atlas.w);
      col*=1-(.21+.09*apronWet)*joint*(1-smoothstep(28,82,d));
      col*=1-.09*apronWet*(1-wash);
     }
    }
    [branch] if(k==10||k==20){
     float bark=StreetNoise(float2(p.x*19+p.z*12,p.y*1.3));
     float timber=StreetNoise(float2(p.x*2+p.z*.7,p.x*6-p.z*9));
     col=k==10 ? lerp(float3(.052,.034,.024),float3(.164,.111,.067),bark) :
                 lerp(float3(.17,.083,.035),float3(.35,.195,.093),timber);
    }
    [branch] if(k==24){
     float2 grain=float2(p.x*.083-p.z*.065,p.y*.135+p.z*.073);
     float mass=StreetNoise(grain*.78), chips=StreetNoise(grain*8.6);
     float bed=p.y*.31+.044*p.x-.037*p.z+mass*1.25;
     float chipFade=1-smoothstep(.34,1.15,fwidth(bed));
     chips=lerp(.5,chips,chipFade);
     float seam=abs(sin(bed+chips*.27));
     float rock=.977+chipFade*(.023-.22*(1-smoothstep(.02,.19+fwidth(bed),seam)));
     col=lerp(float3(.127,.145,.144),float3(.282,.235,.178),mass)*rock*(.65+.41*chips);
     float green=smoothstep(.47,.86,n.y*.59+mass*.41+chips*.12);
     float shelf=smoothstep(.12,.56,n.y)*smoothstep(.54,.89,.44*chips+.56*mass);
     col=lerp(col,float3(.088,.126,.065),green);
     col=lerp(col,float3(.101,.118,.070)*(.78+.36*chips),.38*shelf);
    }
    [branch] if(i.uv.y<0&&d<108){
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
    float3 c=(col*(.79+.35*tone)*(shade+.62*direct*main.color)+transmit)*R10Night();
    c=R146Day(c,p,n,d,.95);
    if(d<95 && p.x>1100)c=R160Receiver(c,p,n,col);
    if(k==36){
      float family=frac(round(dot(i.n.xz,i.ws.xz))/3)*3;
      float3 lamp=family<.5?float3(.041,.805,1):family<1.5?float3(1,.081,.285):float3(1,.342,.063);
      c+=lerp(float3(.33,.138,.03),lamp*2.16,_R171Night.x);
    }
    if(k==3||k==4||k==22||k==33||k==32)
     c+=_R171Night.x*(k==4?float3(1.3,.62,.14):k==32?float3(.42,.025,.063):float3(.023,.392,.54));
    return half4(MixFog(c,i.local.x),1);
   }
   ENDHLSL
  }
 }
}
