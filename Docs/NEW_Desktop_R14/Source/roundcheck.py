"""Measure the finished rim in CAB3 at opposite cross-section points. Units mm."""
import json,struct,csv
from pathlib import Path
import numpy as np
def read(path):
 result={}
 with path.open('rb') as f:
  assert f.read(8)==b'CAB3'+struct.pack('<i',20)
  for i in range(20):
   f.read(180)
   for k in range(2):
    n,t=struct.unpack('<ii',f.read(8))
    q=np.fromfile(f,dtype=[('p','<3f4'),('n','3i1'),('slot','u1'),('ao','u1'),('tag','u1')],count=n)
    if k:result[i]=q
    f.seek(t*2,1)
  assert not f.read()
 return result
def measure(a,start,stations,sides):
 q=a[start:start+stations*sides]
 assert (q['slot']==1).all()
 v=q['p'].astype('f8').reshape(stations,sides,3)*1000
 half=sides//2
 ctr=v.mean(1)
 diameter=np.linalg.norm(v[:,:half]-v[:,half:],axis=2)
 r=np.linalg.norm(ctr[:,:2],axis=1)
 c=np.roll(ctr,-1,axis=0)-ctr
 c/=np.linalg.norm(c,axis=1,keepdims=True)
 turn=np.degrees(np.arccos(np.clip((c*np.roll(c,1,axis=0)).sum(1),-1,1)))
 return diameter.min(),diameter.max(),r.mean(),np.ptp(r),turn.max()
if __name__=='__main__':
 import sys
 old=read(Path(sys.argv[1]))
 new=read(Path(sys.argv[2]))
 output=Path(sys.argv[3])
 dimensions=json.loads(Path(sys.argv[4]).read_text())
 rads={1:179,6:174,7:173,9:169,12:170,13:163,17:162}
 with output.open('w',encoding='utf8',newline='') as stream:
  w=csv.writer(stream,lineterminator='\n')
  w.writerow(['id','profile','previous_min_mm','previous_max_mm','current_min_mm','current_max_mm','round_radius_mm','round_radius_spread_mm','max_station_turn_deg'])
  for key,f in dimensions.items():
   i=int(key)
   before=measure(old[i],f['start'],224,28)
   test=measure(new[i],f['start'],f['stations'],f['sides'])
   assert max(abs(test[j]-f['diameter_mm']) for j in [0,1])<.0001
   if i in rads:assert abs(test[2]-rads[i])<.0001 and test[3]<.0001
   style='circle' if i in rads else 'D' if i in (0,15) else 'superellipse'
   w.writerow([key,style]+[f'{v:.5f}' for v in [*before[:2],*test[:2]]]+([f'{v:.6f}' for v in test[2:4]] if i in rads else ['',''])+[round(test[4],4)])
 print(output.read_text())
