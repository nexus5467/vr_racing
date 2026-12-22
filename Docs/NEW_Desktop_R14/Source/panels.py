"""Shape the two fender crowns, rebuild both rolled lips and filter the reflection normals on individual panels."""
from surface import *
from scipy.spatial import cKDTree
from scipy.interpolate import UnivariateSpline
def edges(t):
 return np.unique(np.sort(np.stack([t,np.roll(t,1,1)],-1).reshape(-1,2),axis=1),axis=0,return_counts=True)
def labels(e,n):
 return connected_components(coo_matrix((np.ones(len(e)),e.T),shape=(n,n)),directed=False)[1]
def metric(a,t):
 q=a[t,:3]
 fn=np.cross(q[:,1]-q[:,0],q[:,2]-q[:,0]);ctr=q.mean(1)
 n=a[t,3:6].mean(1)
 bad=np.sum(unit(fn)*n,1)<0
 wing=(np.hypot(ctr[:,1]-.317,ctr[:,2]-1.3577)<.56)&(abs(ctr[:,0])>.78)
 return [len(a),len(t),int(np.sum(norm(fn)<1.e-10)),int(bad.sum()),int(np.sum(bad&wing))]
def rebuild(old,t):
 base=np.load('reference.npz')['base']
 a=old.copy()
 assert base.shape==a.shape
 e,c=edges(t);l=labels(e,len(a));v=base[:,:3];n=base[:,3:6];p=a[:,:3]
 _,m=np.unique(v,axis=0,return_inverse=True);m=m.ravel()
 rad=np.hypot(v[:,1]-.36,v[:,2]-1.357)
 ang=np.arctan2(v[:,2]-1.357,v[:,1]-.36)
 # Keep every vertex of the original panel boundary. The two folded strips have
 # their own severely compressed triangles in R13 and will be replaced entirely.
 result=[];rim=np.zeros(len(a),bool)
 for side,h in [(-1,15),(1,245)]:
  z=np.flatnonzero((l==11)&np.isin(m,m[l==h]));z=z[ang[z].argsort()]
  assert len(z)==183 and np.min(np.diff(ang[z]))>.0001
  rim[z]=True
  result.append((side,z))
  sample=ang[z];xs=side*v[z,0]
  spline=UnivariateSpline(sample,xs,k=3,s=.000074,ext=3)
  loc=(v[:,0]*side>.68)&(rad<.764)&(v[:,1]>.108)
  j=np.flatnonzero(loc)
  src=v[j];r=rad[j];q=ang[j]
  x=src[:,0]*side
  ref=np.interp(q,sample,rad[z]);d=r-ref
  influence=ramp(abs(q),1.702,1.15)*ramp(x,.714,.899)*ramp(d,.219,.006)
  # Displace the YZ plane uniformly at the edge to retain the section ordering.
  dy=-.043+(.394-ref)*np.cos(q)
  dz=.0007+(.394-ref)*np.sin(q)
  along=np.interp(q,sample,xs)
  crown=spline(q)-.0006
  slope=.084+.213*np.exp(-((q-.053)/.657)**2)
  target=crown-slope*d
  factor=ramp(d,.054,.006)*ramp(x-along,-.092,-.035)
  newx=x+(target-x)*factor
  p[j]=src+np.stack([(newx-x)*side,dy,dz],axis=1)*influence[:,None]
  # Shape the normal across the crown but keep the stamped hood line.
  dx=spline.derivative()(q)+(.426/.657**2)*(q-.053)*np.exp(-((q-.053)/.657)**2)*d
  radial=np.stack([-side*slope,np.cos(q),np.sin(q)],axis=1)
  tangent=np.stack([side*dx,-np.sin(q)*(.394+d),np.cos(q)*(.394+d)],axis=1)
  guide=unit(np.cross(radial,tangent))*side
  mix=(ramp(d,.068,.017)*ramp(side*n[j,0],.25,.79)*influence)[:,None]
  a[j,3:6]=unit(n[j,0:3]*(1-mix)+guide*mix)
 # Compact-support tangent smoothing on the continuous shell. Coincident split
 # normals at the bonnet, door and headlamp never share a neighbourhood.
 n=a[:,3:6]
 ids=np.flatnonzero((np.bincount(l)[l]>=95)&(~np.isin(l,[15,245])))
 dist,idx=cKDTree(p[ids]).query(p[ids],k=78);idx=ids[idx]
 d=np.sum(n[idx]*n[ids,None],2)
 local=abs(p[ids,0])
 r=np.hypot(p[ids,1]-.317,p[ids,2]-1.3577)
 wing=ramp(r,.74,.53)*ramp(local,.688,.87)*ramp(p[ids,1],.15,.33)
 w=.047+.014*wing
 weights=np.exp(-(dist/w[:,None])**2)*ramp(d,.743,.971)*(l[idx]==l[ids,None])
 blend=(.44+.20*wing)*ramp(p[ids,1],.112,.23)
 for _ in range(3):
  target=unit(np.einsum('ij,ijk->ik',weights,n[idx]))
  n[ids]=unit(n[ids]+(target-n[ids])*blend[:,None])
 t=t[~np.isin(l[t[:,0]],[15,245])]
 # Give the return a distinct radius, then tuck a shadowed flange under it.
 for side,z in result:
  pos=p[z];normal=n[z]
  tangent=unit(np.gradient(pos,axis=0))
  distance=np.r_[0,np.cumsum(norm(np.diff(pos,axis=0)))]
  kernel=np.exp(-((distance[:,None]-distance[None,:])/.028)**2)*np.gradient(distance)[None,:]
  tangent=unit(kernel@tangent)
  normal=unit(kernel@normal)
  n[z]=normal
  inward=unit(np.cross(tangent,normal)*side)
  rings=[z]
  R=.00335
  for k in range(1,10):
   a0=min(k,7)*np.pi/14
   extra=[0]*8+[.004,.018]
   delta=-R*np.sin(a0)*inward-(R*(1-np.cos(a0))+extra[k])*normal
   coords=pos+delta
   ns=normal*np.cos(a0)-inward*np.sin(a0)
   rings.append(len(a)+np.arange(len(z)))
   a=np.vstack([a,np.c_[coords,unit(ns),np.full(len(z),k/9)]])
  for outer,inner in zip(rings,rings[1:]):
   f=np.vstack([np.c_[outer[:-1],outer[1:],inner[:-1]],np.c_[outer[1:],inner[1:],inner[:-1]]])
   t=np.vstack([t,f if side>0 else f[:,::-1]])
 used,j=np.unique(t,return_inverse=True)
 a=a[used];t=j.reshape(-1,3)
 # At narrow shut-line bevels, constrain interpolated normals to the visible
 # hemisphere. Split only bevels where the required adjustment is incompatible.
 q=a[t,:3]
 face=unit(np.cross(q[:,1]-q[:,0],q[:,2]-q[:,0]))
 n=a[:,3:6]
 for _ in range(14):
  align=np.sum(n[t].mean(1)*face,1)
  ids=np.flatnonzero(align<.026)
  if not len(ids):break
  change=np.zeros_like(n)
  np.add.at(change,t[ids],((.038-align[ids])[:,None]*face[ids])[:,None,:])
  n[:]=unit(n+change/np.maximum(1,norm(change)[:,None]/.035))
 # Give residual sharp return faces independent shading, leaving positions intact.
 cut=np.flatnonzero(np.sum(n[t].mean(1)*face,1)<.01)
 print('separate bevel faces',len(cut))
 if len(cut):
  new=a[t[cut]].copy()
  new[:,:,3:6]=face[cut,None]
  t[cut]=np.arange(len(a),len(a)+3*len(cut)).reshape(-1,3)
  a=np.vstack([a,new.reshape(-1,7)])
 return a,t
if __name__=='__main__':
 old,tri,tail=mesh(Path('R13Kit.bytes').read_bytes())
 print('R13',metric(old,tri))
 a,t=rebuild(old,tri)
 print('R14',metric(a,t))
 Path('R14Kit.bytes').write_bytes(pack(a,t)+tail)
