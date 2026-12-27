from pathlib import Path
import sys
src=Path(sys.argv[1])/'NEW_R10'
dst=Path(__file__).resolve().parents[1]/'Assets/NEW_R10'
def read(f):return (src/f).read_text('utf-8-sig')
def write(f,s):(dst/f).write_bytes(s.rstrip().encode()+b'\n')
f='Runtime/R172City.cs'
s=read(f).replace('int kerbs,drains;', 'int kerbs,drains;\n        static int boxes,seats;')
s=s.replace('Blades=Upper=Shops=', 'boxes=seats=Blades=Upper=Shops=')
a=s.index('            int countBlades=')
b=s.index('            if(limit>',a)
s=s[:a]+'''            // R180. The importer groups each doorway with its own display panes.
            // Only furnish the fixed outer panes. Never occupy the door clearance.
            int countBlades=0,boxesHere=0,seatsHere=0;
            const int leaves=14;
            byte[] furnishing=null;
            if(!high){
                furnishing=new byte[windows];
                Vector3 entry=Vector3.zero;
                int slot=0;
                for(int j=0;j+3<v.Length;j++){
                    if((int)u[j].x!=26)continue;
                    var centre=(v[j]+v[j+2])*.5f;
                    if(Mathf.Abs(v[j].y-v[j+2].y)<1.86f){
                        countBlades++;entry=centre;
                    }else{
                        float offset=(centre-entry).sqrMagnitude;
                        if(!ClearFrontage(entry)){slot++;j+=3;continue;}
                        if(offset>8.27f&&offset<8.77f){
                            furnishing[slot]=1;boxesHere++;
                        }else if(offset>3.7f&&offset<4.1f){
                            furnishing[slot]=2;seatsHere++;
                        }
                    }
                    slot++;j+=3;
                }
            }
            profiles+=countBlades*9+seatsHere*3+boxesHere*2;
            int nv=v.Length,limit=nv+profiles*8+boxesHere*leaves*4;
''' +s[b:]
s=s.replace('nt+profiles*faces.Length','nt+profiles*faces.Length+boxesHere*leaves*6').replace('int at=nv;','int at=nv,pane=0;')
a=s.index('                    Rail(top,')
s=s[:a]+'''                    byte fixture=furnishing[pane++];
                    if(fixture!=0){
                        // Measured pavement datum is shared by these street tiles.
                        Vector3 ground=middle+face*.032f;ground.y=2.789f;
                        Vector3 up=Vector3.up;
                        if(fixture==2){
                            Rail(ground+up*.426f,side*.399f,up*.042f,face,.36f,20.68f);
                            for(int sign=-1;sign<=1;sign+=2)
                                Rail(ground+up*.194f+side*(sign*.286f)+face*.048f,side*.033f,up*.194f,face,.27f,38+style);
                        }else{
                            Rail(ground+up*.183f,side*.318f,up*.183f,face,.328f,20.26f);
                            Rail(ground+up*.363f,side*.336f,up*.028f,face,.344f,38+style);
                            // Two-sided folded lanceolate leaves with an opaque silhouette.
                            // Root, left shoulder, crown and right shoulder form each blade.
                            for(int l=0;l<leaves;l++){
                                float azimuth=l*2.4f+style*6;
                                float x=Mathf.Cos(azimuth),z=Mathf.Sin(azimuth);
                                float growth=Mathf.Repeat(style*3+l*.391f,1);
                                var root=ground+up*.386f+face*.176f+side*((l%3-1)*.171f);
                                var span=(side*z-face*x)*(.037f+.026f*growth);
                                var lean=(side*x+face*z)*(.139f-.079f*growth);
                                var riseLeaf=up*(.165f+.228f*growth);
                                var shoulder=root+riseLeaf*.56f+lean*.30f;
                                int start=at;
                                v[at]=root;v[at+1]=shoulder-span;
                                v[at+2]=root+riseLeaf+lean;v[at+3]=shoulder+span;
                                var normal=(up*.59f-side*x-face*z).normalized;
                                float leaf=(style<.43f?9:7)+.15f+.32f*growth;
                                for(int r=0;r<4;r++){
                                    n[at]=normal;
                                    u[at++]=new Vector2(leaf+(r==2?.47f:r==0?0:.21f),0);
                                }
                                index[nt++]=start;index[nt++]=start+1;index[nt++]=start+2;
                                index[nt++]=start;index[nt++]=start+2;index[nt++]=start+3;
                            }
                        }
                    }
''' +s[a:]
s=s.replace('DetailTriangles+=profiles*faces.Length/3;', '''boxes+=boxesHere;seats+=seatsHere;
            DetailTriangles+=profiles*faces.Length/3+boxesHere*leaves*2;''')
s=s.replace('            Debug.Log($"R179 kerbs=', '''            Debug.Log($"R180 planters={boxes} benches={seats} leafBlades={boxes*14} furnishingTriangles={48*boxes+30*seats}");
            Debug.Log($"R179 kerbs=''')
import runpy
doors=runpy.run_path(str(Path(__file__).with_name('verify180.py')))['doors']
cases=''.join(f'                case {x}*10000+{z}:\\n' for x,z in doors).replace('\\n','\n')
s=s.replace('        static void Fit(', '''        // R180. Occupancy survey baked by verify180.py. Only known clear
        // entries get street furniture. Door locations in 10 cm units.
        static bool ClearFrontage(Vector3 c){
            switch(Mathf.RoundToInt(c.x*10)*10000+Mathf.RoundToInt(c.z*10)){
''' +cases+'''                    return true;
                default:return false;
            }
        }
        static void Fit(''')
write(f,s)
f='Resources/R160City.cginc'
s=read(f)
a=s.index('float3 R172Room(')
b=s.index('    if(shop>.5){',a)
e=s.index('      float desk=',b)
s=s[:b]+'''    if(shop>.5){
      c=R180Showcase(q,eye,facing,seed,tungsten,aa,level,d);
    }else{
'''+s[e:]
s=s[:a]+'''// R180. A single bounded ray through the measured glass intersects a side,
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
    c=lerp(c,dark+.037*seed,1-smoothstep(.26-aa,.26+aa,front.y));
    c+=lamp*R160Band(front.y-.26,.014,aa)*(.36+.52*night);
    return c*(.74+.26*night);
}
''' +s[a:]
write(f,s)
f='Resources/R10Street.shader'
s=read(f)
a=s.index('     // At night R172Room')
b=s.index('     bool furnished=',a)
s=s[:a]+'''     // R180. Ground-floor panes use one interior in both light regimes.
     // Keep the real reflection and the headlight contribution on the glass.
     [branch] if(i.uv.y>.5 && p.y<7 && abs(n.y)<.24){
       float2 eye=float2(dot(v.xz,float2(-n.z,n.x)),v.y);
       float3 old=lerp(c0,c0*.36+float3(.033,.044,.062),_R171Night.x);
       float3 pane=R172Room(old,n,v,i.local.yz,eye,tone,1,d);
       pane+=min(sky,1.4)*(.077+.14*edge*edge)*R160Range(d);
       if(d<95)pane=R160Receiver(pane,p,n,interior);
       return half4(MixFog(pane,i.local.x),1);
     }
''' +s[b:]
a=s.index('      [branch] if(i.uv.y>.5 && high<.5')
b=s.index('     if(d<95)c0=',a)
s=s[:a]+'''     }
''' +s[b:]
s=s.replace('R172Room(c0,n,v,i.local.yz,eye,tone,1-step(7,p.y),d)','R172Room(c0,n,v,i.local.yz,eye,tone,0,d)')
write(f,s)
