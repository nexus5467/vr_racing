"""Read the project mesh stream directly, verify R179 strip assignment and tile limits."""
import pathlib,numpy as np,sys,struct
from collections import Counter
root=pathlib.Path(sys.argv[1])/'NEW_R10/Resources'
hits=Counter()
peak=0
for key in ['R10Places','R160Highlands']:
 raw=(root/(key+'.bytes')).read_bytes(); at=0
 while at<len(raw):
  k,count,index=struct.unpack_from('<iii',raw,at);at+=12
  v=np.frombuffer(raw,'<f4',count*7,offset=at).reshape(-1,7)
  at+=28*count
  triangles=np.frombuffer(raw,'<i4',index,offset=at).reshape(-1,3)
  at+=4*index
  assert np.isfinite(v).all() and triangles.min()>=0 and triangles.max()<count
  if k not in [0,5]:
   hits['alpine_trees_vertices']+=int(np.isin(v[:,6].astype(int),[7,9,11,21,25]).sum())
   hits['limestone_vertices']+=int((v[:,6].astype(int)==24).sum())
   continue
  if k==0:
   uv=np.zeros(count,'f')
   for name,typ in [('path',15.42),('toe',18.08),('coping',18.45),('cover',18.)]:
    mask=np.abs(v[:,6]-typ)<.001
    if name=='cover':mask&=(v[:,4]>.98)&(np.abs(v[:,1]-2.816)<.003)
    ix=np.flatnonzero(mask).reshape(-1,4)
    assert (np.diff(ix)==1).all()
    if len(ix)==0:continue
    lengths=np.linalg.norm(v[ix[:,0],:3]-v[ix[:,3],:3],axis=1)
    if name=='cover':
     assert np.allclose(lengths,.59,atol=.001)
     assert np.allclose(np.linalg.norm(v[ix[:,0],:3]-v[ix[:,1],:3],axis=1),1.95,atol=.001)
     uv[ix]=[-1,-2,-130,-129]
    else:
     seg=np.clip(np.round(1.07*lengths),1,48)
     uv[ix]=np.stack([seg*0-1,seg*0-129,-129-seg,-1-seg],axis=1)
    hits[name]+=len(ix)
   controls=uv[triangles]<0
   assert (controls.all(axis=1)==controls.any(axis=1)).all()
   strips=-1-uv[uv<0]; decoded=strips-128*(strips>=128)
   assert ((decoded>=0)&(decoded<=48)).all()
  win=np.flatnonzero(v[:,6].astype(int)==26).reshape(-1,24 if k==0 else 4)
  assert (np.diff(win)==1).all()
  door=np.abs(v[win[:,0],1]-v[win[:,2],1])<1.86
  hits['upper' if k==0 else 'shop']+=len(win)
  grip=0 if k==0 else int(door.sum())
  hits['grip']+=grip
  profiles=len(win)*(3 if k==0 else 7)+9*grip
  capacity=count+8*profiles
  assert capacity<=65535
  peak=max(peak,capacity)
  hits['trim_triangles']+=profiles*10
 assert at==len(raw)
print(dict(hits))
print('Peak city vertices',peak,'new grip and skirting triangles',40*hits['grip'])
assert hits['toe']==hits['path']==hits['coping']==786 and hits['cover']==33
