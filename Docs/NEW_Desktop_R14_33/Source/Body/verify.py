"""Recheck the original and released 812 body without running the fitter.
Usage: python verify.py PATH_TO_R10Kit.bytes
No Unity or project writes. The adjacent reversible delta is required.
"""
import sys,struct,json,gzip
from pathlib import Path
from hashlib import sha256
import numpy as np
from scipy.spatial import cKDTree
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components
here=Path(__file__).resolve().parent
raw=Path(sys.argv[1]).read_bytes()
before="a3d3591f9a4c05ad94195c57a4aeff86472a4b1ed4806809bc1e1342e6acbd46"
after="7414298f383d9cbf2a7eadbccb01487eb33f6f47ca7d2be480557bae6bc93e83"
def swap(b):
    stream=gzip.decompress((here/"Contour173.xor.gz").read_bytes())
    assert len(stream)==8+65479*28
    return (np.frombuffer(stream,"u1")^np.frombuffer(b[:len(stream)],"u1")).tobytes()+b[len(stream):]
assert sha256(raw).hexdigest()==after
basis=swap(raw)
assert sha256(basis).hexdigest()==before and swap(basis)==raw
def decode(b):
    result=[]; pos=0
    for _ in range(10):
        vertices,indices=struct.unpack_from('<ii',b,pos)
        assert 2<vertices<=65535 and 2<indices<=400000 and indices%3==0
        xyz=np.frombuffer(b,"<f4",vertices*7,pos+8).reshape(-1,7).astype(float)
        triangles=np.frombuffer(b,"<i4",indices,pos+8+28*vertices).reshape(-1,3)
        assert np.isfinite(xyz).all() and triangles.max()<vertices and triangles.min()>=0
        pos+=8+28*vertices+indices*4
        result.append((xyz,triangles))
    assert len(b)==pos
    return result
original=decode(basis);current=decode(raw)
a,t=original[0];b,f=current[0]
v=len(a);assert v==65479 and len(t)==118184
assert np.array_equal(f,t) and np.array_equal(a[:,6],b[:,6])
assert basis[:8]==raw[:8] and basis[8+28*v:]==raw[8+28*v:]
def length(x):return np.sqrt((x*x).sum(-1))
def direction(x):return x/length(x)[...,None]
def dot(x,y):return (x*y).sum(-1)
def angle(x,y):return np.degrees(np.arccos(dot(x,y).clip(-1,1)))
def triangles(p):
    A,B,C=p[t].transpose(1,0,2)
    return np.cross(B-A,C-A)
p0,p1=a[:,:3],b[:,:3];n0,n1=a[:,3:6],b[:,3:6]
c0,c1=triangles(p0),triangles(p1)
f0,f1=direction(c0),direction(c1)
assert np.min(length(c1))>0 and np.max(np.abs(length(n1)-1))<1e-5
assert (dot(c1,n1[t].mean(1))>0).all()
areaRatio=dot(c1,c0)/dot(c0,c0)
assert np.min(areaRatio)>=.9 and angle(f0,f1).max()<5.0001
allEdges=np.vstack([t[:,[0,1]],t[:,[1,2]],t[:,[2,0]]])
key=allEdges.min(1).astype(np.int64)*65536+allEdges.max(1)
order=np.argsort(key)
unique,idx,count=np.unique(key[order],return_index=True,return_counts=True)
assert count.max()==2
outer=allEdges[order[idx[count==1]]]
assert len(outer)==12368 and np.array_equal(a[outer],b[outer])
rows=order[idx[count==2,None]+[0,1]]
assert np.array_equal(allEdges[rows[:,0]],allEdges[rows[:,1]][:,::-1])
i,j=allEdges[rows[:,0]].T
tl,tr=(rows%len(t)).T
_,shared,counts=np.unique(p0,axis=0,return_inverse=True,return_counts=True)
duplicates=counts[shared.ravel()]>1
assert np.array_equal(a[duplicates],b[duplicates])
# Boundary-only triangles can disconnect short components. Restore every
# opening edge before selecting the named panel components.
labels=connected_components(coo_matrix((np.ones(len(key)),allEdges.T),shape=(v,v)),directed=False)[1]
x,y,z=p0.T
X=abs(x-.014);flank=n0[:,0]*np.sign(x-.014)
rho=np.hypot(z-1.356,y-.304)
hood=(labels==64)&(n0[:,1]>.18)&(z>.563)
wing=np.isin(labels,[11,14,232,16,247])&(X>.742)&(y>.343)&(z>.500)&(z<2.017)&((flank>.18)|(n0[:,1]>.21))
arch=wing&(rho<.468)&(y>.358)&(X>.854)
gap=cKDTree(original[8][0][:,:3]).query(p0)[0]
lamp=(gap<.1)&((labels==11)|hood|np.isin(labels,[79,159,74,163]))&(z>1.55)&(y>.494)
zone=np.select([lamp,arch,hood,wing],[1,2,3,4],0)
assert np.array_equal(a[zone==0],b[zone==0])
assert np.array_equal(a[gap<.0026],b[gap<.0026])
dp=length(p1-p0);dn=angle(direction(n1),direction(n0))
assert dp.max()<.001461
assert (dp>0).sum()==14681
r=dict(input_sha256=before,output_sha256=after,bytes=len(raw),vertices=v,faces=len(t),open_edges=len(outer),
       reversible=True,unchanged_indices_and_other_parts=True,duplicate_vertices_locked=int(duplicates.sum()),
       moved=int((dp>0).sum()),normal_edits=int((n0!=n1).any(1).sum()),min_directed_area=float(areaRatio.min()),
       max_face_turn_deg=float(angle(f0,f1).max()),max_normal_turn_deg=float(dn.max()),zone={})
theta=[angle(x[tl],x[tr]) for x in (f0,f1)]
secant=[np.degrees(np.arcsin(np.abs(dot(direction(n[i]+n[j]),direction(p[i]-p[j]))).clip(0,1)))
        for p,n in [(p0,n0),(p1,n1)]]
def summary(mask):
    return dict(edges=int(mask.sum()),bend_p95_deg=[round(float(np.percentile(d[mask],95)),5) for d in theta],
                tangent_error_median_deg=[round(float(np.median(d[mask])),5) for d in secant])
for k,name in enumerate(["headlamp_surround","arch","hood","fender"],1):
    selected=(zone==k)
    inside=selected[i]&selected[j]&(theta[0]<18)&(length(p0[i]-p0[j])>.001)
    changed=inside&((dp[i]>0)|(dp[j]>0))
    r["zone"][name]=dict(moved=int(sum(selected&(dp>0))),left=int(sum(selected&(dp>0)&(x<0))),
                         right=int(sum(selected&(dp>0)&(x>0))),peak_mm=round(float(dp[selected].max()*1000),5),
                         regional=summary(inside),edited=summary(changed))
print(json.dumps(r,indent=2))
