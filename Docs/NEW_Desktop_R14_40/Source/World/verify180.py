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

stats=Counter()
peak=0
groups={}
for k,v,t in stream():
 if k!=5:continue
 q=v[v[:,6].astype(int)==26].reshape(-1,4,7)
 counts=Counter()
 entry=np.zeros(3)
 for p in q:
  c=(p[0,:3]+p[2,:3])*.5
  n=p[0,3:6]
  if np.ptp(p[:,1])<1.86:
   entry=c; key=(int(np.rint(c[0]*10)),int(np.rint(c[2]*10)))
   assert key not in groups and 0<=key[1]<10000
   groups[key]=[];counts['door']+=1
  else:
   delta=c-entry
   offset=delta@delta
   assert abs(delta@n)<.02
   delta=v[:,:3]-c
   across=delta[:,2]*n[0]-delta[:,0]*n[2]
   depth=delta@n
   block=(v[:,1]>=2.817)&(v[:,1]<=3.89)&(np.abs(delta[:,0])<=.75)&(np.abs(delta[:,2])<=.75)&(depth>.03)&(depth<.4)&(np.abs(across)<.402)
   if np.any(block):groups[key].append('O');counts['blocked']+=1;continue
   if .95<offset<1.05 or 8.27<offset<8.77:groups[key].append('P');counts['box']+=1
   elif 3.7<offset<4.1:groups[key].append('B');counts['bench']+=1
   else:groups[key].append('-');counts['plain']+=1
 profiles=7*len(q)+9*counts['door']+3*counts['bench']+2*counts['box']
 limit=len(v)+profiles*8+56*counts['box']
 peak=max(limit,peak)
 assert limit<=65535
 counts['new_triangles']=counts['box']*48+counts['bench']*30
 stats+=counts
print('Store tiles',stats,'max vertices',peak)


print(Counter(''.join(g) for g in groups.values()))
assert stats==Counter(new_triangles=2028,blocked=70,door=68,box=26,bench=26,plain=26)
assert {''.join(g) for g in groups.values()}=={'O','OOO','PB-'}
doors=sorted(k for k,g in groups.items() if 'P' in g)
assert len(doors)==26
