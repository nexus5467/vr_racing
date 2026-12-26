"""Conservative clearance of rotating wheel/disc versus a fixed caliper.
Run with Python + NumPy and the R155RimData.bytes file as the only argument.
Bounds are in millimetres at the nominal 325 mm rolling radius, before fitting.
"""
from pathlib import Path
import sys,struct
import numpy as np
data=Path(sys.argv[1]).read_bytes()
assert data[:4]==b'R155'
offset=np.frombuffer(data,'<u4',25,4)
assert offset[-1]==len(data)
def geometry(j):
 q=int(offset[j])
 n,m=struct.unpack_from('<II',data,q)
 assert n<20000 and m%3==0 and 8+15*n+2*m==offset[j+1]-q
 xyz=np.ndarray((n,3),dtype='<i2',buffer=data,offset=q+8,strides=(15,2)).astype(float)/100
 ts=np.frombuffer(data,'<u2',m,q+8+15*n).reshape(-1,3)
 assert ts.max()<n and np.isfinite(xyz).all()
 return xyz[ts]
def limits(tri):
 # Min projected distance along the centroid direction bounds the inner
 # radius from below. Outer radius is maximal at a vertex.
 yz=tri[:,:,1:]
 center=yz.mean(axis=1)
 radial=center/np.maximum(1e-8,np.linalg.norm(center,axis=1))[:,None]
 rlo=np.maximum(0,np.einsum('ijk,ik->ij',yz,radial).min(1))
 rhi=np.linalg.norm(yz,axis=2).max(1)
 return tri[:,:,0].min(1),tri[:,:,0].max(1),rlo,rhi
for k in range(12):
 wheel,pad=geometry(2*k),geometry(2*k+1)
 assert pad[:,:,2].max()<0
 assert abs(np.linalg.norm(wheel[:,:,1:],axis=2).max()-325)<.015
 assert abs(abs(wheel[:,:,0]).max()-125)<.015
 x0,x1,r0,r1=limits(wheel)
 u0,u1,v0,v1=limits(pad)
 bound=999
 for j in range(0,len(pad),32):
  sl=slice(j,j+32)
  dx=np.maximum(u0[sl,None]-x1,x0-u1[sl,None])
  dr=np.maximum(v0[sl,None]-r1,r0-v1[sl,None])
  bound=min(bound,np.maximum(dx,dr).min())
 print('%02d wheel=%d caliper=%d clearance lower bound %.4f mm'%(k,len(wheel),len(pad),bound))
 assert bound>0
