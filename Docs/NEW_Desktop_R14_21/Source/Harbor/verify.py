"""Static geometric audit of R161Cliffs.bytes, including the alternate flat pose."""
from pathlib import Path
import numpy as np
import hashlib,sys,struct
source=Path(sys.argv[1])
C=529.53394
def clip(P,axis,minimum,sign=1):
 Q=[]
 for A,B in zip(P,P[1:]+P[:1]):
  if (A[axis]-minimum)*sign>=0:Q.append(A)
  if (A[axis]-minimum)*(B[axis]-minimum)<0:Q.append(A+(B-A)*(minimum-A[axis])/(B[axis]-A[axis]))
 return Q
def curb(pts,side,flat):
 x=C+23*side;w=11 if side==0 else 6
 mx=-999
 for tri in pts[(pts[:,:,0].min(1)<x+w)&(pts[:,:,0].max(1)>x-w)]:
  p=clip(clip(list(tri),0,x-w),0,x+w,-1)
  for _,y,z in p:
   road=126.
   if side<0:
    f=np.clip((z-2977.3757)/(3050-2977.3757),0,1)
    f2=np.clip((z-3130)/(3201.3757-3130),0,1)
    road+=6*(f*f*(3-2*f)-f2*f2*(3-2*f2))
   if side>0 and not flat:
    if z<3082:road+=.086*(z-3026)**2/112
    elif z<3126:road+=1.958-.055*(z-3096)
    elif z<3137.2:road+=.055*(3137.2-z)**2/22.4
   mx=max(mx,y-road)
 return mx
print('sha256',hashlib.sha256(source.read_bytes()).hexdigest(),'bytes',source.stat().st_size)
total=0
with source.open('rb') as f:
 for i in range(3):
  n,c=struct.unpack('<ii',f.read(8))
  assert n<65536 and 0<c<400000 and c%3==0
  v=np.fromfile(f,'<f4',7*n).reshape(n,7).astype(float)
  t=np.fromfile(f,'<i4',c).reshape(-1,3)
  assert 0<=t.min() and t.max()<n and np.isfinite(v).all()
  assert np.max(abs(np.linalg.norm(v[:,3:6],axis=-1)-1))<.0001
  assert v[:,6].min()>=0 and v[:,6].max()<19
  assert not np.any(np.ptp(np.floor(v[:,6][t]+.001),axis=1))
  total+=len(t)
  print('tier',i,'vertices',n,'faces',len(t),'cumulative_faces',total)
  for flat in (False,True):
   p=v[:,:3].copy()
   if flat:
    x,y,z=p.T
    m=(x>541)&(x<560.2)&(z>3047)&(z<3131)
    weight=((y-108)/14).clip(0,1)
    rise=np.where(z<3089,2.408*(z-3026)**2/3136,1.958-.055*(np.minimum(z,3126)-3096))
    p[m,1]-=(rise*weight**2*(3-2*weight))[m]
   tri=p[t]
   a,b,d=tri.transpose(1,0,2)
   area=np.linalg.norm(np.cross(b-a,d-a),axis=1)
   assert area.min()>1e-6
   x=tri[:,:,0];z=tri[:,:,2]
   forbidden=(x.min(1)<561)&(x.max(1)>544)&(z.min(1)<3097)&(z.max(1)>3081)
   assert not forbidden.any()
   gap=[float(-curb(tri,side,flat)) for side in (-1,0,1)]
   print('flat' if flat else 'jump','gap_intrusions',sum(forbidden),'clearance_m',*[round(g,4) if g<999 else 'outside' for g in gap])
   assert min(gap)>.64
 assert not f.read()
