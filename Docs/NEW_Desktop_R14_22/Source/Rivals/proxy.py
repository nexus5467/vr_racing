"""Rebuild two single-draw 812 proxies from the project R10 and R152 meshes.
Requires Python 3.10+, numpy, scipy, fast-simplification 0.2.0.
python proxy.py path/to/Assets/NEW_R10/Resources output_directory
"""
import sys,struct,zlib,io,hashlib,json
import numpy as np,fast_simplification as fs
from pathlib import Path
from scipy.spatial import cKDTree
r=Path(sys.argv[1]);out=Path(sys.argv[2]);out.mkdir(exist_ok=True,parents=True)
donor=np.load(Path(__file__).with_name('shell.npz'))
def load(name):return (r/(name+'.bytes')).read_bytes()
kit=[];data=load('R10Kit')
while data:
 n,m=struct.unpack_from('<ii',data)
 v=np.frombuffer(data,'<f4',n*7,8).reshape(-1,7);f=np.frombuffer(data,'<i4',m,8+n*28).reshape(-1,3)
 kit.append((v,f));data=data[8+n*28+m*4:]
tail=load('R152TailFit');tn,tm=struct.unpack_from('<ii',tail)
tv=np.frombuffer(tail,'<f4',tn*5,8).reshape(-1,5);tf=np.frombuffer(tail,'<u2',tm,8+tn*20).reshape(-1,3)
front=zlib.decompress(load('R152FrontOptics'),-15);fn,fm=struct.unpack_from('<ii',front,4)
fv=np.frombuffer(front,dtype=[('p','<i2',3),('uv','i1',2),('c','u1')],count=fn,offset=12)
ff=np.frombuffer(front,'<u2',fm,12+fn*9).reshape(-1,3)
shift=np.array([-.0069697,.0516999,.016267])
def norm(q):return q/np.maximum(1e-12,np.linalg.norm(q,axis=1,keepdims=True))
dst=io.BytesIO();report=[]
for lod in [0,1]:
 blocks=[];faces=[];counts={}
 def add(name,p,f,tag,goal,n=None):
  if not len(f):return
  before=np.array(p,float)
  ids,indices=np.unique(f,return_inverse=True)
  p,ix=np.unique(before[ids].round(5),axis=0,return_inverse=True);f=ix.ravel()[indices.reshape(-1,3)]
  m=goal[lod]
  cell={0:(.011,.038),1:(.017,.048),2:(.035,.090),10:(.008,.02)}.get(tag if tag<10 else (10 if tag%2==0 else 11))
  if cell:
   _,labels=np.unique(np.rint(p/cell[lod]),axis=0,return_inverse=True)
   labels=labels.ravel();den=np.bincount(labels)
   p=np.column_stack([np.bincount(labels,weights=axis)/den for axis in p.T])
   f=labels[f];f=f[np.all(np.diff(np.sort(f,axis=1),axis=1)>0,axis=1)]
   f=f[np.unique(np.sort(f,axis=1),axis=0,return_index=True)[1]]
  if len(f)>m:
   p,f=fs.simplify(p,f.astype('i4'),target_count=m,agg=12)
  if not len(f):return
  a,b,c=p[f].transpose(1,0,2);fnorm=np.cross(b-a,c-a)
  ok=np.linalg.norm(fnorm,axis=1)>1e-8
  f=f[ok];fnorm=fnorm[ok]
  if not len(f):return
  use,indices=np.unique(f,return_inverse=True);p=p[use];f=indices.reshape(-1,3)
  # Face-aware transfer. Do not interpolate nearly opposed normals
  # across the thin return of a panel or a machined spoke.
  ref=norm(fnorm)
  accum=np.zeros_like(p)
  for j in range(3):np.add.at(accum,f[:,j],ref)
  accum=norm(accum)
  if n is not None:
   accum=n[cKDTree(before).query(p)[1]]
  per=accum[f]
  co=np.sum(ref[:,None,:]*per,axis=-1)
  smooth=abs(co)>.8
  aligned=np.where((co>=0)[:,:,None],per,-per)
  target=np.where(smooth[:,:,None],aligned,ref[:,None,:])
  # Preserve shared smooth normals and split only highly divergent corners.
  quant=np.rint(target*5).astype('i4')
  keys=np.c_[f.ravel(),quant.reshape(-1,3)]
  unique,indices=np.unique(keys,axis=0,return_inverse=True)
  normals=np.zeros((len(unique),3))
  np.add.at(normals,indices.ravel(),target.reshape(-1,3))
  normals=norm(normals)
  p=p[unique[:,0]]
  f=indices.reshape(-1,3)
  q=np.c_[p,norm(normals),np.full(len(p),tag)]
  blocks.append(q);faces.append(f)
  counts[name]=len(f)
 v,f=kit[0];add('paint',v[:,:3],f,0,(19400,4950),v[:,3:6])
 for name,tag,goal in [('body_car',1,(3600,1100)),('interior_car',2,(2550,670)),('windshield_car',3,(448,134))]:
  add(name,donor[name],donor[name+'Faces'],tag,goal)
 for part,tag,goal in [(1,4,(790,230)),(4,1,(1540,420)),(7,1,(630,144)),(8,5,(1050,235)),(9,1,(715,130))]:
  v,f=kit[part];add('trim'+str(part),v[:,:3],f,tag,goal,v[:,3:6])
 for name,source,fc,selector,tag,goal in [
  ('tail',tv[:,:3]-shift,tf,tv[:,3]==6,6,(1560,480)),
  ('tailglass',tv[:,:3]-shift,tf,tv[:,3]==5,7,(1100,290)),
  ('barrel',tv[:,:3]-shift,tf,tv[:,3]==4,1,(680,182)),
  ('ice',fv['p']*.0001-shift,ff,np.isin(fv['c'],[10,11,12,14]),8,(920,320)),
  ('beam',fv['p']*.0001-shift,ff,fv['c']==15,9,(124,44))]:
  add(name,source,fc[selector[fc[:,0]]],tag,goal)
 # All wheels share one draw with the shell. Tags carry front/back and side.
 for wheel in range(4):
  side=1 if wheel%2 else -1;frontAxle=wheel<2
  offset=np.array([side*(.83 if frontAxle else .85),.324,1.358 if frontAxle else -1.353])
  for part,tag,goal in [(2,10,(1060,265)),(5,11,(520,170))]:
   v,f=kit[part]
   add('wheel'+str(wheel)+'_'+str(part),offset+v[:,:3]*[side,1,1],f,tag+2*wheel,goal,v[:,3:6]*[side,1,1])
 v=np.vstack(blocks).astype('<f4')
 f=np.vstack([a+b for a,b in zip(faces,np.cumsum([0]+[len(m) for m in blocks]))]).astype('<i4')
 assert np.isfinite(v).all() and len(v)<65535 and f.max()<len(v) and f.min()>=0 and np.ptp(v[f,6],axis=1).max()==0
 dst.write(struct.pack('<ii',len(v),f.size));dst.write(v.tobytes());dst.write(f.tobytes())
 report.append({'lod':lod,'vertices':len(v),'triangles':len(f),'parts':counts})
 print(report[-1])
packed=dst.getvalue();report.append({'sha256':hashlib.sha256(packed).hexdigest()})
(out/'R162Pack.bytes').write_bytes(packed)
(out/'proxy.json').write_text(json.dumps(report,indent=2))
