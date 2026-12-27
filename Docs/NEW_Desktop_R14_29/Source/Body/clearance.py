"""R14.29. Sweep updated vertex samples against static inserts in chassis space.
Run python clearance.py PREVIOUS_R10Kit.bytes DIRECTORY_WITH_RESOURCES
Requires NumPy and SciPy. No Unity, GPU or write access required.
"""
from pathlib import Path
import numpy as np
from scipy.spatial import cKDTree
import struct,sys,zlib,json,hashlib
source,folder=map(Path,sys.argv[1:3])
if (folder/'Resources').is_dir():folder=folder/'Resources'
def packet(b,off=0):
    nv,ni=struct.unpack_from('<ii',b,off)
    v=np.frombuffer(b,'<f4',nv*7,off+8).reshape(-1,7)[:,:3].astype(float)
    f=np.frombuffer(b,'<i4',ni,off+8+nv*28).reshape(-1,3)
    return v,f,off+8+nv*28+ni*4
def distance(x):return np.linalg.norm(x,axis=-1)
def dot(a,b):return np.einsum('...i,...i->...',a,b)
old=source.read_bytes()
new=(folder/'R10Kit.bytes').read_bytes()
proof=json.loads(Path(__file__).with_name('geometry.json').read_text('utf8'))
assert hashlib.sha256(old).hexdigest()==proof['input']
assert hashlib.sha256(new).hexdigest()==proof['output']
orig,F,_=packet(old)
p,T,end=packet(new)
assert len(orig)==64918 and len(p)==65479 and len(T)==118184
# Additional samples originally lie at the chord midpoint. Identify
# both old endpoints of each split without relying on triangle order.
ps=np.empty_like(p);ps[:len(orig)]=orig
split=T[:len(F),1]>=len(orig)
ids=T[:len(F)][split,1]
accum=np.zeros_like(p)
np.add.at(accum,ids,orig[T[:len(F)][split,0]])
ps[len(orig):]=accum[len(orig):]*.5
mask=distance(ps-p)>1e-9
begin=ps[mask]
travel=(p-ps)[mask]
centres=begin+travel*.5
radius=distance(travel).max()*.5
selection=cKDTree(centres)
def check(name,v,f):
    tri=v[f]
    c=tri.mean(1)
    r=distance(tri-c[:,None]).max(1)
    touched=0;crossed=[]
    scale=np.ceil(np.log2(np.maximum(r,.00001)))
    for level in np.unique(scale):
        batch=np.flatnonzero(scale==level)
        for a in range(0,len(batch),1024):
            index=batch[a:a+1024]
            found=selection.query_ball_point(c[index],radius+2.**level+1e-8)
            count=np.fromiter(map(len,found),dtype=np.int32)
            if count.sum()==0:continue
            b=np.concatenate([x for x in found if x])
            where=np.repeat(index,count)
            starts=begin[b];delta=travel[b]
            v0,v1,v2=tri[where].transpose(1,0,2)
            e1=v1-v0;e2=v2-v0
            h=np.cross(delta,e2);det=dot(e1,h)
            inv=np.zeros_like(det)
            np.divide(1,det,out=inv,where=abs(det)>1e-17)
            w=starts-v0;s=dot(w,h)*inv
            q=np.cross(w,e1);t=dot(delta,q)*inv
            d=dot(e2,q)*inv
            valid=(d>1e-7)&(d<1-1e-7)&(s>=0)&(t>=0)&(t+s<=1)
            touched+=len(det)
            crossed.extend(np.flatnonzero(mask)[b[valid]].tolist())
    print(name,len(v),'vertices',len(f),'faces',touched,'candidate pairs',len(set(crossed)),'crossing samples')
    assert not crossed,(name,crossed[:10])
print('Moving samples',len(travel))
off=end
for k in range(1,10):
    v,f,off=packet(new,off)
    if k>=7:check('R10 part '+str(k),v,f)
v,f,_=packet((folder/'R155AeroData.bytes').read_bytes())
check('R155 aero',v,f)
data=zlib.decompress((folder/'R152FrontOptics.bytes').read_bytes(),-15)
amount,nv,ni=struct.unpack_from('<iii',data)
assert amount==12
verts=np.frombuffer(data,dtype=np.dtype([('p','<i2',3),('uv','i1',3)]),offset=12,count=nv)['p']*.0001-[-.006969452,.05169989,.016266823]
tri=np.frombuffer(data,'<u2',offset=12+9*nv,count=ni).reshape(-1,3)
check('R152 optics',verts,tri)
# Door mask evaluated with zero hinge rotation in original chassis space.
def door(p):
    x,y,z=p.T;low=y-.223;h=np.clip((y-.844)/(1.05-.844),0,1)
    t=np.clip((y-.864)/(.952-.864),0,1)
    front=np.minimum(.304-z-h*.067-.075*np.clip(1-low*5,0,1),.291-z-.122*t*t*(3-2*t))
    rear=z+1.01-.17*np.clip(1-low*2.25,0,1)-.048*h
    return np.minimum.reduce([-x-.639,low,1.015-y,front,rear])
d0,d1=door(ps),door(p)
for edge in [-.0008,.0008]:
    assert np.array_equal(d0>edge,d1>edge)
print('No change in 812 door clip classification at any moved or added vertex sample.')
