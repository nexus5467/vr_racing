"""R14.37. Concentric glass, reflector prisms and formed exhaust rings.
Run: python detail.py SOURCE_RESOURCES OUT_FOLDER
"""
from pathlib import Path
import sys,numpy as np,struct
from hashlib import sha256
def mag(q):return np.linalg.norm(q,axis=-1)
def unit(q):return q/np.maximum(mag(q)[...,None],1e-12)
def dot(a,b):return (a*b).sum(-1)
def cross(v,f):
 a,b,c=v[f,:3].transpose(1,0,2)
 return np.cross(b-a,c-a)
def parts(raw,light):
 n,m=struct.unpack_from('<ii',raw)
 width,ibytes=(5,2) if light else (7,4)
 v=np.frombuffer(raw,'<f4',n*width,8).reshape(-1,width).astype(float)
 f=np.frombuffer(raw,'<u2' if light else '<i4',m,8+n*width*4).reshape(-1,3).astype(int)
 tail=raw[8+n*width*4+m*ibytes:]
 return v,f,tail
def output(v,f,tail,light):
 assert len(v)<65536 and f.size<=(300000 if light else 400000)
 return struct.pack('<ii',len(v),f.size)+v.astype('<f4').tobytes()+f.astype('<u2' if light else '<i4').tobytes()+tail
def frame(v,first):
 pts=v[first:first+48,:3];C=pts.mean(0)
 U=unit(pts[0]-C);W=unit(np.cross(U,pts[12]-C));V=np.cross(W,U)
 assert W[2]<-.89
 return C,U,V,W
def split(v,f,starts,profile,light):
 # Halve each selected 7.5-degree arc and its diagonal, not the axial edge.
 # Keep adjoining optical and material segments independent, matching the
 # tessellation at both copies of a shared circular joint.
 directed=np.stack([f,np.roll(f,-1,1)],axis=2).reshape(-1,2)
 edge,rev=np.unique(np.sort(directed,1),axis=0,return_inverse=True)
 mid=np.full(len(edge),-1)
 additions=[];offset=len(v)
 for s in starts:
  within=(edge[:,0]>=s)&(edge[:,1]<s+profile*48)
  dif=edge[:,1]-edge[:,0]
  # Edges in the ring direction and both kinds of connecting diagonal.
  ids=np.flatnonzero(within&((dif%48==1)|(dif%48==47)))
  a,b=edge[ids].T;P=.5*(v[a]+v[b])
  C,U,V,W=frame(v,s)
  rings=v[s:s+profile*48,:3].reshape(profile,48,3).mean(1)
  center=(rings[(a-s)//48]+rings[(b-s)//48])*.5
  delta=P[:,:3]-center
  P[:,:3]=center+delta/np.cos(np.pi/48)
  if not light:P[:,3:6]=unit(P[:,3:6])
  mid[ids]=offset+np.arange(len(ids));offset+=len(ids);additions.append(P)
 ids=mid[rev.ravel()].reshape(-1,3)
 mask=(ids>=0)@[1,2,4]
 tri=[];parent=[]
 for k in range(8):
  active=np.flatnonzero(mask==k)
  if not len(active):continue
  r=[0,0,1,0,2,2,1,0][k]
  i,j,l=np.roll(f[active],-r,1).T
  p,q,d=np.roll(ids[active],-r,1).T
  if k==0:blocks=[f[active]]
  elif k in (1,2,4):blocks=[np.c_[i,p,l],np.c_[p,j,l]]
  elif k==7:blocks=[np.c_[i,p,d],np.c_[p,j,q],np.c_[d,q,l],np.c_[p,q,d]]
  else:blocks=[np.c_[i,p,l],np.c_[p,j,q],np.c_[p,q,l]]
  tri.extend(blocks);parent.extend([active]*len(blocks))
 P=np.vstack([v]+additions);T=np.vstack(tri)
 ref=unit(cross(v,f))[np.concatenate(parent)]
 assert dot(unit(cross(P,T)),ref).min()>.94
 return P,T
def detail(raw,light):
 v,f,tail=parts(raw,light)
 if light:
  assert len(v)==7844 and len(f)==11136
  bases=np.arange(4)*1961
  P,T=split(v,f,bases,22,True)
 else:
  assert len(v)==34720 and len(f)==37302 and not tail
  bases=np.array([19192,20825,22458,24091])
  P,T=split(v,f,bases-8*48,16,False)
 out=[P];tri=[T];index=len(P)
 # Revolution through measured profile knots. For the light cups, use
 # faceted radial flutes on the lower return around the red light guide.
 def lathe(center,U,V,W,points,code,N,grooves=0):
  nonlocal index
  theta=np.arange(N)*2*np.pi/N
  rays=np.cos(theta[:,None])*U+np.sin(theta[:,None])*V
  ring=[]
  for j,(radius,depth,level) in enumerate(points):
   wave=.5+.5*np.cos(theta*grooves) if grooves else np.zeros(N)
   scallop=wave*float(j==2)*.71
   q=(radius*rays+(depth+scallop)[:,None]*W)*.001+center
   ring.append(q)
  pos=np.vstack(ring)
  faces=[]
  for j in range(len(points)-1):
   a=j*N+np.arange(N);b=j*N+np.roll(np.arange(N),-1)
   faces.extend([np.c_[a,b,a+N],np.c_[b,b+N,a+N]])
  faces=np.vstack(faces)
  widths=np.repeat(np.array(points)[:,2],N)
  if light:
   val=np.c_[pos,np.full(len(pos),code),widths]
  else:
   FN=unit(cross(pos,faces));normals=np.zeros_like(pos)
   for col in faces.T:np.add.at(normals,col,FN)
   val=np.c_[pos,unit(normals),np.full(len(pos),code)]
  tri.append(faces+index);out.append(val);index+=len(val)
 for base in bases:
  C,U,V,W=frame(v,base)
  if light:
   # A retaining wire curls over the existing unlit shoulder.
   lathe(C,U,V,W,[(63.9,4.40,.16),(63.63,5.24,.39),(63.20,5.42,.63),
                  (62.89,5.27,.37),(62.76,4.63,.14)],4,72)
   lathe(C,U,V,W,[(46.2,3.12,.09),(45.95,3.44,.16),(44.8,3.04,.59),
                  (43.85,1.54,.19),(43.59,.76,.08)],5,72,18)
  else:
   # Flared, heat-affected weld behind the rolled outlet. The meniscus
   # intersects the donor steel only at its two hidden seating radii.
   lathe(C,U,V,W,[(53.44,-19.2,0),(54.06,-18.7,0),(54.32,-18.,0),
                  (54.13,-17.36,0),(53.57,-16.7,0)],8,64,8)
   # Secondary inner lip is recessed, facing the bore. Darkens at depth.
   lathe(C,U,V,W,[(41.12,-12.7,0),(40.42,-13.31,0),(39.86,-14.13,0),
                  (40.02,-15.45,0),(41.05,-16.3,0)],10,64)
 O=np.vstack(out);S=np.vstack(tri)
 result=output(O,S,tail,light)
 P,T,other=parts(result,light)
 assert np.isfinite(P).all() and T.max()<len(P) and T.min()>=0
 assert np.array_equal(v,P[:len(v)]) and other==tail
 assert mag(cross(P,T)).min()>1e-13
 if not light:
  assert abs(mag(P[:,3:6])-1).max()<1.e-5
  assert dot(cross(P,T),P[T,3:6].mean(1)).min()>0
 print("tail" if light else "aero","vertices",len(v),len(P),"faces",len(f),len(T),"other bytes",len(tail),sha256(result).hexdigest())
 return result[:len(result)-len(tail)] if tail else result
if __name__=='__main__':
 src,dest=map(Path,sys.argv[1:3])
 assert src.resolve()!=dest.resolve()
 for file in ['R152TailFit.bytes','R155AeroData.bytes']:
  data=detail((src/file).read_bytes(),'Tail' in file)
  (dest/('R177Ruby.bytes' if 'Tail' in file else 'R177Outlet.bytes')).write_bytes(data)
  print('runtime component',len(data),sha256(data).hexdigest())
