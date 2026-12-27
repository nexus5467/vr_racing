"""R14.35. Offline correction for PG86 R150 gallery surfaces. Python, NumPy, SciPy.
Run: python coach.py Probe151/9.dat [destination.bytes]
"""
import sys,numpy as np,struct,hashlib
from pathlib import Path
from scipy.sparse import coo_matrix,eye
from scipy.sparse.linalg import spsolve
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
def size(v):return np.linalg.norm(v,axis=-1)
def unit(v):return v/np.maximum(size(v)[:,None],1e-14)
def dot(a,b):return np.einsum("ij,ij->i",a,b)
def area(p,t):
 a,b,c=p[t].transpose(1,0,2)
 return np.cross(b-a,c-a)
def guide(p,t):
 raw=area(p,t);fn=unit(raw)
 result=np.zeros_like(p)
 for j in range(3):
  a,b,c=np.roll(t,j,axis=1).T
  weight=np.arctan2(size(raw),dot(p[b]-p[a],p[c]-p[a]))
  np.add.at(result,a,fn*weight[:,None])
 return unit(result)
def fit(name,p,t):
 n=len(p)
 C=np.stack([t,np.roll(t,-1,1),np.roll(t,1,1)],-1).reshape(-1,3)
 edges,idx,cnt=np.unique(np.sort(C[:,:2],axis=1),axis=0,return_inverse=True,return_counts=True)
 lines=np.argsort(idx.ravel())[np.cumsum(cnt)[cnt==2,None]-[2,1]]
 i,j=edges[cnt==2].T;k,l=C[lines,2].T;q=np.c_[i,j,k,l]
 F=area(p,t);fn=unit(F)
 def delta(normals):
  a,b=normals[lines//3].transpose(1,0,2)
  return np.rad2deg(np.arccos(np.clip(dot(a,b),-1,1)))
 bend=delta(fn)
 _,inv,copies=np.unique(p.round(5),axis=0,return_inverse=True,return_counts=True)
 lock=copies[inv.ravel()]>1
 lock[edges[cnt!=2].ravel()]=1
 lock[q[bend>=23,:2].ravel()]=1
 dist=np.full(n,np.inf)
 for a in edges.T:np.minimum.at(dist,a,size(p[edges[:,0]]-p[edges[:,1]]))
 lock|=dist<.001
 N=guide(p,t)
 lock[t[(fn[:,None]*N[t]).sum(-1).min(1)<.74].ravel()]=1
 # Preserve the rolled arch and tyre boundary, the upper bonnet louvres
 # and rear belt mating edges. Do not change any material split.
 if 'Wing' in name:lock|=p[:,1]<.57
 if 'Hood' in name:lock|=N[:,1]<.25
 dx=p[j]-p[i];length=size(dx)
 def foot(u):
  x=dot(p[u]-p[i],dx)/np.maximum(length**2,1e-15)
  return x,np.maximum(size(p[u]-p[i]-dx*x[:,None]),1e-12)
 x,h=foot(k);y,g=foot(l)
 rot=np.c_[(x-1)/h+(y-1)/g,-x/h-y/g,1/h,1/g]
 active=(bend<21)&(length>.002)&(np.minimum(h,g)>.001)&(np.maximum(abs(x-.5),abs(y-.5))<2.1)&(~lock[q].all(1))
 wt=np.minimum(.060,1/size(rot))*np.sqrt(np.clip(length/(h+g),.28,2.5))*np.minimum(1,np.maximum(0,21-bend)/8)
 wt*=1.+(6.8 if 'Bumper_F' in name else 2.6)*np.exp(-bend*1.55)
 Q=q[active];coeff=rot[active]*wt[active,None]
 def H(data):
  return coo_matrix((data.ravel(),(np.arange(len(Q)).repeat(4),Q.ravel())),shape=(len(Q),n)).tocsr()
 G=H(coeff)
 avg=unit(N[Q].sum(1))
 B=H(coeff*(N[Q]*avg[:,None]).sum(-1))[:,~lock]
 d=np.zeros(n)
 d[~lock]=spsolve((B.T@B+eye((~lock).sum())*.052).tocsc(),-B.T@dot(G@p,avg))
 mx=.00145 if 'Bumper' in name else .00205 if 'Hood' in name else .00161
 cap=np.minimum(mx,.056*dist)
 D=np.rint(N*np.clip(d,-cap,cap)[:,None]*1e6).astype(int)
 for loop in range(24):
  pos=p+D*1e-6;A=area(pos,t)
  bad=(dot(unit(A),fn)<.995)|(dot(A,fn)<size(F)*.93)
  if not bad.any():break
  ids=np.unique(t[bad]);D[ids]=np.rint(.45*D[ids]).astype(int)
  if loop>=15:D[np.unique(t[np.isin(t,ids).any(1)])]=0
 assert not bad.any()
 B=G[:,~lock];normal=guide(pos,t)
 normal[~lock]+=spsolve((B.T@B+eye((~lock).sum())*.082).tocsc(),-B.T@(G@normal))
 normal=unit(normal)
 ids=np.flatnonzero((~lock)&(size(normal)>.99))
 assert len(ids)>0 and np.array_equal(pos[lock],p[lock])
 coeff=np.rint(normal*32760).astype(int)
 rows=[]
 for k in ids:
  rows.append(struct.pack('<H3f6h',k,*(p[k]-p[0]),*D[k],*coeff[k]))
 out=struct.pack('<B',len(name))+name.encode()+struct.pack('<ii',n,len(rows))+b''.join(rows)
 mask=(bend<21)&(length>.002)&((~lock[i])|(~lock[j]))
 after=delta(unit(A))
 stats=np.array([np.percentile(x[mask],[50,95]) for x in (bend,after)])
 print(name,len(p),len(t),len(ids),int((size(D)>0).sum()),'max mm',round(size(D).max()*.001,4),'edges',mask.sum(),'bend p50/p95',stats.round(3).tolist(),
  'area floor',round(float(np.min(dot(A,fn)/size(F))),4))
 return out
if __name__=='__main__':
 names=['PG86_Hood_2','PG86_Wing_L','PG86_Wing_R','PG86_Bumper_F_2','PG86_Bumper_B_1']
 records={name:fit(name,p,t) for name,p,t in meshes(sys.argv[1]) if name in names}
 raw=struct.pack('<ii',175,len(names))+b''.join(records[n] for n in names)
 print('bytes',len(raw),'sha256',hashlib.sha256(raw).hexdigest())
 if len(sys.argv)>2:Path(sys.argv[2]).write_bytes(raw)
