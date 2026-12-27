"""R14.28. Bake 812 outer skin normals, using the R14.27 R10Kit as input.
python fair.py path/to/old/R10Kit.bytes [new/R10Kit.bytes]
Requires NumPy and SciPy. No output is written if only the input is given.
"""
import sys
from pathlib import Path
import struct,numpy as np
import scipy
from hashlib import sha256
raw=Path(sys.argv[1]).read_bytes()
nv,ni=struct.unpack_from('<ii',raw)
data=np.frombuffer(raw, dtype='<f4',count=nv*7,offset=8).reshape(-1,7).astype(float)
v,n,z=data[:,:3],data[:,3:6],data[:,6]
f=np.frombuffer(raw,dtype='<i4',count=ni, offset=8+nv*28).reshape(-1,3)
def length(x):return np.sqrt((x*x).sum(1))
def dot(x,y):return (x*y).sum(1)
def unit(x):return x/np.maximum(length(x)[:,None],1e-12)
def ang(x,y):return np.rad2deg(np.arccos(np.clip(dot(x,y),-1,1)))
def summary(a):return np.round(np.percentile(a,[0,5,20,50,70,85,95,99,100]),5)
a=np.stack([f,np.roll(f,-1,1),np.roll(f,1,1)],-1).reshape(-1,3)
edges,inv,counts=np.unique(np.sort(a[:,:2],axis=1),axis=0,return_counts=True,return_inverse=True)
links=np.argsort(inv.ravel())[np.cumsum(counts)[counts==2,None]-[2,1]]
i,j=edges[counts==2].T
k,l=a[links,2].T
d=v[j]-v[i];span=length(d)
def across(p):
 u=dot(p-v[i],d)/np.maximum(1.e-15,span**2)
 return u,length(p-v[i]-u[:,None]*d)
x,h=across(v[k]);y,g=across(v[l])
cols=np.stack([i,j,k,l],axis=-1)
fn=unit(np.cross(v[f[:,1]]-v[f[:,0]],v[f[:,2]]-v[f[:,0]]))
theta=ang(fn[links[:,0]//3],fn[links[:,1]//3])
h=np.maximum(h,1e-8);g=np.maximum(g,1e-8)
weights=np.stack([(x-1)/h+(y-1)/g,-x/h-y/g,1/h,1/g],axis=-1)
def rough(n):
 delta=(n[cols]*weights[:,:,None]).sum(1)
 return length(delta-n[i]*dot(delta,n[i])[:,None])
r=rough(n)
exposed=z[cols].max(1)<.005
inside=v[i,1]>.18
subset=exposed&inside
def ramp(x,a,b):
 x=np.clip((x-a)/(b-a),0,1)
 return x*x*(3-2*x)
from scipy.sparse import coo_matrix,diags
from scipy.sparse.linalg import spsolve
assert sha256(raw).hexdigest()=='65b2e63ab681bb9a790a81061549912edf674379eb5a045bda666e8bad229f8a'
# Measure the jump in the derivative normal to the shared edge, with the
# adjacent triangles unfolded isometrically. Clipping avoids overweighting
# extremely thin triangles and the bevels surrounding the apertures.
all_norms=n[cols]
lengths=length((v[k]-v[l]))
maxangle=np.maximum.reduce([ang(n[i],n[j]),ang(n[i],n[k]),ang(n[i],n[l]),
 ang(n[j],n[k]),ang(n[j],n[l]),ang(n[k],n[l])])
restrict=np.zeros(nv,dtype=bool)
restrict[np.unique(edges[counts!=2])]=True
restrict[edges[counts==2][(theta>=24)|(span<.00001)].ravel()]=True
restrict[z>.00001]=True
protect=restrict.copy()
# Keep a one-ring buffer on the outer moulding and jamb.
np.logical_or.at(restrict,edges[:,0],protect[edges[:,1]])
np.logical_or.at(restrict,edges[:,1],protect[edges[:,0]])
good=subset&(theta<19)&(maxangle<29)&(span>.001)&(np.minimum(h,g)>.00035)
good&=(np.max(np.abs(np.c_[x,y]),axis=1)<3.25)
coeff=weights[good]
scale=np.clip(np.sqrt(span[good]/(h[good]+g[good])),.46,1.6)
scale*=(1-ramp(theta[good],6,19))*(1-ramp(maxangle[good],10,29))
scale*=np.minimum(.033, .9/np.sqrt(np.sum(coeff**2,axis=1)))
H=coo_matrix(((scale[:,None]*coeff).ravel(),(np.repeat(np.arange(len(coeff)),4),cols[good].ravel())),shape=(len(coeff),nv)).tocsr()
B=H.T@H
q=~restrict
A=B[q][:,q]+diags(np.full(q.sum(),.34))
delta=np.zeros_like(n)
delta[q]=spsolve(A.tocsc(),-(B@n)[q])
amount=np.minimum(1,.044/np.maximum(length(delta),1e-9))
next_n=unit(n+delta*amount[:,None])
next_n[restrict]=n[restrict]
next_n[length(delta)<1e-8]=n[length(delta)<1e-8]
# Reject incident triangles whose original facing would be compromised.
for step in range(4):
 bad=dot(fn,next_n[f].mean(1))<=0
 if not bad.any():break
 next_n[f[bad].ravel()]=n[f[bad].ravel()]
new=raw[:8]+np.c_[v,next_n,z].astype('<f4').tobytes()+raw[8+nv*28:]
out=np.frombuffer(new,dtype='<f4',offset=8,count=nv*7).reshape(-1,7).astype(float)
assert np.array_equal(out[:,:3],v) and np.array_equal(out[:,6],z)
assert np.array_equal(out[restrict,3:6],n[restrict])
assert new[8+nv*28:]==raw[8+nv*28:]
assert (dot(fn,out[f,3:6].mean(1))>0).all()
before=rough(unit(n));after=rough(unit(out[:,3:6]))
turn=ang(unit(n),unit(out[:,3:6]))
sample=good&~restrict[cols].any(1)
assert len(new)==len(raw)
print('vertices',nv,'faces',ni//3,'pins',restrict.sum(),'changed >0.01 deg',int((turn>.01).sum()),'max degrees %.5f'%turn.max())
print('SHA256',sha256(new).hexdigest())
for tag,region in [('shell',sample),('wing',sample&(np.abs(v[i,0])>.71)&(v[i,2]>.75)),('hood',sample&(np.abs(v[i,0])<.72)&(v[i,2]>.58)),('door',sample&(np.abs(v[i,0])>.73)&(np.abs(v[i,2])<.84))]:
 base,polished=[np.percentile(a[region],95) for a in (before,after)]
 print(tag,'samples',region.sum(),'p95 gradient jump %.5f -> %.5f per metre; change %+.2f%%'%(base,polished,100*(polished/base-1)))
 assert polished<base

if len(sys.argv)>2:Path(sys.argv[2]).write_bytes(new)
