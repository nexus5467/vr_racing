"""R14.36 moving pull clearances on the new near shell. Units in metres.
Run python -B handle.py R174Studio.bytes
"""
import numpy as np,sys
from pathlib import Path
from build import read,pairs
v,t,_=read(Path(sys.argv[1]).read_bytes())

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
u=.5-.5*np.cos(np.arange(33)*np.pi/32)
angle=np.arange(20)*np.pi/10
u,angle=map(np.ravel,np.meshgrid(u,angle))
tip=np.maximum(0,1-np.minimum(u,1-u)*.185/.013)
r=np.sqrt(1-.991*tip*tip)
def rounded(v):return np.sign(v)*np.abs(v)**.66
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
 distances=np.concatenate([gap(x) for x in np.array_split(p,10)])
 for opening in [0,15,30,45,63]:
  rotated=rotate(p,leaf,opening)
  assert np.max(abs(rotate(rotated,leaf,-opening)-p))<1e-10
 out.append([round(float(yaw),3),int(np.isfinite(distances).sum()),round(float(distances.min()*1000),3),int(np.sum(distances<=0))])
print('lift degrees / covered samples / min outward gap mm / inside')
for r in out:print(*r)
assert min(x[2] for x in out)>.5 and max(x[3] for x in out)==0
