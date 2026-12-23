from pathlib import Path
import numpy as np,struct
with Path('R144Sides.bytes').open('rb') as f:
 for i in range(20):
  n,m=struct.unpack('<ii',f.read(8))
  if not n:continue
  v=np.fromfile(f,'<f4',n*7).reshape(n,7)
  t=np.fromfile(f,'<u2',m).reshape(-1,3)
  assert np.all(np.isfinite(v)) and len(t)==len(np.unique(np.sort(t,axis=1),axis=0))
  a,b,c=v[t,:3].transpose(1,0,2)
  ns=np.cross(b-a,c-a)
  area=np.linalg.norm(ns,axis=1)*.5
  count=[]
  for sign in [-1,0,1]:
   mask=v[t[:,0],6]==sign
   edge=v[t[mask],5].mean(1)
   assert np.all(v[t[mask],6]==sign)
   count.append(round(100*area[mask][edge<.006].sum()/area[mask].sum(),2))
  assert np.all(area>0)
  print(i,n,len(t),*count)
 assert not f.read()
