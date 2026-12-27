"""R14.35. Refine the 812 optical blanks. Requires Probe151/0.dat.
Run: python bake.py 0.dat OUTPUT_PATH
"""
import numpy as np,sys,struct,hashlib
from pathlib import Path
def meshes(f):
 with open(f,'rb') as stream:
  while True:
   size=stream.read(4)
   if not size:break
   name=stream.read(int.from_bytes(size,'little')).decode('utf8')
   n,k=struct.unpack('<ii',stream.read(8))
   p=np.fromfile(stream,'<f4',n*3).reshape(-1,3).astype(float)
   t=np.fromfile(stream,'<i4',k).reshape(-1,3)
   yield name,p,t
def norm(x):return np.linalg.norm(x,axis=-1)
def dot(a,b):return np.einsum('ij,ij->i',a,b)
def unit(x):return x/np.maximum(1.e-15,norm(x)[:,None])
def field(p,t):
 a,b,c=p[t].transpose(1,0,2)
 return np.cross(b-a,c-a)
def sides(t):
 e=np.vstack([t[:,[0,1]],t[:,[1,2]],t[:,[2,0]]])
 E,row,idx,count=np.unique(np.sort(e,1),axis=0,return_index=True,return_inverse=True,return_counts=True)
 assert max(count)<=2
 return E,e[row[count==1]],idx.ravel()
def make(p,t,kind):
 # UV and normal splits are welded only within a single exterior optical surface.
 u,i,inv=np.unique(p.round(5),axis=0,return_index=True,return_inverse=True)
 ids,rev=np.unique(inv.ravel()[t],return_inverse=True)
 p=p[i[ids]];t=rev.reshape(-1,3)
 N=np.zeros_like(p);raw=field(p,t);F=unit(raw)
 for k in range(3):
  a,b,c=np.roll(t,k,axis=1).T
  weight=np.arctan2(norm(raw),dot(p[b]-p[a],p[c]-p[a]))
  np.add.at(N,a,F*weight[:,None])
 N=unit(N)
 for _ in range(2 if kind==0 else 1):
  E,rim,inv=sides(t)
  i,j=E.T
  d=p[j]-p[i];avg=unit(N[i]+N[j])
  sag=np.clip(dot(d,N[j]-N[i])*.125,-.00052,.00062)
  # Keep the gasket line exactly at the old housing.
  sag[np.isin(i,rim)&np.isin(j,rim)]=0
  mid=.5*(p[i]+p[j]);new=mid+avg*sag[:,None]
  a,b,c=t.T;x,y,z=(len(p)+inv).reshape(3,-1)
  target=np.vstack([np.c_[a,x,z],np.c_[x,b,y],np.c_[z,y,c],np.c_[x,y,z]])
  src=np.tile(unit(field(p,t)),(4,1))
  for it in range(12):
   q=np.vstack([p,new])
   fail=dot(unit(field(q,target)),src)<.992
   if not fail.any():break
   ids=np.unique(target[fail]);ids=ids[ids>=len(p)]-len(p)
   new[ids]=.5*(mid[ids]+new[ids])
  assert not fail.any()
  t=target;p=q;N=np.vstack([N,avg])
 thick=.0027 if kind==0 else .00525
 E,rim,inv=sides(t)
 count=len(p);xyz=[];faces=[]
 for sign in [1,-1]:
  inside=sign<0
  coords=p-N*(thick if inside else 0)
  xyz.append(np.c_[coords,sign*N,np.full(count,kind+int(inside))])
  faces.append((t[:,::-1]+count) if inside else t)
 # Rolled edge with smooth frame normals and isolated optical channel.
 ids,inv=np.unique(rim,return_inverse=True);i,j=inv.reshape(-1,2).T
 ring=p[ids];direction=N[ids];width=len(ids)
 radial=unit(np.cross(ring[j]-ring[i],direction[i]+direction[j]))
 outward=np.zeros_like(ring)
 np.add.at(outward,i,radial);np.add.at(outward,j,radial)
 outward=unit(outward)
 for k,(depth,bulge,tip) in enumerate([(0,0,.87),(.15,.00024,.31),(.5,.00027,0),(.85,.00024,-.31),(1,0,-.87)]):
  co=ring-direction*(thick*depth)+outward*bulge
  edgeN=unit(outward+direction*tip)
  xyz.append(np.c_[co,edgeN,np.full(width,kind+2)])
  if k==0:continue
  a=2*count+(k-1)*width+i;b=2*count+(k-1)*width+j
  faces.extend([np.c_[b,a,a+width],np.c_[b,a+width,b+width]])
 out=np.vstack(xyz);tri=np.vstack(faces)
 print("type",kind,"points",len(out),"triangles",len(tri),"thickness",thick,
       "min area2",norm(field(out[:,:3],tri)).min(),"normals reversed",
       (dot(field(out[:,:3],tri),out[tri,3:6].mean(1))<0).sum())
 return out,tri
def packet(v,t):return struct.pack('<ii',len(v),t.size)+v.astype('<f4').tobytes()+t.astype('<i4').tobytes()
if __name__=='__main__':
 data={name:(v,t) for name,v,t in meshes(sys.argv[1]) if name in ('body_car','windshield_car')}
 p,t=data['body_car'];v,f=data['windshield_car']
 print(p.shape,t.shape,v.shape,f.shape)
 assert len(p)==45471 and len(v)==306
 L,T=make(p,t[26553:26631],0)
 R,U=make(p,t[26988:27066],0)
 W,F=make(v,f[216:312],3)
 raw=packet(np.vstack([L,R]),np.vstack([T,U+len(L)]))+packet(W,F)
 print(len(raw),hashlib.sha256(raw).hexdigest())
 Path(sys.argv[2]).write_bytes(raw)
