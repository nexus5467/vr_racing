"""R14.35. Inspect the shipped transparent surfaces and nominal lever sweep.
python -B check.py RESOURCES
"""
from pathlib import Path
import numpy as np,sys,struct
from hashlib import sha256
folder=Path(sys.argv[1])
def norm(x):return np.linalg.norm(x,axis=-1)
def read(data,offset=0):
 n,k=struct.unpack_from('<ii',data,offset)
 v=np.frombuffer(data,'<f4',n*7,offset+8).reshape(-1,7).astype(float)
 t=np.frombuffer(data,'<i4',k,offset+8+28*n).reshape(-1,3)
 assert t.min()>=0 and t.max()<n and np.isfinite(v).all()
 return v,t,offset+8+28*n+k*4
def check(v,t):
 p=v[:,:3];n=v[:,3:6]
 assert abs(norm(n)-1).max()<1.e-5
 a,b,c=p[t].transpose(1,0,2)
 A=np.cross(b-a,c-a)
 assert (A*n[t].sum(1)).sum(1).min()>0
 # Optical layers have independent edge normals. Weld identical positions
 # only in this adjacency check. No open boundary or inverted seam allowed.
 x,inv=np.unique(p,axis=0,return_inverse=True)
 q=inv.ravel()[t]
 rows=np.vstack([q[:,[0,1]],q[:,[1,2]],q[:,[2,0]]])
 edges={tuple(pair) for pair in rows}
 assert len(edges)==len(rows)
 assert set(map(tuple,rows[:,::-1]))==edges
 print(len(v),'render vertices',len(t),'triangles',len(x),'welded locations',
       'min face area mm2',round(float(norm(A).min()*5.e5),4))
 kind=int(v[:,6].min());first=p[v[:,6]==kind];second=p[v[:,6]==kind+1]
 thick=norm(first-second)*1000
 assert np.allclose(thick,2.7 if kind==0 else 5.25,atol=.0003)
 print('outer-inner mm',round(float(thick.min()),5),round(float(thick.max()),5))
def shell(data):
 a,t,i=read(data)
 b,f,j=read(data,i)
 assert len(data)==j
 check(a,t);check(b,f)
print('Optical SHA-256',sha256((folder/'R175CrystalData.bytes').read_bytes()).hexdigest())
shell((folder/'R175CrystalData.bytes').read_bytes())
# Front shell meets the original outside face. Compute the minimum
# outward distance between the metal grip and the original paint, along
# local X at each sampled grip vertex. Trim supports are excluded.
v,t,_=read((folder/'R10Kit.bytes').read_bytes())
tri=v[t,:3]
sel=(tri[:,:,0].min(1)<-.8)&(tri[:,:,1].min(1)<.84)&(tri[:,:,1].max(1)>.72)&(tri[:,:,2].min(1)<-.59)&(tri[:,:,2].max(1)>-.94)
a,b,c=tri[sel].transpose(1,0,2)
e=b-a;f=c-a;det=e[:,1]*f[:,2]-f[:,1]*e[:,2]
def gap(q):
 d=q[:,None,:]-a[None,:,:]
 with np.errstate(all='ignore'):
  u=(d[:,:,1]*f[:,2]-d[:,:,2]*f[:,1])/det
  w=(e[:,1]*d[:,:,2]-e[:,2]*d[:,:,1])/det
  hits=(u>=0)&(w>=0)&(u+w<=1)
  x=a[:,0]+u*e[:,0]+w*f[:,0]
  gaps=np.where(hits,x-q[:,0,None],np.inf)
 return gaps.min(1)
u=.5-.5*np.cos(np.arange(25)*np.pi/24)
angle=np.arange(16)*np.pi/8
u,angle=map(np.ravel,np.meshgrid(u,angle))
r=.24+.76*np.sqrt(np.clip(np.minimum(u,1-u)*15,0,1))
def rounded(v):return np.sign(v)*np.abs(v)**.59
A=r*.0081*rounded(np.cos(angle));B=r*.0096*rounded(np.sin(angle))
x=.958+.013*u+.008*np.sin(np.pi*u);y=.770+.022*u+.002*np.sin(np.pi*u)
metal=np.c_[-x-A+.19*B,y+B,-.690-.185*u]
pivot=np.array([-.958,.770,-.706])
leaf=np.array([-.892,0,.304])
def rotate(q,pivot,yaw):
 c,s=np.cos(np.deg2rad(yaw)),np.sin(np.deg2rad(yaw))
 return (q-pivot)@np.array([[c,0,-s],[0,1,0],[s,0,c]])+pivot
out=[]
for yaw in np.linspace(0,8.4,17):
 p=rotate(metal,pivot,yaw)
 distances=gap(p)
 for opening in [0,15,30,45,63]:
  rotated=rotate(p,leaf,opening)
  assert np.max(abs(rotate(rotated,leaf,-opening)-p))<1e-10
 out.append([round(float(yaw),3),int(np.isfinite(distances).sum()),round(float(distances.min()*1000),3),int(np.sum(distances<=0))])
print('lift degrees / covered samples / min outward gap mm / inside')
for r in out:print(*r)
