from pathlib import Path
import struct, sys
import numpy as np
from collections import Counter
assets=Path(sys.argv[1])/'NEW_R10/Resources'
def stream(name='R10Places'):
 raw=(assets/(name+'.bytes')).read_bytes()
 at=0
 while at<len(raw):
  k,count,index=struct.unpack_from('<iii',raw,at);at+=12
  v=np.frombuffer(raw,'<f4',count*7,offset=at).reshape(-1,7)
  at+=28*count
  indices=np.frombuffer(raw,'<i4',index,offset=at).reshape(-1,3)
  at+=4*index
  yield k,v,indices
 assert at==len(raw)

def entries():
 idx=0
 for k,v,t in stream():
  if k!=5:continue
  panes=v[v[:,6].astype(int)==26].reshape(-1,4,7)
  groups=np.flatnonzero(np.ptp(panes[:,:,1],axis=1)<1.86)
  for f,g in zip(groups,[*groups[1:],len(panes)]):
   q=panes[f:g]
   door=(q[0,0,:3]+q[0,2,:3])*.5;normal=q[0,0,3:6];side=np.array([-normal[2],0,normal[0]])
   corners=q[:,:,:3].reshape(-1,3)@side
   width=np.ptp(corners);center=door+(.5*(corners.min()+corners.max())-door@side)*side
   key=int(round(float(door[0])*10))*10000+int(round(float(door[2])*10))
   kind=(key*13^(key>>4)^(key>>10))%8
   yield idx,key,kind,width,center,normal,side,v,t,door
   idx+=1

if __name__=='__main__':
 geom=[a[:, :3][tri] for k,a,tri in stream() if k in [0,5]]
 tri=np.concatenate(geom).astype('f')
 lo=tri.min(axis=1);hi=tri.max(axis=1)
 def visible(orig,target):
  mask=((lo<=np.maximum(orig,target))&(hi>=np.minimum(orig,target))).all(axis=1)
  v=tri[mask]
  e1=v[:,1]-v[:,0];e2=v[:,2]-v[:,0];r=(target-orig)
  p=np.cross(r,e2)
  den=(e1*p).sum(axis=1)
  t=orig-v[:,0]
  q=np.cross(t,e1)
  inv=1/np.where(abs(den)>.000001,den,1)
  a=(t*p).sum(axis=1)*inv;b=(r*q).sum(axis=1)*inv
  distance=(q*e2).sum(axis=1)*inv
  return not np.any((a>=0)&(b>=0)&(a+b<=1)&(distance>.001)&(distance<.984)&(abs(den)>.000001))
 for i,key,h,w,c,n,s,v,t,door in entries():
  if i not in [1,13,22,27,49,51,52,53,60,63,64,65,66,67]:continue
  scene=[]
  for off in [1.35,-1.35,0]:
   origin=c+n*4.85+s*off;origin[1]=3.95
   vals=[]
   for y,z in [(5.66,.19),(4.21,.1)]:
    vals.append(sum(visible(origin,c+s*x+z*n+[0,y-c[1],0]) for x in np.linspace(-w*.49,w*.49,9)))
   scene.append((off,origin.round(2),vals))
  print(i,h,c.round(2),scene)
