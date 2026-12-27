from pathlib import Path
import numpy as np, re,struct,sys
root=Path(sys.argv[1])
destination=Path(sys.argv[3]);destination.mkdir(parents=True,exist_ok=True)
meshes=root/'NEW_R08_Garage/Meshes'
slots=[0,15,1,15,16,0,1,15,16]
names=['','ClassicV8Fastback','ElectricSportsSaloon','Hypercar','PocketRocketHatch','RallyHatchback','TargaSportsCar','TrackDayCoupe','WidebodyDriftCoupe']
def read(slot):
 b=(meshes/(names[slot]+'_Body.asset')).read_text('utf8')
 field=lambda p: re.search(p+r': ([^\n]+)',b).group(1)
 fmt='<u4' if int(field("m_IndexFormat")) else '<u2'
 offset,size,base,first,vc=map(int,re.findall('firstByte: (\\d+)\\s+indexCount: (\\d+)\\s+topology: 0\\s+baseVertex: (\\d+)\\s+firstVertex: (\\d+)\\s+vertexCount: (\\d+)',b)[slots[slot]])
 t=np.frombuffer(bytes.fromhex(field('m_IndexBuffer')),fmt,count=size,offset=offset).astype(int)+base
 a=np.frombuffer(bytes.fromhex(field('_typelessdata')),dtype='<f4').reshape(int(field("m_VertexCount")),-1)
 return a,t.reshape(-1,3)

from scipy.sparse import coo_matrix,diags
from scipy.sparse.linalg import spsolve
from io import BytesIO
def length(x):return np.sqrt((x*x).sum(1))
def dot(x,y):return (x*y).sum(1)
def unit(x):return x/np.maximum(length(x)[:,None],1e-12)
def ang(x,y):return np.rad2deg(np.arccos(np.clip(dot(x,y),-1,1)))
def ramp(x,a,b):
 x=np.clip((x-a)/(b-a),0,1)
 return x*x*(3-2*x)
def block(slot,label,vertices,idx,normals):
 p=BytesIO()
 p.write(struct.pack('<iii',slot,len(vertices),len(idx)))
 p.write(bytes([len(label)]));p.write(label.encode('ascii'))
 for k in [0,len(vertices)//2,len(vertices)-1]:p.write(vertices[k,:3].astype('<f4').tobytes())
 records=np.empty(len(idx),dtype=[("id","<i4"),("n","<i2",(3,))])
 records["id"]=idx;records["n"]=np.rint(normals*32767)
 p.write(records.tobytes())
 return p.getvalue()
def track(slot):
 mesh,tri=read(slot);indices,f=np.unique(tri,return_inverse=True);f=f.reshape(-1,3)
 v,n=mesh[indices,:3].astype(float),unit(mesh[indices,3:6].astype(float))
 nv=len(v);z=np.zeros(nv)
 a=np.stack([f,np.roll(f,-1,1),np.roll(f,1,1)],-1).reshape(-1,3)
 edges,inv,counts=np.unique(np.sort(a[:,:2],axis=1),axis=0,return_counts=True,return_inverse=True)
 links=np.argsort(inv.ravel())[np.cumsum(counts)[counts==2,None]-[2,1]]
 i,j=edges[counts==2].T
 k,l=a[links,2].T
 d=v[j]-v[i];span=length(d)
 def across(p):
  u=dot(p-v[i],d)/np.maximum(1.e-15,span**2)
  return u,length(p-v[i]-u[:,None]*d)
 x,h=across(v[k]);y,g=across(v[l])
 cols=np.stack([i,j,k,l],axis=-1)
 fn=unit(np.cross(v[f[:,1]]-v[f[:,0]],v[f[:,2]]-v[f[:,0]]))
 theta=ang(fn[links[:,0]//3],fn[links[:,1]//3])
 h=np.maximum(h,1e-8);g=np.maximum(g,1e-8)
 weights=np.stack([(x-1)/h+(y-1)/g,-x/h-y/g,1/h,1/g],axis=-1)
 def rough(n):
  delta=(n[cols]*weights[:,:,None]).sum(1)
  return length(delta-n[i]*dot(delta,n[i])[:,None])

 exposed=z[cols].max(1)<.005
 inside=v[i,1]>.18
 subset=exposed&inside


 lengths=length((v[k]-v[l]))
 maxangle=np.maximum.reduce([ang(n[i],n[j]),ang(n[i],n[k]),ang(n[i],n[l]),
  ang(n[j],n[k]),ang(n[j],n[l]),ang(n[k],n[l])])
 restrict=np.zeros(nv,dtype=bool)
 restrict[np.unique(edges[counts!=2])]=True
 restrict[edges[counts==2][(theta>=24)|(span<.00001)].ravel()]=True
 restrict[z>.00001]=True
 protect=restrict.copy()
 # Keep a one-ring buffer on the outer moulding and jamb.
 np.logical_or.at(restrict,edges[:,0],protect[edges[:,1]])
 np.logical_or.at(restrict,edges[:,1],protect[edges[:,0]])
 good=subset&(theta<19)&(maxangle<29)&(span>.001)&(np.minimum(h,g)>.001)
 good&=(np.max(np.abs(np.c_[x,y]),axis=1)<3.25)
 coeff=weights[good]
 scale=np.clip(np.sqrt(span[good]/(h[good]+g[good])),.46,1.6)
 scale*=(1-ramp(theta[good],6,19))*(1-ramp(maxangle[good],10,29))
 scale*=np.minimum(.033, .9/np.sqrt(np.sum(coeff**2,axis=1)))
 H=coo_matrix(((scale[:,None]*coeff).ravel(),(np.repeat(np.arange(len(coeff)),4),cols[good].ravel())),shape=(len(coeff),nv)).tocsr()
 B=H.T@H
 q=~restrict
 A=B[q][:,q]+diags(np.full(q.sum(),.34))
 delta=np.zeros_like(n)
 delta[q]=spsolve(A.tocsc(),-(B@n)[q])
 amount=np.minimum(1,.054/np.maximum(length(delta),1e-9))
 next_n=unit(n+delta*amount[:,None])
 next_n[restrict]=n[restrict]
 # Reject incident triangles whose original facing would be compromised.
 for step in range(4):
  bad=(dot(fn,next_n[f].mean(1))<=0)&(dot(fn,n[f].mean(1))>0)
  if not bad.any():break
  next_n[f[bad].ravel()]=n[f[bad].ravel()]

 select=(ang(n,next_n)>.06)&~restrict
 next_n[~select]=n[~select]
 next_n[select]=unit(np.rint(next_n[select]*32767))
 sample=good&(~restrict[cols].any(1))
 assert np.array_equal(next_n[restrict],n[restrict])
 before,after=[np.percentile(rough(q)[sample],95) for q in [n,next_n]]
 print(slot,'changed',select.sum(),'pins',restrict.sum(),'sample',sample.sum(),'P95 %.4f %.4f (%+.2f%%)'%(before,after,100*(after/before-1)))
 a=mesh
 file=names[slot]+'_Body.asset'
 data=(meshes/file).read_bytes()
 start=data.index(b'_typelessdata: ',data.index(b'm_VertexData:'))+len(b'_typelessdata: ')
 offsets=(indices[select,None]*a.shape[1]+np.arange(3,6)[None,:])*8+start
 offsets=(offsets[:,:,None]+np.arange(8)).ravel()
 code=np.frombuffer(next_n[select].astype('<f4').tobytes().hex().encode('ascii'),dtype=np.uint8)
 verify=np.frombuffer(data,np.uint8).copy()
 assert (verify[offsets].tobytes().lower()==a[indices[select],3:6].astype('<f4').tobytes().hex().encode('ascii'))
 verify[offsets]=code
 changed=np.flatnonzero(verify!=np.frombuffer(data,np.uint8))
 assert len(changed)>0 and np.isin(changed,offsets).all()
 (destination/file).write_bytes(verify.tobytes())
 probe=indices[select][np.argmax(ang(n[select],next_n[select]))]
 p=next_n[np.searchsorted(indices,probe)]
 print('probe',slot,len(a),probe,*np.round(p,6))
 return block(slot,'Body',a,[probe],p.reshape(1,3))

directory=Path(sys.argv[2])
from pathlib import Path
import numpy as np, struct,sys
def load(i):
 f=open(directory/('%02d.dat'%i),'rb')
 l=(directory/('%02d.tsv'%i)).read_text('utf-8-sig').splitlines()
 read=lambda n:np.fromfile(f,'<f4',n)
 num=lambda:struct.unpack('<i',f.read(4))[0]
 e=read(12).reshape(3,4)
 r={}
 for row in l[1:]:
  name,k,pos,mat,valid=row.split('\t')
  m=read(12).reshape(3,4)
  n=num()
  if n:
   v=read(3*n).reshape(-1,3);x=v@m[:,:3].T+m[:,3]
   t=[np.fromfile(f,'<i4',num()).reshape(-1,3) for _ in range(num())]
   r[name]=(x,t,m,mat.split(','),v)
  elif name not in r:r[name]=(None,None,m,[],None)
 assert not f.read()
 return e,r

def native(slot):
 _,r=load((slot-9)*2+13)
 count,total,dup=0,0,0
 for name,(x,t,m,mats,v) in r.items():
  if v is None or 'Light' in name or 'Glass' in name or 'Turn' in name:continue
  if not ('_Bumper' in name or '_Door' in name or '_Hood' in name or name.endswith('_Body') or '_Trunk' in name or '_Wing' in name):continue
  if not mats[0].startswith(('M_S34_2','M_PG86_2','M_GMS_4x4_MainMtl')):continue
  face=t[0];u,inv=np.unique(face,return_inverse=True)
  v=v.astype(float)
  x,b,counts=np.unique(v[u],axis=0,return_inverse=True,return_counts=True)
  b=b.ravel()
  a=x[b[inv.ravel()]].reshape(-1,3,3)
  fn=unit(np.cross(a[:,1]-a[:,0],a[:,2]-a[:,0]))
  normals=np.zeros_like(x)
  dx=(np.roll(a,-1,axis=1)-a).reshape(-1,3)
  dy=(np.roll(a,1,axis=1)-a).reshape(-1,3)
  angles=ang(unit(dx),unit(dy))
  cols=b[inv.ravel()]
  np.add.at(normals,cols,fn.repeat(3,0)*angles[:,None])
  normals=unit(normals)
  deviation=ang(fn.repeat(3,0),normals[cols])
  peak=np.zeros(len(x));np.maximum.at(peak,cols,deviation)
  sel=(peak[b]<21)&(peak[b]>.16)&(counts[b]>1)
  if t[1:]:
   sel&=~np.isin(u,np.concatenate([i.ravel() for i in t[1:]]))
  if sel.sum()<2:continue
  count+=1;total+=sel.sum();dup+=len(np.unique(b[sel]))
  yield block(slot,name,v,u[sel],normals[b[sel]])
 print(slot,'native parts',count,'eligible split vertices',total,'positions',dup)
allparts=[track(s) for s in range(1,9)]
for s in range(9,12):allparts+=list(native(s))
buf=struct.pack('<ii',168,len(allparts))+b''.join(allparts)
print(len(buf),len(allparts))
Path(sys.argv[4]).write_bytes(buf)
