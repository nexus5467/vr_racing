from pathlib import Path
import numpy as np, struct, sys, zlib
from scipy.ndimage import gaussian_filter
from concurrent.futures import ThreadPoolExecutor

def meshes(f):
 with open(f,'rb') as stream:
  while True:
   size=stream.read(4)
   if not size:break
   name=stream.read(int.from_bytes(size,'little')).decode('utf8')
   n,k=struct.unpack('<ii',stream.read(8))
   p=np.fromfile(stream,'<f4',n*3).reshape(-1,3)
   t=np.fromfile(stream,'<i4',k).reshape(-1,3)
   assert np.isfinite(p).all() and abs(p).max()<20 and t.min()>=0 and t.max()<len(p),name
   yield name,p,t


import fast_simplification as simplify
# NEW R14.37. Each body is taken from the actual exhibit scan in local metres.
# Preserve separate masses for the shell, transparent panels, liners and wheels.
folder=Path(sys.argv[1]);dst=Path(sys.argv[2])
def norm(a):
 return a/np.maximum(1e-10,np.linalg.norm(a,axis=-1,keepdims=True))
def group(i,k):
 a=k.lower()
 if i==0:
  return {'Exhibit 0':1,'Exhibit 2':2,'Exhibit 3':2,'Exhibit 5':2,'windshield_car':3,'interior_car':4,'Exhibit 7':4}.get(k,0)
 if a.startswith('wheel_'):return 2
 if i<9:return 1 if k=='Body' else 0
 if not k.startswith(('PG86_','G34_','GMS_')):return 0
 if 'light' in a or 'glass' in a:return 3
 if any(w in a for w in ('_body','bumper','wing','hood','door','spoiler','trunk','mirror')):return 1
 return 0
def sub(p,f,n):
 # Weld split seams in the capture mesh only.
 p,inv=np.unique(np.round(p,4),axis=0,return_inverse=True)
 f=inv.ravel()[f]
 good=(f[:,0]!=f[:,1])&(f[:,1]!=f[:,2])&(f[:,2]!=f[:,0])
 f=f[good]
 if len(f)>n:
  # Coarse pre-clustering prevents tiny disconnected parts exhausting the budget.
  z=.018
  while z<.19:
   keys,idx=np.unique(np.rint(p/z).astype(np.int32),axis=0,return_inverse=True)
   idx=idx.ravel()
   g=idx[f];g=g[(g[:,0]!=g[:,1])&(g[:,1]!=g[:,2])&(g[:,2]!=g[:,0])]
   g=g[np.unique(np.sort(g,axis=1),axis=0,return_index=True)[1]]
   if len(g)<n*2.5:break
   z*=1.28
  m=np.bincount(idx)
  p=np.stack([np.bincount(idx,d)/m for d in p.T],1)
  f=g
  if len(f)>n:p,f=simplify.simplify(p.astype('f8'),f.astype('i4'),target_count=n,agg=9)
 p=np.array(p,float)
 return p,f
def body(i):
 parts={k:[] for k in range(1,5)}
 for k,p,f in meshes(folder/(str(i)+'.dat')):
  kind=group(i,k)
  if kind:parts[kind].append((p,f))
 arrays=[];indices=[];base=0
 for kind,items in parts.items():
  if not items:continue
  p=np.vstack([a[0] for a in items])
  offs=np.cumsum([0]+[len(a[0]) for a in items])
  f=np.vstack([a[1]+o for a,o in zip(items,offs)])
  p,f=sub(p,f,{1:1950,2:485,3:228,4:280}[kind])
  a,b,c=p[f].transpose(1,0,2)
  fn=np.cross(b-a,c-a)
  good=np.linalg.norm(fn,axis=1)>1e-7
  f=f[good]
  normal=np.zeros_like(p)
  for corner in f.T:np.add.at(normal,corner,fn[good])
  normal=norm(normal)
  ids,ix=np.unique(f,return_inverse=True);p=p[ids];normal=normal[ids]
  v=np.zeros(len(p),dtype=[('p','<f4',3),('n','i1',3),('k','u1')])
  v['p']=p;v['n']=np.rint(normal*127);v['k']=kind
  assert np.isfinite(p).all() and len(p)+base<65000
  arrays.append(v.tobytes());indices.append((ix.flatten()+base).astype('<u2').tobytes());base+=len(p)
 v=b''.join(arrays);ids=b''.join(indices)
 assert base>500 and len(v)==base*16 and len(ids)>600
 print(i,'vertices',base,'faces',len(ids)//6,'parts',[len(parts[k]) for k in parts])
 return struct.pack('<ii',base,len(ids)//2)+v+ids
blob=b'R177'+b''.join(body(i) for i in range(12))
dst.write_bytes(blob)
print('bytes',len(blob))
