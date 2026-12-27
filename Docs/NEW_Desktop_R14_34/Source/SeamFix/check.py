"""Read-only seam audit. Python check.py RESOURCES BODY_FOLDER [R174Seam.cs]"""
import numpy as np,struct,sys
from pathlib import Path
folder=Path(sys.argv[2])
def read(asset):
 data=asset.read_bytes()
 nv,nt=struct.unpack_from('<II',data)
 v=np.frombuffer(data,'<f4',nv*7,8).reshape(-1,7)
 t=np.frombuffer(data,'<i4',nt,8+nv*28).reshape(-1,3)
 return v,t
a,t=read(folder/'R174Studio.bytes')
p=a[:,:3].astype(float)
C=np.array([-2.08,1.02,-1.14])
target=np.array([-.89,.72,-.4])
offset=np.array([-.006969452,.05169989,.016266823])
norm=lambda v:v/np.linalg.norm(v)
fwd=norm(target-C)
rt=norm(np.cross([0,1,0],fwd))
down=np.cross(rt,fwd)
focus=540/np.tan(np.radians(49/2))
def project(p):
 cam=(p+offset-C)@np.stack([rt,down,fwd]).T
 return cam[:,:2]*focus/cam[:,2:]+[960,540]
xy=project(p)
def bounds(t):
 pairs=np.vstack((t[:,[0,1]],t[:,[1,2]],t[:,[2,0]]))
 _,ix,count=np.unique(np.sort(pairs,axis=1),axis=0,return_index=True,return_counts=True)
 return pairs[ix[count==1]]
e=bounds(t)
import re
s=(Path(sys.argv[1]).parents[1]/'_Import/Ferrari812/Parts/body_car.asset').read_text()
raw=lambda field:bytes.fromhex(re.search(field+r': (\w+)',s)[1])
d=np.frombuffer(raw('_typelessdata'),'<f4').reshape(-1,12)
q=project(d[:,:3])
j=np.where((d[:,0]<-.93)&(np.linalg.norm(q-[1189,554],axis=1)<20))[0]
tt=np.frombuffer(raw('m_IndexBuffer'),'<u2').reshape(-1,3)
counts=np.array([int(k)//3 for k in re.findall('    indexCount: (\\d+)',s)])
def hit(p,t,u,v):
 d=fwd+(u-960)/focus*rt+(v-540)/focus*down
 o=C-offset
 a,b,c=p[t].transpose(1,0,2); e1=b-a;e2=c-a
 dot=lambda a,b:(a*b).sum(-1)
 h=np.cross(d,e2)
 inv=1./(dot(e1,h)+1e-30);s=o-a; x=inv*dot(s,h); q=np.cross(s,e1);y=inv*dot(d,q)
 depth=inv*dot(e2,q);sel=(x>=0)&(x<=1)&(y>=0)&(x+y<=1)&(depth>0)
 j=np.flatnonzero(sel);j=j[np.argsort(depth[j])]
 return j,o+d*depth[j,None]

import hashlib
idx=np.arange(sum(counts[:7]),sum(counts[:8]))
inds=np.where(np.isin(tt[idx],j).any(axis=1))[0]
assert np.array_equal(j,np.r_[31111:31277,33379:33444])
assert np.array_equal(inds,np.r_[50:178,2128:2208])
assert np.array_equal(np.unique(tt[idx[inds]]),j)
assert np.sum(np.isin(tt,j).any(axis=1))==208
print('body_car submesh 7, lock vertices 31111..31276 and 33379..33443')
print('Lock triangles 50..177 + 2128..2207, 208 faces, no shared vertices with other parts')
print('Original donor bounds on Seam reference',q[j].min(0),q[j].max(0))
tri,pts=hit(p,t,1189,554)
print('Projected centre on original paint',pts[0])
assert sorted(t[tri[0]])==[1528,63640,63649]
pair=np.array([[1091,1096],[620,618],[406,399],[394,389],[385,382],[380,377],[375,372]])
base_v,base_t=read(Path(sys.argv[1])/'R10Kit.bytes')
for name in ('R174Studio','R174Driver'):
 src=folder/(name+'.bytes')
 view,faces=read(src)
 assert np.array_equal(view[pair],base_v[pair])
 print(name,hashlib.sha256(src.read_bytes()).hexdigest())
for strand in pair.T:
 for s0,s1 in zip(strand,strand[1:]):
  assert np.any((np.sort(e,axis=1)==np.sort([s0,s1])).all(axis=1))
width=np.linalg.norm(p[pair[:,0]]-p[pair[:,1]],axis=1)
print('Original seam widths mm',np.round(width*1000,4))
print('Original seam projected stations px',np.round(xy[pair].mean(axis=1),2).tolist())
src=Path(sys.argv[3]) if len(sys.argv)>3 else Path(__file__).parent.parent/'Assets/NEW_R10/Runtime/R174Seam.cs'
code=src.read_text('utf8')
def vectors(key):
 seq=code.split('var '+key+'=new[]{')[1].split('};')[0]
 return np.array([[float(x.strip('f ')) for x in q.split(',')] for q in re.findall('new Vector3\\((.*?)\\)',seq)])
spine=vectors('path');normal=vectors('ns')
assert np.max(np.linalg.norm(spine-p[pair].mean(1),axis=1))<1e-6
normal/=np.linalg.norm(normal,axis=1,keepdims=True)
centre=spine-normal*.00083
spread=np.c_[normal[:,2]/-normal[:,0],np.zeros(7),np.ones(7)]*.0034
patch=np.stack((centre-spread,centre+spread),axis=1).reshape(-1,3)
T=np.array([[0,2,1],[1,2,3]])[None]+2*np.arange(6)[:,None,None]
P=patch[T.reshape(-1,3)]
normals=np.cross(P[:,1]-P[:,0],P[:,2]-P[:,0])
assert np.all(normals[:,0]<0)
print('Return strip 14 vertices, 12 triangles. All face the driver side.')
n=norm(np.array([-.983,.18,.044]))
def stats(part):
 v=part-offset*0
 # Evaluate each lock sample at the actual shell depth in projection along X.
 local=p[t]
 idx=(local[:,:,0].min(1)<-.92)&(local[:,:,1].min(1)<.725)&(local[:,:,1].max(1)>.68)&(local[:,:,2].min(1)<-.70)&(local[:,:,2].max(1)>-.755)
 A,B,D=local[idx].transpose(1,0,2)
 M=np.stack((B[:,1:]-A[:,1:],D[:,1:]-A[:,1:]),axis=2)
 keep=abs(np.linalg.det(M))>1e-12
 M=np.linalg.inv(M[keep]);A=A[keep];B=B[keep];D=D[keep]
 w=np.einsum('nij,knj->kni',M,v[:,None,1:]-A[None,:,1:])
 ok=(w.min(axis=2)>=-1e-7)&(w.sum(axis=2)<=1+1e-7)
 X=A[:,0]+w[:,:,0]*(B-A)[:,0]+w[:,:,1]*(D-A)[:,0]
 X[~ok]=np.inf
 dx=1000*(X.min(1)-v[:,0]);assert np.isfinite(dx).all()
 return np.round([dx.min(),np.median(dx),dx.max()],4)
print('Lock vs. paint along X in mm, positive outside, min/median/max')
print('Before',stats(d[j,:3]))
print('After',stats(d[j,:3]+n*.00255))
