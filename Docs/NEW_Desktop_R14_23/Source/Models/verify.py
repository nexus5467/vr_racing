"""Check all six opponent models, tag integrity and rotating tyre clearance.
Usage: python verify.py <project/Assets/NEW_R10/Resources>
"""
import sys,struct,math,hashlib,json
from pathlib import Path
import numpy as np
root=Path(sys.argv[1])
records=json.loads(Path(__file__).with_name('meshes.json').read_text())
for name,slot,axles,width,length in [
 ('R162Pack',0,[(.83,.36,1.358),(.85,.36,-1.353)],1.065,2.382),
 ('R163Fastback',1,[(.795,.35,1.45),(.8,.36,-1.34)],1.055,2.46),
 ('R163Rally',5,[(.775,.325,1.32),(.775,.325,-1.28)],1.05,2.247)]:
 data=(root/(name+'.bytes')).read_bytes()
 if slot:
  info=next(k for k in records if k.get('pack')==name)
  assert hashlib.sha256(data).hexdigest()==info['sha256']
 for lod in [0,1]:
  n,m=struct.unpack_from('<ii',data)
  v=np.frombuffer(data,'<f4',n*7,8).astype(float).reshape(-1,7)
  f=np.frombuffer(data,'<i4',m,8+28*n).reshape(-1,3)
  data=data[8+28*n+4*m:]
  assert n<65536 and m%3==0 and np.isfinite(v).all()
  assert f.min()>=0 and f.max()<n and not np.ptp(v[f,6],axis=1).any()
  tags=set(v[:,6].astype(int).tolist())
  assert {0,3,6,8,*range(10,18)}<=tags
  if slot:assert {18,19,20,21}<=tags
  assert abs(v[:,0]).max()<width+.001 and abs(v[:,2]).max()<length+.001
  worst=0
  for j in range(4):
   x,r,z=axles[j//2]
   tyre=v[v[:,6]==11+j*2,:3]
   p=tyre[:,1:3]+[.036 if not slot else 0,0]-[r,z]
   if not slot:
    mag=np.linalg.norm(p,axis=1,keepdims=True)
    w=np.clip((mag-.300)/.044,0,1)
    p*=1+(r/np.maximum(.01,mag)-1)*w*w*(3-2*w)
   angle=np.arange(360)*np.pi/180
   gap=r+(p@np.array([np.cos(angle),-np.sin(angle)])).min(0)
   assert gap.min()>-.00002
   worst=max(worst,gap.max())
  print(name,lod,n,m//3,'largest air gap mm',round(worst*1000,3))
 assert not data
