"""Driver-visible trim. The profiles reference the original inner roof skin and glass returns in mm."""
from forms import *
from scipy.interpolate import PchipInterpolator

patterns=json.loads(Path(__file__).with_name('tailor.json').read_text('utf8'))
# Inner lower flange Y, Z, half span, fall and setback across the arch,
# rise per 100 mm towards the back, usable headliner length.
roof={
 0:(1190,-159,566,36,-57,20,38),
 1:(1267,-85,535,32,40,26,346),
 3:(1268,87,566,44,59,31,229),
 4:(1033,99,461,24,55,15,213),
 6:(1355,96,454,36,31,34,430),
 7:(1316,1,533,38,26,30,330),
 9:(1161,13,509,31,35,23,473),
 10:(1033,99,461,24,55,15,213),
 12:(1161,13,509,31,35,23,473),
 13:(1285,150,503,24,-47,4,87),
 15:(1257,247,523,17,-54,12,99),
 17:(1491,491,509,8,-25,19,355)}
sport={4,7,10,12,13,15}
def pillar(g,i,side):
    pts=np.array(patterns[str(i)]['left' if side<0 else 'right'])
    pts[:,0]*=side
    pts=pts[pts[:,0].argmax():]
    q=g.at(O,ax(side*X,Y,Z))
    lens=np.r_[0,np.cumsum(np.linalg.norm(np.diff(pts,axis=0),axis=1))]
    line=PchipInterpolator(lens,pts,axis=0)(np.linspace(.04*lens[-1],lens[-1],29))
    tangent=norm(np.gradient(line,axis=0))
    n=norm(np.cross(tangent,X));u=np.cross(n,tangent)
    # Project inboard along the normal, following the existing glass return.
    # The blade on either side stays beyond the rubber edge of the windscreen.
    depth,width,incline,base={
      0:(53,48,.32,2),13:(40,37,.22,-3),15:(50,55,.36,0),
      17:(38,56,.42,-7),6:(37,53,.51,1),4:(35,53,.33,1),10:(35,53,.33,1)
    }.get(i,(35,58,.393,1))
    span=np.linspace(0,1,len(line))
    width=width*(.91+.13*(1-span)**2+.125*span**4)
    def trace(x,y):
        d=base+x*width
        h=depth+incline*d+y
        return line+u*d[:,None]+n*h[:,None]
    section=[(.035,-22),(.92,-22),(1,-18),(1,-6),(.985,-3),(.935,-1),
             (.82,.1),(.56,.28),(.27,.15),(.14,0),(.05,-1.3),(0,-4),(0,-17)]
    q.loft(np.stack([trace(a,b) for a,b in section],axis=1),Velvet if i not in (1,9,17) else Hide)
    q.sweep(trace(.035,-5),4.6,Black,8,hint=X)
    q.sweep(trace(.186,.22),.91,Stitch if i in (1,3,9) else Edge,6,hint=X)
    q.sweep(trace(.89,-.35),1.6,Rim,7,hint=X)
    q.sweep(trace(.78,.06),1.03,Accent if i in sport else Edge,6,hint=X)
    if i in (13,15,17):
        for k in (8,22):
            point=trace(.5,.2)[k]
            out=norm(n[k]-incline*u[k])
            a=q.at(point+out*1.4,ax(tangent[k],norm(np.cross(-out,tangent[k])),-out))
            a.button(O,6.8,4,Rim,16)
            a.washer(-Z*.23,5,2,1,Edge,16)
            a.button(-Z*.4,3,2,Black,6)

def shade(g,i,w,h,side):
    # The liner lies in XY, -Z faces the occupant. Body coordinates are mapped below.
    aft=36 if i in (3,4,10) else 66
    width=min(w*.65,w-153)
    x=(width*.5+112)*side
    a=g.at((x,-h*.49-aft,-12),ax(X*side,Y,Z))
    cover=Hide if i in (1,3,9) else Velvet
    a.slab(O,width,h,20,cover,23,7,6)
    a.rim(-Z*.62,width-19,h-19,15,4,1.2,Stitch if i in (1,9) else Edge,5)
    if i not in sport:
        a.slab((4,1,-6),width*.56,h*.59,9,Rim,13,3,4)
        a.slab((4,1,-7.8),width*.56-8,h*.59-8,10,cover,10,2,5)
        a.slab((4,-h*.24,-9),42,7,6,Edge,3,1,3)
    else:
        a.slab((0,0,-1.8),width*.66,13,7,Rim,6,1.7)
        for k in (-12,0,12):
            a.at((k,0,-2.25),rz(-.32)).slab(O,6,11,5,Accent,2,.7)
    for s in (-1,1):
        p=a.at((s*(width*.5-29),h*.5,1.2))
        p.slab(O,35,19,22,Rim,8,3,4)
        p.bar((-13,0,0),(13,0,0),4.1,Edge,10)
        p.bar((-7,0,0),(7,0,0),5,Black,12)
    # Folded overlap at the visor tip.
    a.slab((0,-h*.5+6,-1.5),64,13,9,Rim,6,1.8,3)
def dome(g,i):
    a=g.at((0,-99,-13))
    a.slab(O,166,82,31,Rim,26,7,5)
    a.rim(-Z*.52,153,68,19,3,1.8,Edge,5)
    for sign in (-1,1):
        s=a.at((sign*47,1,-1.8))
        s.slab(O,46,40,11,Black,13,3,4)
        s.slab(-Z*2,39,33,9,Metal,10,2,4)
        for j in range(5):
            s.slab(((j-2)*5,0,-2.54),1.74,24-abs(j-2)*2,4,Edge,.8,.3,1)
        s.slab((-34*sign,0,-1.25),15,27,7,Edge,6,1)
        s.slab((-34*sign,-5,-1.7),7,2,3,White,.8,.3,1)
def draw(g,i):
    if i not in roof:return
    for side in (-1,1):pillar(g,i,side)
    y,z,W,drop,skew,rise,D=roof[i]
    # Tuck the rear return behind the driver's eyeline. Thickness follows
    # the roof rake sampled above the front seats, including the side drop.
    depth0=D
    if i in (1,6,9,12):D+=185
    def project(p):
        x,row,h=p.T
        s=(x/W)**2
        head=y-drop*s-row*rise*.01-row**2*.000205
        if i in (1,6,9,12):
            margin={1:[0,2,3,4,5,7,15,25,36,46,56,64],
                    6:[4,5,5,6,7,8,12,18,23,28,32,39],
                    9:[1,2,3,4,6,9,15,24,34,43,50,57]}
            offset=PchipInterpolator(np.linspace(0,depth0+185,12),margin[9 if i==12 else i])
            head-=offset(np.clip(-row,0,depth0+185))
            if i==6:head-=s**3*(5+19*np.clip((-row-160)/300,0,1))
        return np.c_[x,head+h,z+row+s*skew]
    # Closed cross sections. Front edge is rolled back under the glass seal.
    x=np.linspace(-W,W,37)
    def line(row,h=0):
        return project(np.c_[x,x*0+row,x*0+h])
    profile=[(-D+5,0),(-D+2,1),(-D,4),(-D,13),(-D+4,16),(-8,15),
             (-2,14),(1,13),(1,7),(-1,3),(-3,1),(-7,0)]
    profile.extend([(-r,0) for r in np.linspace(11,D-9,18 if i in (1,6,9,12) else 8)])
    g.loft(np.stack([line(r,d*(.36 if i==0 else 1)) for r,d in profile],axis=1),Velvet)
    g.sweep(line(-4,2),2.7,Black,8,hint=Y)
    g.sweep(line(-10,.16),1.31,Hide if i in (1,9) else Edge,6,hint=Y)
    g.sweep(line(-15,.11),.85,Stitch,6,hint=Y)
    if i==0:return
    g.sweep(line(-D+12,-.2),1.86,Rim,7,hint=Y)
    local=Tool()
    if i not in (13,15):
        for side in (-1,1):shade(local,i,W,92 if i in (3,4,10) else 117,side)
        dome(local,i)
    else:
        # Short racing headers keep both occupants' headroom open.
        for side in (-1,1):
            s=local.at((side*W*.65,-D*.55,-3))
            s.slab(O,W*.51,36,11,Carbon,14,4,4)
            for dx in [-88,88]:bolt(s,(dx,0,-1),4)
            for k in (-1,0,1):s.at((k*10,0,-.6),rz(-.33)).slab(O,5,17,4,Accent,2,.7)
    # X,Z,Y has negative determinant. Flip the winding once.
    for p,f,m in zip(local.b.v,local.b.f,local.b.mt):
        coords=project(p)
        g.b.save(coords@g.R.T+g.t,(f[:,::-1] if np.linalg.det(g.R)>0 else f)-f.min(),m[0])
if __name__=='__main__':
    for i in roof:
        g=Tool();draw(g,i);v,t,n,m=g.b.finish()
        pairs=np.sort(np.stack([t,np.roll(t,1,axis=1)],axis=2).reshape(-1,2),axis=1)
        _,counts=np.unique(pairs,axis=0,return_counts=True)
        assert counts.min()==counts.max()==2
        print(i,len(v),len(t))
