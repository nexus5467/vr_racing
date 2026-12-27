from pathlib import Path
import numpy as np,struct,sys
cars=[0,1,3,4,6,7,9,10,12,13,15,17]
vertex=np.dtype([('p','<3f4'),('n','3i1'),('tag','u1'),('ao','u1'),('ch','u1')])
def parts(b):
    assert struct.unpack_from('<II',b)==(0x33424143,20)
    off=8
    for i in range(20):
        off+=180
        for wheel in range(2):
            n,m=struct.unpack_from('<II',b,off)
            off+=8
            v=np.frombuffer(b,vertex,n,off)
            off+=n*18
            idx=np.frombuffer(b,'<u2',m,off).reshape(-1,3)
            off+=2*m
            if i in cars:yield i,wheel,v,idx
    assert off==len(b)

def bake(v,f):
    from scipy.spatial import cKDTree
    p=v['p'].copy().astype(np.float64)
    n=v['n'].copy()/127.
    tri=p[f]; cent=tri.mean(1)
    cross=np.cross(tri[:,1]-tri[:,0],tri[:,2]-tri[:,0])
    area=np.linalg.norm(cross,axis=1)*.5
    group=v['ch'][f[:,0]]
    shadow=np.zeros(len(p))
    # Integrate projected solid angle from neighbouring triangles. Each
    # actuator receives only from its own rigid part, avoiding ghosts at rest.
    tree=cKDTree(cent)
    for first in range(0,len(p),3000):
        sl=slice(first,first+3000)
        dist,j=tree.query(p[sl],k=42,distance_upper_bound=.034,workers=3)
        ok=np.isfinite(dist)
        j=np.minimum(j,len(f)-1)
        d=cent[j]-p[sl,None]
        d2=(d*d).sum(-1)+.000001
        h=np.maximum(0,(d*n[sl,None]).sum(-1)-.00028)
        solid=np.minimum(.27,area[j]/(np.pi*d2))
        falloff=np.maximum(0,1-d2/.034**2)**2
        valid=ok & (group[j]==v['ch'][sl,None])
        shadow[sl]=(valid*solid*falloff*h/np.sqrt(d2)).sum(1)
    # Soften over directly connected neighbours only. No leakage across splits.
    a=f.ravel(); z=np.roll(f,1,axis=1).ravel()
    s=1-np.exp(-shadow*1.9)
    s=.72*s+.28*np.bincount(a,weights=s[z],minlength=len(v))/np.maximum(1,np.bincount(a,minlength=len(v)))
    old=v['ao'].astype(float)
    gain=np.where(np.isin(v['tag'],[7,9,10,11,20,26]),.094,.46)
    ao=np.rint(old+(255-old)*gain*s).astype('u1')
    assert np.all(ao>=old)
    v['ao']=ao
    return np.count_nonzero(ao!=old),np.max(ao-old)

def check(b,r):
    count=0
    assert len(b)==len(r)
    for (i,w,x,f),(k,z,y,g) in zip(parts(b),parts(r)):
        assert (i,w)==(k,z) and np.array_equal(f,g)
        for t in vertex.names:
            if t!='ao':assert np.array_equal(x[t],y[t])
        delta=np.count_nonzero(y['ao']!=x['ao'])
        assert delta>0 and np.all(y['ao']>=x['ao'])
        count+=delta
        print(i,'wheel' if w else 'cabin',len(f),len(x),delta,round(np.mean(y['ao']-x['ao']),3))
    assert np.count_nonzero(np.frombuffer(b,'u1')!=np.frombuffer(r,'u1'))==count
    print('CAB3 AO only, changed bytes',count)

if __name__=='__main__':
    origin=Path(sys.argv[1]).read_bytes()
    file=Path(sys.argv[2])
    if '--check' in sys.argv:r=file.read_bytes()
    else:
        r=bytearray(origin)
        for i,w,v,f in parts(r):bake(v,f)
    check(origin,r)
    if '--check' not in sys.argv:
        assert not file.exists() and Path(sys.argv[1]).resolve()!=file.resolve()
        file.write_bytes(r)
