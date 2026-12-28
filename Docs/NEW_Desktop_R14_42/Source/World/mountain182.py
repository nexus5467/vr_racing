"""NEW R14.42. Append rooted detail to R160 tiles, preserving the old vertex and index prefixes.
python mountain182.py PREVIOUS_R160Highlands.bytes OUT_DIRECTORY
Requires NumPy and SciPy. Run with assertions enabled. All positions in metres.
"""
from pathlib import Path
import numpy as np,math,struct,hashlib,sys,io,json
from scipy.spatial import cKDTree
from collections import Counter
source=Path(__file__).resolve().parent
survey=np.load(source/'survey182.npz')
route=survey['route'].astype(float)
Y=np.array([0.,1.,0.])
rng=np.random.default_rng(1193182)
U=rng.uniform
def unit(a):return a/max(1e-9,np.linalg.norm(a))
def normalise(a):return a/np.maximum(1e-10,np.linalg.norm(a,axis=1,keepdims=True))
def bend(n):
    u=unit(np.cross(Y,n))
    return u,np.cross(n,u)
def position(t):
    a=t[:,:3]
    return np.array([a.min(0),a.max(0)])
def digest(b):return hashlib.sha256(b).hexdigest()
raw=Path(sys.argv[1]).read_bytes()
assert digest(raw)=='8a44bbde5d0fa2bd6e488f890571e4a4cdd9fd3c5a97e6d8fa3b6673df2a8db5'
groups=[]
stream=io.BytesIO(raw)
while stream.tell()<len(raw):
    k,m,l=struct.unpack('<3i',stream.read(12))
    v=np.frombuffer(stream.read(28*m),'<f4').reshape(-1,7)
    t=np.frombuffer(stream.read(l*4),'<i4').reshape(-1,3)
    groups.append((k,[v],[t],position(v)))
assert len(groups)==108
def tile(kind,p):
    available=[]
    for k,v,t,(lo,hi) in groups:
        if k!=kind:continue
        d=np.linalg.norm(p-np.clip(p,lo,hi))
        available.append((d+.017*np.linalg.norm(p-(hi+lo)*.5),v,t))
    best=min(available,key=lambda e:e[0])
    return best[1:] if best[0]<65 else (None,None)

# Every connected part needs a witness. Test both directions, including shared points.
def contact(a,b):
    def crosses(a,b):
        x=a[:,None,:,:]
        s=x-np.roll(x,-1,axis=2)
        y=b[None,:,None,:,:]
        u=y[:,:,:,1]-y[:,:,:,0];v=y[:,:,:,2]-y[:,:,:,0]
        w=x-y[:,:,:,0]
        det=(np.cross(u,v)*s).sum(axis=3)
        good=np.abs(det)>1e-10
        inv=1/np.where(good,det,1.)
        l=(np.cross(u,v)*w).sum(axis=3)*inv
        h=(np.cross(w,v)*s).sum(axis=3)*inv
        k=(np.cross(u,w)*s).sum(axis=3)*inv
        return np.any(good&(l>=0)&(l<=1)&(h>=0)&(k>=0)&((k+h)<=1))
    return crosses(a,b) or crosses(b,a)

counts=Counter(); zone=Counter();newtri=[];accepted=[]
def append(group,name,vertices,faces,partner):
    v=np.asarray(vertices,dtype='<f4')
    f=np.asarray(faces,dtype='<i4')
    tri=v[f,:3].astype(float)
    if not contact(tri,partner):return None
    vs,ts=group
    ts.append(f+sum(map(len,vs)));vs.append(v)
    counts[name]+=1;zone[metre//100*100]+=1
    newtri.append(tri)
    return tri

# Oriented section rings; keep a separate point on each end cap.
def shell(group,name,rows,col,partner,crease=False):
    rows=np.asarray(rows)
    b,m,_=rows.shape
    v=np.vstack((rows.reshape(-1,3),rows[0].mean(0),rows[-1].mean(0)))
    f=[]
    for j in range(m):
        a=j;z=(j+1)%m
        f.extend(((z,a,m*b),(a+m*(b-1),z+m*(b-1),m*b+1)))
        for i in range(0,(b-1)*m,m):
            f.extend(((i+a,i+z,i+a+m),(i+a+m,i+z,i+z+m)))
    f=np.array(f)
    t=v[f]
    fn=normalise(np.cross(t[:,1]-t[:,0],t[:,2]-t[:,0]))
    vn=np.zeros_like(v)
    for c in f.T:np.add.at(vn,c,fn)
    tone=np.broadcast_to(col,(b,m))
    colour=np.r_[tone.ravel(),tone[0].mean(),tone[-1].mean()]
    # Split the bevel at the upper cap. Smooth only continuous side faces.
    if crease:
        cap=np.arange(1,len(f),2*b)
        ids=np.arange(m*(b-1),m*b)
        n0=len(v)
        v=np.vstack((v,v[ids]))
        colour=np.r_[colour,colour[ids]]
        vn=np.vstack((vn,np.broadcast_to(fn[cap].mean(0),(m,3))))
        vn[ids]-=fn[cap]+np.roll(fn[cap],1,0)
        f[cap,:2]+=n0-ids[0]
    return append(group,name,np.c_[v,normalise(vn),colour],f,partner)

def slates(p,n,h,surface):
    u,w=bend(n)
    # Across-slope fissures with a chipped upper corner on one side.
    angle=U(-.31,.31)
    u,w=u*np.cos(angle)+w*np.sin(angle),w*np.cos(angle)-u*np.sin(angle)
    # High, broad slate outcrops use the long-range rock material. Smaller
    # deposits and warm foothill scree reuse the short-range aggregate.
    group=tile(9 if h>1.86 and p[1]>210 else 12,p)
    chips=tile(12,p)
    if group[0] is None or chips[0] is None:return False
    def slab(p,h,fat,main,partner):
        if main:
            polygon=np.array([[-1,-.27],[-.53,-.97],[.7,-1],[.99,-.43],[.87,.54],[-.25,1],[-.92,.65]])
            levels=[(-.39,.68),(.012,1),(.24,.87),(.306,.64)]
        else:
            polygon=np.array([[-.83,-.4],[.31,-1],[1,.2],[.06,.94]])
            levels=[(-.49,.64),(.23,1),(.46,.47)]
        x,y=polygon.T*U(.78,1.19,len(polygon))
        plane=np.outer(x,u)+np.outer(fat*y,w)
        cut=np.outer(U(-.065,.065,len(x))+.099*x,n)
        rows=[p+h*(scale*plane+t*(n+.16*u)+cut) for t,scale in levels]
        return shell(group if main else chips,'ledges' if main else 'shards',rows,24.5,partner,True)
    root=slab(p,h,U(.42,.74),True,surface)
    if root is None:return False
    for sign in (-1,1):
        d=p+h*(u*U(.39,.89)*sign-w*U(.35,.64)+n*U(.02,.12))
        s=slab(d,h*U(.18,.44),U(.56,.86),False,root)
        if s is not None and U()<.51:
            slab(d-h*w*U(.067,.21)+h*n*U(.03,.13),h*U(.084,.17),U(.5,.94),False,s)
    return True

def grass(p,n,h,surface):
    group=tile(12,p)
    if group[0] is None:return False
    u,w=bend(n)
    # A bent blade is a broad tapering volume in profile, with no cutout texture.
    live=False
    gravity=unit(Y*.69+n*.5)
    for j in range(10):
        a=U(0,math.tau)
        s=u*np.cos(a)+w*np.sin(a);t=w*np.cos(a)-u*np.sin(a)
        d=U(.04,.42);q=p+h*d*s
        size=h*U(.67,1.37)*(1-d*.82)
        mid=q+size*(gravity*.45+s*.26)
        half=t*h*U(.027,.084)
        root=q-.26*h*n
        tip=q+size*(gravity+s*U(.44,1.15)+u*.24)
        v=np.stack((root-half,root+half,mid-half*.70,mid+half*.70,tip))
        ns=normalise(np.stack((n,n,gravity+s*.15,gravity-s*.23,gravity*.5+n*.53)))
        hue=rng.choice([7,9,21],p=[.24,.55,.21])
        hit=append(group,'blades',np.c_[v,ns,hue+np.array([.075,.075,.42,.48,U(.68,.95)])],
                   [[0,1,2],[1,3,2],[2,3,4]],surface)
        live|=hit is not None
    return live

def bush(p,n,h,surface):
    u,w=bend(n)
    group=tile(12,p)
    if group[0] is None:return False
    hue=rng.choice([7,11,21,25])
    def leaf(p,h,partner):
        a=np.arange(5)*math.tau/5+U(0,math.tau)
        plan=np.outer(np.cos(a)*U(.65,1.16,5),u)+np.outer(np.sin(a)*U(.42,.9,5),w)
        rows=[p+h*(z*n+plan*r+np.outer(U(-.07,.07,5),n)) for z,r in [(-.34,.33),(.21,1),(.63,.36)]]
        tone=hue+np.array([[.09],[.37],[.67]])+U(-.06,.17,(3,5))
        return shell(group,'sprays',rows,tone,partner)
    parent=leaf(p,h,surface)
    if parent is None:return False
    for sign in (-1,1):
        q=p+h*(u*sign*U(.52,.82)+n*U(.15,.46)+w*U(-.38,.39))
        leaf(q,U(.35,.81)*h,parent)
    return True

def pine(p,n,h,surface):
    group=tile(10,p)
    if group[0] is None:return False
    radius=U(.146,.254)
    tilt=np.array([U(-.1,.1),0,U(-.08,.08)])+n*.053
    def trunk(t):return p+h*(Y*t+tilt*(t+t*t*.37))
    a=np.arange(5)*math.tau/5
    stem=np.c_[np.cos(a),np.zeros(5),-np.sin(a)]
    wood=shell(group,'trunks',[trunk(t)+h*r*stem for t,r in [(-.13,.028),(.56,.016),(.97,.009)]],10.28,surface)
    if wood is None:return False
    hue=rng.choice([11,21,25])
    # Staggered windswept branch fans. An uneven lower skirt breaks the cone silhouette.
    for j in range(4):
        a=np.arange(6)*math.tau/6+1.82*j
        leaf=np.c_[np.cos(a),np.zeros(6),-np.sin(a)]*U(.79,1.27,(6,1))
        leaf[1::2]*=.56
        length=radius*(1-.17*j)
        mid=.31+.167*j+U(-.032,.032)
        low=trunk(mid)+h*(leaf*length+np.outer(U(-.103,.052,6),Y))
        rows=[low,trunk(mid+.19)+h*.092*length*leaf]
        colours=hue+np.array([[.27],[.69]])+U(-.14,.16,(2,6))
        shell(group,'boughs',rows,colours,wood)
    return True

dist=survey['dist'];normals=survey['normals'];yaw=survey['yaw']
centres=[]
for kind,build,eligible,cap,scale,maximum,spacing in [
    ('pine',pine,normals[:,1]>.58,23,.098,7.1,.29),
    ('shelf',slates,normals[:,1]<.72,78,.050,3.47,1.04),
    ('bush',bush,normals[:,1]>.02,61,.029,1.94,.91),
    ('tuft',grass,normals[:,1]>.31,76,.014,.92,.58)]:
    score=(1-.32*np.abs(yaw)-.27*dist/90)*U(.65,1.18,len(dist))
    used=Counter()
    for idx in np.argsort(-score):
        if not eligible[idx]:continue
        metre=int(survey['station'][idx])
        if used[metre//60]>=max(4,cap//10):continue
        p=survey['pos'][idx];n=normals[idx]
        limit=survey['margin'][idx]
        h=min(dist[idx]*scale*U(.78,1.28),maximum,limit/(.61 if kind=='pine' else 1.23))
        if h<maximum*.32:continue
        if centres:
            c=np.asarray(centres)
            if np.any(((c[:,:3]-p)**2).sum(1)<(h*spacing+c[:,3]+.39)**2):continue
        surface=survey['surface'][idx:idx+1].astype(float)
        # The recovered contact point must lie inside its source triangle.
        st=surface[0];A=(st[1:]-st[0]).T
        b=np.linalg.lstsq(A,p-st[0],rcond=None)[0]
        assert b.min()>-.00001 and b.sum()<1.00001 and np.linalg.norm(st[0]+A@b-p)<.0001
        if not build(p,n,h,surface):continue
        centres.append([*p,h*spacing])
        accepted.append([int(idx),kind,round(float(h),4)])
        used[metre//60]+=1
        if sum(used.values())==cap:break
    print(kind,sum(used.values()))
result=io.BytesIO()
bounds=[[],[]];changed=0;total=Counter()
for kind,vs,ts,box in groups:
    v=np.vstack(vs).astype('<f4');t=np.vstack(ts).astype('<i4')
    assert len(v)<65536 and t.size<400000 and t.min()==0 and t.max()==len(v)-1
    assert np.isfinite(v).all() and np.linalg.norm(v[:,3:6],axis=1).min()>.999
    assert not np.ptp(np.floor(v[t,6]+.01),axis=1).any()
    x,y,z=v[t,:3].transpose(1,0,2)
    assert np.min(np.linalg.norm(np.cross(y-x,z-x),axis=1))>1e-6
    assert v[:len(vs[0])].tobytes()==vs[0].tobytes()
    assert t[:len(ts[0])].tobytes()==ts[0].tobytes()
    result.write(struct.pack('<iii',kind,len(v),t.size));result.write(v.tobytes());result.write(t.tobytes())
    changed+=len(vs)>1
    bounds[0].append((kind,box,len(ts[0])))
    bounds[1].append((kind,position(v),len(t)))
    total['verts']+=len(v)
    total['triangles']+=len(t)
assert total['triangles']-147924==len(np.vstack(newtri))
# Bound full-triangle clearance for all five surveyed road sections.
tri=np.vstack(newtri)
centre=tri.mean(1)
rad=np.linalg.norm(tri-centre[:,None,:],axis=2).max(1)
safety=[]
for section in range(5):
    road=route[route[:,0]==section]
    step=np.linalg.norm(np.diff(road[:,1:4],axis=0),axis=1).max()*.5
    near=cKDTree(road[:,1:4]).query(centre)[0]
    free=np.sqrt(np.maximum(0,near**2-step**2))-rad-.5*road[:,4].max()
    safety.append(round(float(free.min()),4))
budget=[]
for tier in range(3):
    q=route[(route[:,0]>=1)&(route[:,0]<=3),1:4]
    ctrl=[]
    for items in bounds:
        active=np.zeros((len(q),2),int)
        for typ,(lo,hi),faces in items:
            limit={9:[230,340,465],10:[145,219,322],11:[674,890,1120],12:[93,147,214]}[typ][tier]+16
            keep=np.linalg.norm(q-np.clip(q,lo,hi),axis=1)<limit
            active[keep]+=np.array([1,faces])
        ctrl.append(active)
    budget.append(dict(before=ctrl[0].max(0).tolist(),after=ctrl[1].max(0).tolist(),
                       maxLocalDelta=(ctrl[1]-ctrl[0]).max(0).tolist(),
                       at380=[a[190].tolist() for a in ctrl]))
out=Path(sys.argv[2]);out.mkdir(exist_ok=True,parents=True)
b=result.getvalue()
report=dict(before=digest(raw),after=digest(b),bytes=len(b),tiles=len(groups),changed=changed,**total,
            newTriangles=len(tri),newComponents=sum(counts.values()),parts=counts,stops=len(accepted),
            clearance=safety,tier=budget,stationHistogram=dict(sorted(zone.items())))
print(json.dumps(report,indent=2))
assert min(safety)>=4.2 and len(tri)<=25000
(out/'R160Highlands.bytes').write_bytes(b)
(out/'metrics182.json').write_text(json.dumps(report,indent=2)+'\n',encoding='utf-8')
(out/'placements182.json').write_text(json.dumps(accepted,indent=2)+'\n',encoding='utf-8')
