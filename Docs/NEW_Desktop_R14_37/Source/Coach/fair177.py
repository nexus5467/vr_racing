"""Measure protected smooth islands on the R150 exhibition mesh and its driver donor.
Run fair177.py ASSETS PROBE151 DEST, append --write to regenerate."""
import re
from scipy.spatial.transform import Rotation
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
def fit(name,p,t,world,slot,hall):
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
 if 'Wing' in name:lock|=world[:,1]<.57
 if 'Body' in name:
  # Preserve dashboard, wheel wells, glass attachment, seat and wiper.
  x,y,z=world.T
  band=[.659,.768,.715][slot-9]
  exterior=((abs(x)>band)&(y>.54)&(N[:,0]*np.sign(x)>.5))|((y>[1.377,1.4,1.727][slot-9])&(N[:,1]>.6))
  exterior|=(np.abs(z)>[1.95,2.05,2.06][slot-9])&(y>.5)&(N[:,2]*np.sign(z)>.55)
  lock|=~exterior
 if lock.all():return None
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
 mx=.00105 if 'Body' in name else .0013 if 'Bumper' in name else .00185 if 'Hood' in name else .00144
 if not hall:mx=min(mx,.00072)
 cap=np.minimum(mx,.056*dist)
 D=np.rint(N*np.clip(d,-cap,cap)[:,None]*1e6).astype(int)
 for loop in range(24):
  pos=p+D*1e-6;A=area(pos,t)
  bad=((dot(unit(A),fn)<.995)|(dot(A,fn)<size(F)*.93))&(size(F)>1e-12)
  if not bad.any():break
  ids=np.unique(t[bad]);D[ids]=np.rint(.45*D[ids]).astype(int)
  if loop>=15:D[np.unique(t[np.isin(t,ids).any(1)])]=0
 assert not bad.any()
 # Original driving meshes have few interior vertices. On these smaller
 # meshes, reject steps that sharpen the 95th percentile of the surrounding
 # edges. Never relax hard edges, imported seams or locked positions.
 mask=(bend<21)&(length>.002)&((~lock[i])|(~lock[j]))
 if not hall and mask.any():
  def score(v):
   b=delta(unit(v))[mask]
   return np.percentile(b,95)+.33*np.median(b)+.08*np.mean(b**2)
  current=score(A)
  for vertex in np.flatnonzero(size(D)>0):
   saved=D[vertex].copy()
   for frac in [0,-.45,.5]:
    before=D[vertex].copy();D[vertex]=np.rint(saved*frac)
    test=area(p+D*1.e-6,t)
    rejected=(dot(unit(test),fn)<.995)|(dot(test,fn)<size(F)*.93)
    trial=score(test)
    if (rejected&(size(F)>1.e-12)).any() or trial>current:D[vertex]=before
    else:current=trial
  pos=p+D*1.e-6;A=area(pos,t)
 B=G[:,~lock];normal=guide(pos,t)
 normal[~lock]+=spsolve((B.T@B+eye((~lock).sum())*.082).tocsc(),-B.T@(G@normal))
 normal=unit(normal)
 used=~lock
 if not hall:
  # Keep atlas and tangent splits, blend only compatible normal directions.
  smooth=(size(normal)>.99)&(dist>.001)
  if 'Body' in name:smooth&=exterior
  if 'Hood' in name:smooth&=N[:,1]>.25
  smooth[q[bend>=23,:2].ravel()]=False
  smooth[t[(fn[:,None]*N[t]).sum(-1).min(1)<.92].ravel()]=False
  used=used|smooth
 ids=np.flatnonzero(used&(size(normal)>.99))
 assert np.array_equal(pos[lock],p[lock])
 if len(ids)==0:return None
 coeff=np.rint(normal*32760).astype(int)
 rows=[]
 for k in ids:
  rows.append(struct.pack('<H3f6h',k,*(p[k]-p[0]),*D[k],*coeff[k]))
 out=struct.pack('<BB',hall,len(name))+name.encode()+struct.pack('<ii',n,len(rows))+b''.join(rows)
 mask=(bend<21)&(length>.002)&((~lock[i])|(~lock[j]))
 after=delta(unit(A))
 stats=np.array([np.percentile(x[mask],[50,95]) for x in (bend,after)]) if mask.any() else np.zeros((2,2))
 print('hall' if hall else 'driver',name,len(p),len(t),len(ids),int((size(D)>0).sum()),'max mm',round(size(D).max()*.001,4),'edges',mask.sum(),'bend p50/p95',stats.round(3).tolist(),
  'area floor',round(float(np.min((dot(A,fn)/(size(F)+1e-25))[size(F)>1e-12])),4))
 return out

assets=Path(sys.argv[1])
def hierarchy(path):
 names={};transforms={};mapping={}
 for k,i,body in re.findall(r'^--- !u!(1|4) &(\d+)\n(.*?)(?=^--- !u!|\Z)',path.read_text('utf-8-sig'),re.M|re.S):
  if k=='1':
   name=re.search('  m_Name: (.*)',body)
   if name:names[i]=name[1]
   continue
  game=re.search(r'm_GameObject: {fileID: (\d+)',body)
  if not game:continue
  def vec(key):return [float(x.split(':')[1]) for x in re.search('  m_Local'+key+': {([^}]+)}',body)[1].split(',')]
  transform=np.eye(4)
  transform[:3,:3]=Rotation.from_quat(vec('Rotation')).as_matrix()@np.diag(vec('Scale'))
  transform[:3,3]=vec('Position')
  transforms[i]=(re.search(r'm_Father: {fileID: (\d+)',body)[1],transform)
  mapping[i]=game[1]
 rev={names.get(m,''):k for k,m in mapping.items()}
 def world(name,stand=None):
  key=rev[name]; matrix=np.eye(4)
  while key!=stand:
   parent,local=transforms[key]
   if parent=='0':break
   matrix=local@matrix
   key=parent
  return matrix
 return world
scene=assets/'Scenes/NEW_R147_Showroom.unity'
hall=hierarchy(scene)
ids=re.findall(r'root: {fileID: (\d+)}\s+prefab: ',scene.read_text('utf-8-sig'))

records=[]
for slot in [9,10,11]:
 for name,v,t in meshes(Path(sys.argv[2])/(str(slot)+'.dat')):
  if not re.match(r'^(PG86|G34|GMS_4x4)_(Body$|Hood|Bumper_([FB](_[0-9]|ront|ear))$|Trunk$|Wing_[LR]$)',name):continue
  if len(t)%9:continue
  base=t.reshape(-1,9,3)[:,:3,0]
  n=base.max()+1
  M=hall(name,ids[slot])
  assert np.allclose(np.linalg.norm(M[:3,:3],axis=0),1,atol=.0002)
  local=(v-M[:3,3])@np.linalg.inv(M[:3,:3]).T
  for mode in [True,False]:
   if mode and slot==9 and name not in ('PG86_Body','PG86_Trunk'):continue
   record=fit(name,local if mode else local[:n],t if mode else base,v if mode else v[:n],slot,mode)
   if record:records.append(record)
raw=struct.pack('<ii',177,len(records))+b''.join(records)
print('records',len(records),'bytes',len(raw),'sha256',hashlib.sha256(raw).hexdigest())
dest=Path(sys.argv[3])
if '--write' in sys.argv:dest.write_bytes(raw)
assert dest.read_bytes()==raw
