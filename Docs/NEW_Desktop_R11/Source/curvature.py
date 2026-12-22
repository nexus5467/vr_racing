import numpy as np
from scipy.interpolate import UnivariateSpline
from math import sin,cos
from inspect10 import get
def unit(x):return x/np.maximum(1e-12,np.linalg.norm(x,axis=-1,keepdims=True))
def blend(x):
 a=np.clip(x,0,1)
 return a*a*(3-2*a)
def trace(side):
 v,fs=get(4);p,ids=np.unique(np.round(v,5),axis=0,return_inverse=True)
 f=ids.reshape(-1)[fs[0]];edges=np.vstack([np.c_[f[:,j],f[:,(j+1)%3]] for j in range(3)])
 e,count=np.unique(np.sort(edges,axis=1),axis=0,return_counts=True)
 a=p[np.unique(e[count==1])]
 r=np.hypot(a[:,1]-.36,a[:,2]-1.357);t=np.arctan2(a[:,2]-1.357,a[:,1]-.36)
 ok=(a[:,0]*side>.892)&(r<.421)&(abs(t)<1.55);idx=np.argsort(t[ok])
 return t[ok][idx],r[ok][idx],side*a[ok][idx,0]
def form(side):
 t,r,x=trace(side)
 f=UnivariateSpline(t,x,s=.000061,k=3,ext=3)
 return f
def split(a,t):
 # Longest-edge splits are shared by the adjacent faces, including coincident split normals.
 for j in range(5):
  p=a[:,:3];edges=np.stack([t,np.roll(t,-1,axis=1)],-1).reshape(-1,2)
  e,idx=np.unique(np.sort(edges,axis=1),axis=0,return_inverse=True)
  mid=(p[e[:,0]]+p[e[:,1]])*.5
  span=np.abs(p[e[:,0]]-p[e[:,1]])
  normdist=np.linalg.norm(span,axis=1)
  d=np.hypot(mid[:,1]-.36,mid[:,2]-1.357)
  active=(d<.539)&(d>.29)&(abs(mid[:,0])>.812)&(mid[:,1]>.285)
  target=.012+.027*blend((d-.421)/.096)
  mask=(normdist>target)&active
  if not np.any(mask):break
  new=(a[e[mask,0]]+a[e[mask,1]])*.5;new[:,3:6]=unit(new[:,3:6])
  tags=np.zeros(len(e),int)-1;tags[mask]=np.arange(len(new))+len(a)
  a=np.vstack([a,new]);ids=tags[idx.reshape(-1)].reshape(-1,3)
  faces=[]
  for z in range(8):
   keep=((ids>=0)@[1,2,4])==z
   if not np.any(keep):continue
   if z==0:faces.append(t[keep]);continue
   rot={1:0,2:1,4:2,3:0,6:1,5:2,7:0}[z]
   u,v,w=np.roll(t[keep],-rot,axis=1).T;A,B,C=np.roll(ids[keep],-rot,axis=1).T
   if z==7:faces.extend([np.c_[u,A,C],np.c_[A,v,B],np.c_[C,B,w],np.c_[A,B,C]])
   elif z in [1,2,4]:faces.extend([np.c_[u,A,w],np.c_[A,v,w]])
   else:faces.extend([np.c_[u,A,w],np.c_[v,B,A],np.c_[A,B,w]])
  t=np.vstack(faces)
 return a,t
def correct(a,t):
 a,t=split(a,t)
 for s in (-1,1):
  tt,rr,xx=trace(s);fit=form(s)
  i=np.flatnonzero((a[:,0]*s>.787)&(a[:,1]>.25)&(abs(a[:,2]-1.357)<.6))
  v=a[i,:3];normal=a[i,3:6]
  r=np.hypot(v[:,1]-.36,v[:,2]-1.357);theta=np.arctan2(v[:,2]-1.357,v[:,1]-.36)
  j=np.clip(np.searchsorted(tt,theta),1,len(tt)-1)
  phi=tt[j]-tt[j-1]
  radius=rr[j]*rr[j-1]*np.sin(phi)/(rr[j]*np.sin(tt[j]-theta)+rr[j-1]*np.sin(theta-tt[j-1])+1.e-10)
  delta=r-radius
  f=blend((1.51-np.abs(theta))/.41)*blend((v[:,0]*s-.814)/.098)*blend((.154-delta)/.101)*blend((.04+delta)/.028)
  dst=v.copy()
  # Roll the edge inward over the last 5 mm, retain a 37 mm wide painted return.
  w=np.clip(delta,0,.105);u=np.clip(w/.043,0,1)
  radius2=.394+delta*.94
  dst[:,1]=.317+radius2*np.cos(theta)
  dst[:,2]=1.3577+radius2*np.sin(theta)
  slope=.107+.174*np.exp(-((theta-.035)/.76)**2)
  belt=fit(theta)+.0063-slope*w-.003*blend((.006-w)/.006)
  belt-=.024*blend((w-.035)/.061)
  sideweight=blend((.095-w)/.056)
  dst[:,0]=v[:,0]*(1-sideweight)+s*belt*sideweight
  a[i,:3]=v+(dst-v)*f[:,None]
  # Central differences of the final rolled section. The crown, return and shoulder
  # share the same tangent field on the visible side of the fold.
  def patch(theta,delta):
   w=np.clip(delta,0,.105)
   radius=.394+delta*.94
   slope=.107+.174*np.exp(-((theta-.035)/.76)**2)
   x=fit(theta)+.0063-slope*w-.003*blend((.006-w)/.006)
   x-=.024*blend((w-.035)/.061)
   return np.column_stack((x*s,.317+radius*np.cos(theta),1.3577+radius*np.sin(theta)))
  step=.00032
  tangent=patch(theta+step,delta)-patch(theta-step,delta)
  radial=patch(theta,delta+step)-patch(theta,delta-step)
  n=unit(np.cross(radial,tangent))*s
  m=f*blend((.103-delta)/.060)*blend((normal[:,0]*s+.05)/.61)
  a[i,3:6]=unit(normal*(1-m[:,None])+n*m[:,None])
  print('Arch',s,len(tt),'landmarks',len(i),'sample vertices')
 return a,t
def wells():
 from coach import Part
 g=Part()
 for side in [-1,1]:
  for axle in [1,-1]:
   pts=[];faces=[];fit=form(side)
   count=104
   for t in np.linspace(-1.802,1.796,count):
    r=.390 if axle==1 else .407
    x=fit(t) if axle==1 else .964-.059*np.sin(t)**4
    x-=.014+.152*blend((abs(t)-1.072)/.531)
    for offset,rad in [(.002,r+.012),(0,r+.002),(-.024,r+.002),(-.164,r+.008),(-.354,r+.011),(-.358,.265),(-.357,.011)]:
     pts.append((side*(x+offset),.317+rad*cos(t),axle*1.3577+rad*sin(t)))
   for j in range(count-1):
    for k in range(6):
     u=j*7+k
     faces.append([u,u+1,u+8,u+7])
   g.group(pts,faces,0,True)
 g.make('InnerArch')
