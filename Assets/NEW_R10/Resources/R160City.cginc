#ifndef R160_CITY_INCLUDED
#define R160_CITY_INCLUDED
#include "../Shaders/R160Light.hlsl"

// Distances are world metres. Reduce the active footprint continuously before
// dropping the interior layers. Nothing is derived from screen coordinates.
float R160Range(float d) {
 float reach=_R160Quality<.5?48:(_R160Quality<1.5?86:127);
 return 1-smoothstep(.57*reach,reach,d);
}
float R160Band(float x,float width,float aa){
 return 1-smoothstep(width-aa,width+aa,abs(x));
}
float R160Box(float2 p,float2 r,float aa){
 float2 q=abs(p)-r;
 return 1-smoothstep(-aa,aa,max(q.x,q.y));
}

// NEW R14.32. Rays start at the measured pane corners. The glass, the
// merchandise, the rear shelving and curtains stay at different depths.
float _R172CityLevel;
// R180. A single bounded ray through the measured glass intersects a side,
// floor, ceiling or rear wall. Different eye positions get different reveals.
// Use closed-form intersections rather than marching or rendering another view.
float3 R180Showcase(float2 q,float2 eye,float facing,float seed,float3 lamp,float aa,float level,float d){
    float night=_R171Night.x;
    float2 ray=-eye*float2(1.12,.62)/max(.22,facing);
    float2 hit=lerp(q,1-q,step(0,ray))/max(abs(ray),.0001);
    float t=min(1,min(hit.x,hit.y));
    float2 wall=saturate(q+ray*t);
    float3 dark=float3(.015,.026,.036);
    float3 base=lerp(float3(.098,.162,.174),float3(.35,.183,.076),step(.4,seed));
    float rim=smoothstep(.91,1,t);
    float endWall=smoothstep(.94-aa,1,wall.y);
    float floorTile=1-smoothstep(.012,.062+aa,wall.y);
    float3 c=base*(.38+.28*wall.y+.48*rim+.28*t);
    c+=lamp*(.12+.08*night)*endWall;
    c=lerp(c,base*.47+lamp*.12*t,floorTile);
    // Bright coves continue around the return. An oblique view reveals jamb ribs.
    float y=wall.y;
    float trunk=R160Band(frac(t*4)-.5,.06,min(.36,aa*4));
    c*=1-.31*trunk*(1-rim)*(1-endWall-floorTile);
    c+=lamp*R160Band(y-.869,.018,aa)*(.32+.59*night);
    float2 mid=q+ray*.32;
    float2 front=q+ray*.084;
    float3 frame=float3(.021,.031,.037);
    float2 h=mid-float2(.29+.44*seed,.712+.076*seed);
    float shade=R160Box(h,float2(.099-.58*h.y,.037),aa);
    float stringMask=R160Band(h.x,.007,aa)*smoothstep(.035,.053,h.y);
    float halo=saturate(1-length(h*float2(3.13,5.17)));
    c=lerp(c,frame,stringMask);
    c+=lamp*(shade*(.9+.76*night)+.42*halo*halo);
    [branch] if(level>.5 && d<87){
        // The distant and stereo variants omit the small display stock.
        float visible=rim*(1-smoothstep(50,87,d))*(1-smoothstep(.021,.065,aa));
        float2 shelf=wall*float2(6,4);
        float sku=R146Hash(floor(shelf)+seed*73);
        float2 pack=frac(shelf);
        float box=R160Box(pack-float2(.5,.28+.17*sku),float2(.345,.18+.17*sku),aa*4);
        float rail=R160Band(pack.y-.071,.057,aa*3);
        float3 pigment=lerp(float3(.034,.083,.096),float3(.61,.296,.091),sku);
        visible*=1-smoothstep(.61,.66,y);
        c=lerp(c,pigment,box*visible);
        c=lerp(c,dark,rail*visible);
    }
    #ifdef R181_STOCK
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
    // A small illuminated placard, or a wheel on an axle, behind the plinth.
    float2 badge=front-float2(.34+.42*seed,.428);
    badge.y*=1.65;
    float radius=length(badge);
    float roundel=R160Band(radius-.137,.029,aa*1.32);
    float card=R160Box(badge,float2(.14,.125),aa);
    float menu=step(.5,frac(seed*7.4));
    float bar=R160Band(badge.y,.025,aa);
    float mark=lerp(roundel,card,menu);
    c=lerp(c,lerp(dark,lamp*.76,bar),mark);
    #endif
    c=lerp(c,dark+.037*seed,1-smoothstep(.26-aa,.26+aa,front.y));
    c+=lamp*R160Band(front.y-.26,.014,aa)*(.36+.52*night);
    return c*(.74+.26*night);
}
float3 R172Room(float3 old,float3 n,float3 v,float2 q,float2 eye,float seed,float shop,float d){
    float level=_R172CityLevel;
    float end=level<.5?65:level<1.5?113:157;
    float near=1-smoothstep(.61*end,end,d);
    if(near<=0)return old;
    float facing=abs(dot(v,n));
    float aa=clamp((length(ddx(q))+length(ddy(q)))*.24,.003,.11);
    float type=frac(seed*17.321+.173);
    float warm=step(.25,type);
    float on=shop>.5?.86+.14*type:lerp(.09,.85+.15*type,step(.37,frac(seed*7.667)));
    float3 tungsten=lerp(float3(.27,.553,.80),float3(1,.59,.255),warm);
    float3 indirect=tungsten*(.068+.064*seed)+float3(.006,.017,.032);
    float3 frame=float3(.009,.019,.03);
    float2 ray=eye/(.52+.56*facing)*float2(.52,.28);
    float2 rear=q-ray;
    float2 mid=q-ray*.51;
    float2 front=q-ray*.16;
    float back=R160Box(rear-.5,.49,aa);
    float3 c=indirect*(1.49-.79*rear.y);
    // Grazing panes reveal the edge wall. A coloured return and a lit
    // ceiling give the room box depth, without exploding at corner views.
    float3 side=indirect*(.56+.32*saturate(rear.y));
    side+=tungsten*smoothstep(.88,1.12,rear.y)*.16;
    c=lerp(side,c,back);
    if(shop>.5){
      c=R180Showcase(q,eye,facing,seed,tungsten,aa,level,d);
    }else{
      float desk=R160Band(mid.y-.276,.022,aa);
      float screen=R160Box(mid-float2(.44+.18*type,.397),float2(.115,.086),aa);
      float3 colour=lerp(float3(.021,.082,.146),float3(.176,.334,.423),seed);
      c=lerp(c,colour,screen*.95);
      c=lerp(c,frame,saturate(desk+.84*(1-smoothstep(.19,.25,mid.y))));
      float edge=min(front.x,1-front.x);
      float curtain=1-smoothstep(.045+.17*seed,.079+.17*seed,edge);
      float rib=.68+.24*cos(56*front.x+type*11)*(1-smoothstep(.012,.058,aa));
      c=lerp(c,tungsten*(.108+.14*seed)*rib,curtain*.94);
      c+=tungsten*(.54*R160Box(mid-float2(.51,.784),float2(.255,.012),aa));
      if(level>1.5 && d<48){
       float blind=R160Band(frac(q.y*11)-.5,.183,aa*9);
       c*=1-blind*.31*smoothstep(.6+.21*seed,.72+.21*seed,q.y);
      }
    }
    float2 edge=min(q,1-q);
    float bevel=min(edge.x,edge.y);
    float stop=1-smoothstep(.014-aa,.026+aa,bevel);
    float glint=R160Band(bevel-.034,.005,aa);
    float3 room=lerp(c*on+old*(.124+.28*Pow4(1-facing)),frame,stop);
    room+=float3(.13,.198,.254)*glint*.36;
    return lerp(old,room,near*smoothstep(.031,.27,facing));
}

float3 R160Pane(float3 sky,float3 n,float3 v,float2 q,float2 eye,float seed,float shop,float d,float3 old){
 float near=R160Range(d);
 if(near<=0)return old;
 float aa=clamp((length(ddx(q))+length(ddy(q)))*.255,.002,.089);
 float facing=saturate(abs(dot(n,v)));
 // Three real depths in the reveal, with bounded displacement at grazing angles.
 float2 ray=eye/(.42+.79*facing);
 float2 wall=q-ray*float2(.39,.29);
 float2 counter=q-ray*float2(.142,.12);
 float lit=smoothstep(.13,.76,seed+shop*.21);
 float3 lamp=lerp(float3(.97,.52,.245),float3(1,.79,.505),frac(seed*13));
 float3 room=lerp(float3(.029,.058,.083),float3(.27,.149,.072),lit);
 room*=.71+.29*saturate(wall.y);
 float opening=R160Box(wall-.52,float2(.49,.48),aa);
 float shelf=R160Band(wall.y-.37,.024,aa)+R160Band(wall.y-.62,.018,aa);
 float upright=R160Band(wall.x-.19,.015,aa)+R160Band(wall.x-.78,.019,aa);
 room*=1-.56*saturate(shelf+upright);
 // A physical shade silhouette belongs only in a measured storefront.
 // Upper bands sit behind several different window spacings. Keep their
 // indirect light broad so that no projected fixture crosses a frame.
 float3 lampLight=lamp*(.39+.61*lit);
 if(shop>.5){
   float2 h=wall-float2(.32+.29*seed,.79-.11*seed);
   float shade=R160Box(h,float2(.106-.61*h.y,.034),aa);
   float cable=R160Band(h.x,.009,aa)*smoothstep(.024,.07,h.y);
   room*=1-.52*cable;
   room+=lampLight*(shade*.83+.37*saturate(1-length(h*float2(4.3,5.8))));
 }else{
   float2 delta=(wall-float2(.51,.63))*float2(1.26,1.05);
   float bounce=saturate(1-dot(delta,delta));
   room+=lampLight*(.082*bounce*bounce);
 }
 room=lerp(float3(.031,.044,.057)+.074*lit,room,opening*.92+.08);
 if(_R160Quality>.5){
   // Vary the shelf stock by window, and the low front display independently.
   float u=counter.x*6.0+seed*3;
   float cell=floor(u);
   float b=R146Hash(float2(cell,seed*87));
   float stock=R160Box(float2((frac(u)-.5)*.1667,counter.y-.255-.072*b),float2(.057,.039+.083*b),aa);
   float lip=R160Band(counter.y-.211,.027,aa);
   float3 pigment=lerp(float3(.045,.178,.174),float3(.43,.176,.063),b);
   room=lerp(room,pigment,shop*stock*.93);
   room=lerp(room,float3(.055,.031,.021),shop*saturate(lip+.89*(1-smoothstep(.11,.24,counter.y))));
   float fold=.5+.5*cos(32*counter.x+seed*5);
   float curtain=1-smoothstep(.09,.128+aa,counter.x-.19*seed);
   room=lerp(room,float3(.21,.213,.184)*(.62+.38*fold),curtain*(1-shop));
   if(_R160Quality>1.5 && d<48){
     float slat=R160Band(frac(q.y*14)-.5,.215,aa*12);
     room*=1-.31*slat*smoothstep(.67+.14*seed,.73+.14*seed,q.y)*(1-smoothstep(.012,.041,aa));
   }
 }
 float2 e=min(q,1-q);
 float frame=1-smoothstep(.013-aa,.028+aa,min(e.x,e.y));
 float glass=.107+.36*Pow4(1-facing);
 float3 c=room*(.56+.22*lit)+min(sky,1.45)*glass;
 c+=float3(.025,.051,.067)*(1-q.y);
 c*=1-.32*smoothstep(.66,.96,q.y);
 c=lerp(c,float3(.037,.054,.061)+.037*sky,frame*.86);
 return lerp(old,c,near*(.66+.28*shop));
}
float3 R160Wall(float3 c,float3 p,float3 n,float d,float type){
 float near=R160Range(d);
 float3 incoming=c;
 if(near>0 && type>.5){
   float3 view=normalize(GetCameraPositionWS()-p);
   float3 local=TransformWorldToObject(p);
   float2 wall=float2(dot(p,float3(-n.z,0,n.x)),p.y);
   float seed=R146Hash(floor(TransformObjectToWorld(float3(0,0,0)).xz*.5));
   // R05 shop fronts have three recessed panels. Restrict the display to
   // the clear surface behind the existing mullions, door handles and canopy.
   if(type==1 && local.y>.16 && local.y<2.94 && abs(local.x)<3.795 && local.z<-.545){
     float width=abs(local.x)<1.46?2.82:2.21;
     float center=abs(local.x)<1.46?0:sign(local.x)*2.68;
     float2 q=float2((local.x-center)/width+.5,(local.y-.155)/2.87);
     if(min(q.x,1-q.x)>0){
       float3 eye=TransformWorldToObjectDir(view);
       c=R160Pane(R10Env(reflect(-view,n),2.49),n,view,saturate(q),eye.xy,frac(seed+.22*center),1,d,c);
       float hoodShade=smoothstep(.68,.95,q.y);
       float seamShade=1-smoothstep(.01,.12,min(q.x,1-q.x));
       c*=1-near*(.33*hoodShade+.14*seamShade);
       float2 tint=q-float2(.5,.62);
       float stripeMark=R160Band(tint.y,.008,max(.001,fwidth(q.y)*.45));
       c=lerp(c,float3(.78,.593,.358),stripeMark*.55*near);
     }
   }
   if(type==2 && abs(n.y)<.25){
     float2 cell=wall/float2(2.38,3.55);
     float2 q=frac(cell);
     float bias=R146Hash(floor(cell));
     float2 eye=float2(dot(view,float3(-n.z,0,n.x)),view.y);
     c=R160Pane(R10Env(reflect(-view,n),2.49),n,view,q,eye,bias,0,d,c);
   }
   if(type==3 && abs(n.y)<.24){
     // Restrict sky tint and the reflected skyline to the blue glass of
     // the source atlases. Mortar, painted keylines and shop signs stay intact.
     float mask=smoothstep(.006,.048,c.b-c.r)*smoothstep(.002,.022,c.g-c.r);
     mask*=1-smoothstep(.27,.44,c.r);
     if(mask>.025){
       float3 r=reflect(-view,n);
       float3 sky=R10Env(r,2.73);
       float curtain=R146Hash(floor(wall/float2(1.64,2.91)));
       float blind=1-smoothstep(.055,.133,abs(frac(wall.y*.88)-.50));
       c=lerp(c,c*(.53+.31*curtain)+sky*.15+float3(.15,.095,.043)*blind*curtain,near*mask);
     }
     float trim=1-smoothstep(.012,.047+fwidth(wall.y),abs(frac((p.y-2.79)/3.39)-.5));
     c*=1-.072*trim*near;
   }
   if(type==4 && n.y>.7){
      float2 uv=p.xz/float2(1.205,.593);
      uv.x+=.5*step(.5,frac(uv.y*.5));
      float grain=R146Noise(uv*7.25);
      float2 aa=min(.35,fwidth(uv));
      float2 joint=1-smoothstep(.013-aa,.023+aa,abs(frac(uv+.5)-.5));
      float variation=R146Hash(floor(uv))-.5;
      c*=1+near*(.151*(grain-.5)+.11*variation-.23*max(joint.x,joint.y));
   }
 }
 if(d<95)c=R160Receiver(c,p,n,incoming);
 return c;
}
#endif
