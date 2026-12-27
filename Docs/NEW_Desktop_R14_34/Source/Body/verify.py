"""Independent structural and area-weighted checks. No solver or project writes.
Run python verify.py RESOURCES BODY_FOLDER.
"""
from pathlib import Path
import numpy as np,sys,struct,json
from hashlib import sha256
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components
source,out=map(Path,sys.argv[1:3])
def decode(path,single=True):
    raw=path.read_bytes()
    nv,ni=struct.unpack_from('<ii',raw)
    if single:assert 65535<nv<=110000 and ni<=622800 and len(raw)==8+nv*28+ni*4
    assert ni%3==0
    a=np.frombuffer(raw,'<f4',nv*7,8).reshape(nv,7).astype(float)
    t=np.frombuffer(raw,'<i4',ni,8+28*nv).reshape(-1,3)
    assert np.isfinite(a).all() and t.min()==0 and t.max()<nv and len(np.unique(t))==nv
    return a,t,sha256(raw).hexdigest()
def norm(v):return np.linalg.norm(v,axis=-1)
def dot(a,b):return (a*b).sum(-1)
def unit(v):return v/norm(v)[:,None]
def turn(a,b):return np.degrees(np.arccos(np.clip(dot(a,b),-1,1)))
def code(t):
    a,b,c=np.sort(t.astype('i8'),axis=1).T
    return (a*200000+b)*200000+c
def quantiles(data,weights):
    idx=np.argsort(data)
    acc=np.cumsum(weights[idx])
    return [round(float(d),5) for d in np.interp(np.array([.5,.95])*acc[-1],acc,data[idx])]
def analyze(v,t):
    p,n=v[:,:3],v[:,3:6]
    assert np.max(abs(norm(n)-1))<1.e-5
    A,B,C=p[t].transpose(1,0,2)
    cross=np.cross(B-A,C-A);mag=norm(cross);faces=unit(cross)
    assert mag.min()>0 and np.min(dot(cross,n[t].sum(1)))>0
    assert len(np.unique(code(t)))==len(t)
    edges=np.vstack([t[:,[0,1]],t[:,[1,2]],t[:,[2,0]]])
    key=edges.min(1).astype('i8')*200000+edges.max(1)
    idx=np.argsort(key)
    codes,first,cnt=np.unique(key[idx],return_index=True,return_counts=True)
    assert cnt.max()==2
    border=codes[cnt==1]
    pairs=idx[first[cnt==2,None]+[0,1]]
    assert np.array_equal(edges[pairs[:,0]],edges[pairs[:,1]][:,::-1])
    x,y,z=p.T;X=abs(x-.014)
    labels=connected_components(coo_matrix((np.ones(len(edges)),edges.T),shape=(len(p),len(p))),directed=False)[1]
    front=(labels==11)&(z>1.74)&(y>.217)&(y<.655)&((n[:,2]>.11)|(n[:,0]*np.sign(x-.014)>.34))
    hood=(labels==64)&(n[:,1]>.21)&(z>.54)
    wing=np.isin(labels,[11,14,232,16,247])&(X>.742)&(y>.344)&(z>.493)&(z<2.02)&((n[:,0]*np.sign(x-.014)>.14)|(n[:,1]>.16))
    arch=wing&(np.hypot(z-1.356,y-.304)<.481)&(y>.345)&(X>.856)
    roi=np.select([arch,hood,front,wing],[1,2,3,4],default=0)
    i,j=edges[pairs[:,0]].T
    fa,fb=(pairs%len(t)).T
    bend=turn(faces[fa],faces[fb])
    quality=np.sqrt(12)*mag/(norm(A-B)**2+norm(B-C)**2+norm(C-A)**2)
    mismatch=turn(faces,unit(n[t].sum(1)))
    stats={}
    for k,name in enumerate(['arch','hood','bumper','wing'],1):
        edge=(roi[i]==k)&(roi[j]==k)&(bend<18)&(norm(p[i]-p[j])>.001)
        tri=(roi[t]==k).all(1)
        stats[name]=dict(facets=int(tri.sum()),area_m2=round(float(mag[tri].sum()/2),5),
          triangle_quality=quantiles(quality[tri],mag[tri]),
          under_0_20_area_pct=round(float(100*mag[tri&(quality<.2)].sum()/mag[tri].sum()),4),
          shading_error_deg=quantiles(mismatch[tri],mag[tri]),
          edge_bend_deg=quantiles(bend[edge],(mag[fa]+mag[fb])[edge]))
    return dict(vertices=len(v),triangles=len(t),components=int(labels.max()+1),open_edges=len(border),
       euler=len(p)-len(codes)+len(t),panels=stats),border,labels
base,old,digest=decode(source/'R10Kit.bytes',False)
assert digest=='7414298f383d9cbf2a7eadbccb01487eb33f6f47ca7d2be480557bae6bc93e83'
stats,edges,labels=analyze(base,old)
table=dict(R10Kit=dict(sha256=digest,**stats))
n=len(base);boundary=np.unique(np.r_[edges%200000,edges//200000]);fixed=base[:,2]<.42
for key in ('R174Driver','R174Studio'):
    v,f,h=decode(out/(key+'.bytes'))
    row,outer,lab=analyze(v,f)
    assert np.array_equal(edges,outer) and np.array_equal(base[boundary],v[boundary])
    assert np.array_equal(labels,lab[:n]) and stats['euler']==row['euler']
    assert np.array_equal(base[:,6],v[:n,6]) and (v[n:,6]==0).all()
    assert np.array_equal(base[fixed],v[:n][fixed]) and v[n:,2].min()>.42
    assert np.array_equal(np.sort(code(old[fixed[old].any(1)])),np.sort(code(f[(v[f,2]<.42).any(1)])))
    d=norm(v[:n,:3]-base[:,:3])
    assert d.max()<.0013
    row.update(sha256=h,added_vertices=len(v)-n,old_vertices_moved=int((d>0).sum()),
               max_old_vertex_shift_mm=round(float(d.max()*1.e3),6),
               old_triangles_replaced=int((~np.isin(code(old),code(f))).sum()))
    table[key]=row
print(json.dumps(table,indent=2))
