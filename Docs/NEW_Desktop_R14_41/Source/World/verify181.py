from pathlib import Path
import struct, sys
import numpy as np
from collections import Counter
assets=Path(sys.argv[1])/'NEW_R10/Resources'
def stream(name='R10Places'):
 raw=(assets/(name+'.bytes')).read_bytes()
 at=0
 while at<len(raw):
  k,count,index=struct.unpack_from('<iii',raw,at);at+=12
  v=np.frombuffer(raw,'<f4',count*7,offset=at).reshape(-1,7)
  at+=28*count
  indices=np.frombuffer(raw,'<i4',index,offset=at).reshape(-1,3)
  at+=4*index
  yield k,v,indices
 assert at==len(raw)

def entries():
 idx=0
 for k,v,t in stream():
  if k!=5:continue
  panes=v[v[:,6].astype(int)==26].reshape(-1,4,7)
  groups=np.flatnonzero(np.ptp(panes[:,:,1],axis=1)<1.86)
  for f,g in zip(groups,[*groups[1:],len(panes)]):
   q=panes[f:g]
   door=(q[0,0,:3]+q[0,2,:3])*.5;normal=q[0,0,3:6];side=np.array([-normal[2],0,normal[0]])
   corners=q[:,:,:3].reshape(-1,3)@side
   width=np.ptp(corners);center=door+(.5*(corners.min()+corners.max())-door@side)*side
   key=int(round(float(door[0])*10))*10000+int(round(float(door[2])*10))
   kind=(key*13^(key>>4)^(key>>10))%8
   yield idx,key,kind,width,center,normal,side,v,t,door
   idx+=1

from PIL import Image
from collections import Counter
folder=Path(__file__).resolve().parent
root=folder.parent/'Assets/NEW_R10'
if not root.exists():root=assets.parent
material=Image.open(root/'Resources/R181Shops.png')
assert material.size==(1024,1024) and material.mode=='RGBA'
face=np.asarray(material)
for row in range(8):
 p=face[128*row:128*(row+1)]
 assert p[4:100,6:556,3].min()==255 and p[5:123,583:673,3].min()==255
 for l in (701,860):
  mask=p[7:115,l:l+148,3]
  assert mask.max()==255 and mask.min()==0 and (mask>127).sum()>1200
keymatch=(root/'Runtime/R172City.cs').read_text(encoding='utf8')
counts=Counter()
maxv=0
for k,v,t in stream():
 if k!=5:continue
 count=len(v)
 ids=np.flatnonzero(v[:,6].astype(int)==26).reshape(-1,4)
 assert (np.diff(ids)==1).all()
 groups=np.flatnonzero(np.ptp(v[ids][:,:,1],axis=1)<1.86)
 seated=0
 for a,b in zip(groups,[*groups[1:],len(ids)]):
  q=v[ids[a:b]];assert len(q) in [2,4]
  door=(q[0,0,:3]+q[0,2,:3])*.5
  n=q[0,0,3:6]
  side=np.array([-n[2],0,n[0]])
  key=int(round(float(door[0])*10))*10000+int(round(float(door[2])*10))
  kind=(key*13^(key>>4)^(key>>10))%8
  counts['trade'+str(kind)]+=1
  clear=('case '+str(key//10000)+'*10000+'+str(key%10000)+':') in keymatch
  if clear:
   assert len(q)==4
   seated+=1
  span=q[:,:,:3]@side
  center=(np.max(span)+np.min(span))*.5
  delta=(q[1,0,:3]+q[1,2,:3])*.5-door
  compact=len(q)==2
  assert (delta@delta<2)==compact
  nominal=door@side+np.sign(delta@side)*(.446 if compact else 1.433)
  assert abs(center-nominal)<.003,(center,nominal)
  # Camera facing towards the wall. Image +X equals up cross forward.
  for sign in (-1,1):
   right=np.cross([0,1,0],-side*sign)
   assert right@(-sign*n)>.998
  counts['compact' if compact else 'wide']+=1
  counts['signs']+=1;counts['blades']+=2;counts['open']+=1;counts['products']+=len(q)-1
  counts['stacks' if kind in [3,5,7] else 'bags']+=int(clear)
  for slot in range(len(q)):
   value=26+(kind+(.125 if slot==0 else .875 if slot==2 else .375))*.125
   single=float(np.float16(value))
   assert int(single+.01)==26 and int((single%1)*8)==kind
 profiles=len(ids)*7+len(groups)*9+seated*(7+2)
 vertices=count+8*profiles+seated*14*4+len(groups)*8
 assert vertices<=65535
 maxv=max(maxv,vertices)
 counts['newTriangles']+=len(groups)*4+seated*40
 counts['storeDetails']+=profiles*10+seated*28+len(groups)*4
assert counts['products']==148 and counts['signs']==68 and counts['newTriangles']==1312
print(dict(counts))
print('Largest tile vertices',maxv,'verify sign handedness, bounded UV, 8 atlas rows and mesh counts passed')
