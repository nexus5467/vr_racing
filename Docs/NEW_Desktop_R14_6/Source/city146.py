"""NEW R14.6 — frontages mounted on sampled street-facing planes.
city146.json contains XYZ at the deck, outward normal, road index, measured
setback, blank-frontage marker, view score narrow-footprint flag and stable design index.
All dimensions are metres. Use one group callback per small object assembly.
"""
from pathlib import Path
import json,copy
import numpy as np
import outdoor
from outdoor import Y,unit,stats

# Hand-set 5 by 7 lettering. Horizontal runs use a single front face.
glyphs={
 'A':'0e11111f111111','B':'1e11111e11111e','C':'0f10101010100f',
 'D':'1e11111111111e','E':'1f10101e10101f','F':'1f10101e101010',
 'G':'0e11101711110f','H':'1111111f111111','I':'1f04040404041f',
 'K':'11121418141211','L':'1010101010101f','M':'111b1515111111',
 'N':'11191513111111','O':'0e11111111110e','P':'1e11111e101010',
 'R':'1e11111e141211','S':'0f10100e01011e','T':'1f040404040404',
 'U':'1111111111110e','V':'11111111110a04','W':'11111115151b11',
 'Y':'11110a04040404','0':'0e11131519110e','1':'040c040404040e',
 '2':'0e11010204081f','3':'1e01010601011e','4':'02060a121f0202',
 '5':'1f101e0101110e','6':'0e10101e11110e','7':'1f010204080808',
 '8':'0e11110e11110e','9':'0e11110f01010e'}
CREAM,NAVY,WINE,JADE,BRICK,PLASTER,LAMP=30.51,31.45,32.53,33.49,34.47,35.54,36.42
DARK,IRON,EDGE,WOOD=0.52,2.42,12.46,20.45
shops=[('CAFE',WINE,BRICK),('BIKE',NAVY,PLASTER),('BLOOM',JADE,PLASTER),
       ('DELI',WINE,PLASTER),('MARKET',JADE,BRICK),('BAKE',NAVY,BRICK)]

class Front:
    def __init__(self,callback,row,index):
        point,n,self.station,self.recess,self.blank,self.score=row[:6]
        self.origin=np.array(point)
        self.n=unit(np.array(n))
        self.u=np.cross(self.n,Y)
        self.basis=(self.u,Y,-self.n)
        self.small=bool(row[6])
        self.group=callback
        self.j=index
        self.g=None

        self.theme=(self.station//13+index*5)%6
        self.name,self.col,self.wall=shops[self.theme]
        self.w=2.49 if self.small else 4.46
        self.begin()

    def begin(self):
        self.g=self.group(5,self.origin)
    def at(self,x,y,z):
        return self.origin+x*self.u+y*Y+z*self.n
    def box(self,x,y,z,w,h,d,c):
        self.g.box(self.at(x,y,z),w,h,d,c,self.basis)
    def rod(self,a,b,r,c=IRON,n=6):
        self.g.branch([self.at(*a),self.at(*b)],[r,r],c,n)
    def panel(self,x,y,z,w,h,c):
        a=x-w*.5
        b=x+w*.5
        self.g.face([self.at(a,y-h*.5,z),self.at(a,y+h*.5,z),
                     self.at(b,y+h*.5,z),self.at(b,y-h*.5,z)],c)

    def label(self,word,x,y,z,size,c):
        start=x-(6*len(word)-1)*size*.5
        for char in word:
            for j,row in enumerate(bytes.fromhex(glyphs[char])):
                run=0
                for k in range(6):
                    if k<5 and row&(16>>k):
                        run+=1
                    elif run:
                        self.panel(start+(k-run*.5)*size,y+(3-j)*size,z,size*run,size,c)
                        run=0
            start+=6*size

    def stone(self,reach):
        # Raised apron, back lip penetrating the real wall, recessed skirt and end reveals.
        w=self.w
        self.box(0,.016,reach*.45,w+.24,.11,reach*1.1,15.4)
        self.box(0,.009,reach,w+.23,.116,.074,18.17)
        for k in range(-1,2):
            self.panel(w*.317*k,.036,reach+.038,.016,.061,DARK)
        self.box(0,.124,.028,w+.09,.115,.43,18.65)
        stats['R146 aprons']+=1

    def entrance(self):
        w=self.w
        b=self.box
        deep=.13+self.recess
        b(0,1.648,.032-deep*.5,w,3.318,deep,self.wall)
        for s in [-1,1]:
            x=s*(w*.5-.096)
            b(x,1.61,.076,.188,3.12,.169,self.wall)
            b(x,.368,.094,.218,.473,.223,18.48)
            b(x,2.85,.10,.235,.135,.262,18.67)
        b(0,3.286,.062,w+.16,.149,.412,18.59)
        b(0,3.182,.094,w+.09,.072,.308,IRON)
        b(0,1.53,.042,w-.34,2.65,.054,DARK)
        # Offset the door closer to the approach from the driver's side of the block.
        door=(1 if self.j%2 else -1)
        x=door*(w*.5-.808)
        b(x,1.327,.087,1.137,2.439,.097,WOOD if self.j%3 else self.col)
        self.panel(x,1.514,.138,.954,1.784,26.18+.19*(self.j%4))
        b(x,2.182,.15,.98,.046,.041,IRON)
        b(x,.413,.14,.944,.274,.049,self.col)
        for y in (.967,1.307):
            b(x-door*.365,y,.191,.03,.028,.091,EDGE)
        self.rod((x-door*.365,.947,.228),(x-door*.365,1.335,.228),.019,23.54)
        count=1 if self.small else 3
        wide=(w-1.658)/count
        for k in range(count):
            xx=door*(-w*.5+.269+(k+.5)*wide)
            b(xx,1.489,.088,wide,2.064,.084,IRON)
            self.panel(xx,1.457,.134,wide-.077,1.93,26.13+.19*((k+self.j)%4))
            b(xx,2.129,.143,wide,.055,.051,WOOD)
            b(xx,.528,.127,wide,.073,.211,18.56)
            if not self.small and self.theme in [2,3,4]:
                for j in range(3):
                    b(xx,2.231+.08*j,.15,wide-.02,.036,.048,WOOD)
        b(0,2.862,.151,w-.31,.484,.238,self.col)
        b(0,3.113,.171,w-.29,.04,.259,23.63)
        if self.small:
            self.label(str(10+self.station%83),0,2.864,.274,.035,CREAM)
            for side in (-1,1):
                self.panel(side*.641,2.86,.275,.56,.022,23.61)
        else:
            self.label(self.name,0,2.892,.279,.047,LAMP)
            for side in (-1,1):
                self.panel(side*1.47,2.887,.28,.66,.019,CREAM)
        stats['R146 portals']+=1

    def shade(self):
        self.begin()
        w=self.w-.19
        cant=.61 if self.small else 1.395
        stripes=7 if self.small else 13
        low=2.34
        for j in range(stripes):
            x1=w*(j/stripes-.5)
            x2=x1+w/stripes
            c=self.col if (j%2==0 or self.j%3==0) else CREAM
            a=self.at(x1,2.61,.17);b=self.at(x2,2.61,.17)
            d=self.at(x1,low,cant);e=self.at(x2,low,cant)
            self.g.face([a,b,e,d],c)
            # Cut hem and a fine contrasting binding below the fall.
            length=.142 if self.j%3==0 else .112
            self.g.face([d,e,e-length*Y,e-Y*(length+.044)-(e-d)*.5,d-length*Y],c)
        self.box(0,low-.03,cant+.006,w,.02,.017,23.66)
        for s in [-1,1]:
            x=s*(w*.5-.093)
            self.rod((x,2.14,.117),(x,low-.021,cant-.017),.026,IRON)
            self.rod((x,2.60,.15),(x,low-.01,cant),.021,IRON)
        stats['R146 fabric canopies']+=1

    def bike(self,x,z):
        self.begin()
        # Leaned city bicycle with fork, chain stay, saddle and front wheel basket.
        def spoke(a,b,r=.018,c=WINE):
            self.rod((x+a[0],a[1],z),(x+b[0],b[1],z),r,c,5)
        for side in [-1,1]:
            center=(side*.529,.418)
            xx=x+center[0]
            # Ring in the façade plane with the rim facing the street.
            angles=np.arange(17)*np.pi/8
            for radius,thick,c in [(.318,.029,DARK),(.288,.011,EDGE)]:
                for k in range(16):
                    a,b=angles[k:k+2]
                    self.g.face([self.at(xx+r*np.cos(ang),.418+r*np.sin(ang),z+.02)
                        for r,ang in [(radius-thick,a),(radius-thick,b),(radius+thick,b),(radius+thick,a)]],c)
            for ang in angles[:8:2]:
                v=.278*np.array([np.cos(ang),np.sin(ang)])
                spoke(np.array(center)-v,np.array(center)+v,.006,EDGE)
            self.box(xx,.42,z,.057,.054,.126,IRON)
        chain=(-.081,.382);steer=(.356,.848);seat=(-.203,.838)
        for a,b in [((.529,.418),steer),(chain,steer),(seat,steer),(seat,chain),
                    ((-.529,.418),seat),((-.529,.418),chain),(steer,(.335,1.034))]:
            spoke(a,b,.024,self.col if self.col!=NAVY else 17.52)
        self.box(x-.202,.861,z,.226,.058,.131,IRON)
        self.box(x+.335,1.034,z,.044,.035,.431,WOOD)
        self.box(x+.568,.897,z,.272,.194,.152,20.35)
        self.box(x+.568,.993,z,.297,.031,.177,IRON)
        self.rod((x-.098,.405,z),(x-.109,.068,z+.19),.019)
        stats['R146 bicycles']+=1

    def cafe(self,x,z):
        self.begin()
        p=self.at(x,.073,z)
        self.g.branch([p,p+.072*Y,p+.114*Y],[.214,.192,.041],IRON,9)
        self.rod((x,.166,z),(x,.82,z),.043)
        self.g.branch([p+.741*Y,p+.782*Y],[.396,.398],WOOD,14)
        self.g.branch([p+.778*Y,p+.813*Y],[.38,.381],23.57,14)
        for s in [-1,1]:
            a=x+s*.714
            self.box(a,.519,z,.411,.072,.392,WOOD)
            for side in [-1,1]:
                self.box(a,.275,z+side*.145,.298,.452,.037,IRON)
            self.box(a+s*.18,.762,z,.044,.478,.371,self.col)
        self.box(x,.944,z,.139,.123,.128,CREAM)
        stats['R146 pavement tables']+=1
    def planter(self,x,z,width=.81,fruit=False):
        self.begin()
        b=self.box
        b(x,.311,z,width,.451,.521,WOOD if fruit else 18.67)
        b(x,.104,z,width-.05,.097,.461,IRON)
        b(x,.548,z,width+.052,.074,.552,WOOD if fruit else self.col)
        b(x,.584,z,width-.061,.034,.471,16.31)
        if fruit:
            for h in (.197,.306,.421):b(x,h,z+.272,width,.037,.027,16.48)
            for i in range(5):
                for k in (-1,1):
                    q=self.at(x+(i-2)*width*.18,.648+.037*(i%2),z+k*.096)
                    self.g.lobe(q,[.11,.109,.109],17 if (i+int(k))%3 else 9,6,4)
        else:
            for i in range(4):
                q=self.at(x+(i-1.5)*width*.23,.67+.05*(i%2),z)
                self.g.lobe(q,[width*.235,.283,.259],11 if i%2 else 21,7,5)
                for s in (-1,1):
                    self.g.lobe(q+self.n*s*.144+Y*.2,[.063,.077,.072],17 if self.j%2 else 9,5,3)
        stats['R146 provisions' if fruit else 'R146 planters']+=1

    def blades(self):
        self.begin()
        side=1 if self.j%2 else -1
        x=side*(self.w*.5-.242)
        # Brackets attach to the outer edge of the lintel above the pedestrian clear zone.
        self.box(x,2.95,.35,.061,.48,.317,IRON)
        self.box(x,3.26,.79,.081,.087,1.13,IRON)
        for z in (.834,1.189):self.box(x,3.135,z,.031,.251,.034,IRON)
        self.box(x,2.789,1.01,.134,.637,.66,self.col)
        self.box(x,2.789,1.01,.148,.539,.568,CREAM)
        # Directional sign silhouette, visible from both ends of the street.
        if self.theme in (0,5,3):
            self.box(x,2.754,.976,.17,.193,.211,self.col)
            self.box(x,2.649,.996,.176,.038,.381,self.col)
            for dz in [-.063,.063]:self.box(x,2.94,.975+dz,.162,.082,.024,self.col)
            for dz,dy,w,h in [(1.166,2.77,.029,.104),(1.123,2.828,.103,.029),(1.123,2.712,.103,.029)]:
                self.box(x,dy,dz,.17,h,w,self.col)
        else:
            for dz in [-.115,.115]:
                self.box(x,2.79,1.01+dz,.175,.286,.047,self.col)
            self.box(x,2.789,1.01,.182,.047,.294,self.col)
        stats['R146 blade signs']+=1

    def light(self,s):
        x=s*(self.w*.5-.212)
        b=self.box
        b(x,2.076,.153,.091,.327,.192,IRON)
        b(x,2.16,.296,.066,.055,.334,IRON)
        b(x,2.09,.411,.222,.069,.211,IRON)
        b(x,1.968,.411,.164,.187,.153,LAMP)
        b(x,1.839,.411,.20,.077,.19,IRON)

    def put(self):
        sign=1 if self.j%2 else -1
        reach=.85 if self.small else (1.81 if self.theme in [0,3,5] else 1.26)
        self.stone(reach)
        if not self.blank:
            self.planter(.642*sign,.509,.736)
            return
        self.entrance()
        self.begin()
        if not self.small:
            if self.theme in (0,2,3,4,5):self.shade()
            if self.theme in (0,1,2,5):self.blades()
            for s in (-1,1):self.light(s)
            if self.theme in (0,3,5):
                self.cafe(-sign*.774,1.135)
                self.planter(sign*2.093,.661,.412)
            elif self.theme==1:
                self.bike(-sign*.712,.841)
            else:
                self.planter(-sign*.2,.728,1.056,self.theme==4)
                self.planter(-sign*1.429,.728,1.052)
        else:
            self.light(-sign)
            if self.j%3==0:self.shade()
            self.planter(-sign*.55,.519,.692)

def build(group):
    # Restore the caller's RNG sequence even if a later group fails validation.
    old=copy.deepcopy(outdoor.rng.bit_generator.state)
    outdoor.rng.bit_generator.state=np.random.default_rng(146159).bit_generator.state
    try:
        rows=json.loads(Path(__file__).with_name('city146.json').read_text('utf8'))
        for row in rows:Front(group,row,row[7]).put()
    finally:outdoor.rng.bit_generator.state=old

if __name__=='__main__':
    from scipy.spatial import cKDTree
    from collections import Counter
    bins={}
    def batch(k,p):
        bucket=bins.setdefault((k,int(p[0]//100),int(p[2]//100)),[])
        if not bucket or len(bucket[-1].vertices)>61000:bucket.append(outdoor.Mesh())
        return bucket[-1]
    build(batch)
    meshes=[g for vs in bins.values() for g in vs if g.vertices]
    points=np.vstack([m.vertices for m in meshes])
    road=np.loadtxt(Path(__file__).with_name('right.csv'),delimiter=',')
    road=road[road[:,0]==0]
    d,i=cKDTree(road[:,[1,3]]).query(points[:,[0,2]])
    assert np.isfinite(points).all()
    assert d.min()>11.5 and min(d-.5*road[i,4])>1.35
    for m in meshes:
        t=np.asarray(m.triangles)
        assert t.max()<len(m.vertices)<65536
        a,b,c=np.asarray(m.vertices)[t,:3].transpose(1,0,2)
        assert np.linalg.norm(np.cross(b-a,c-a),axis=1).min()>1e-8
    print('Stats',dict(stats))
    print('Groups, vertices, triangles, maximum vertex count',len(meshes),len(points),sum(len(m.triangles) for m in meshes),max(len(g.vertices) for g in meshes))
    print('Minimum centreline and pavement margin in m',d.min(),min(d-.5*road[i,4]))
