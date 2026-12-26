"""R14.16 bench: apply the wheel-frame plane to the actual packed R155 data.
This test validates the projection math; the engine smoke test validates binding."""
from pathlib import Path
import struct
import numpy as np
import sys
raw=Path(sys.argv[1]).read_bytes()
roster=[253,227,247,259,217,235,251,246,239,207,243,196]
def smooth(a,b,x):
 t=np.clip((x-a)/(b-a),0,1)
 return t*t*(3-2*t)
def read(slot):
 offset=struct.unpack_from('<i',raw,4+4*slot)[0]
 nv,nt=struct.unpack_from('<ii',raw,offset)
 attr=np.frombuffer(raw,dtype=[('xyz','<i2',3),('normal','i1',3),('rgba','u1',4),('kind','u1'),('ao','u1')],count=nv,offset=offset+8)
 return attr['xyz']*.00001,attr['kind']
def deform(v,kind,n,d,lip):
 result=v.copy()
 if d<=1e-6:return result
 tyre=(kind==3)|(kind==4)
 p=v[tyre].copy()
 r=np.linalg.norm(p[:,1:],axis=1)
 down=-(p[:,1:]@n[1:])/np.maximum(.1,r)
 wall=smooth(lip+.003,.283,r)*(1-smooth(.295,.320,r))
 b=smooth(.72,.971,down)*wall
 p[:,0]+=np.sign(p[:,0])*min(.0085,.38*d)*b
 channel=np.where((abs(p[:,0])<.071)&(r>.319),np.maximum(0,.325-r),0)
 ov=d-.325-p@n+channel
 ease=np.maximum(0,.002-abs(ov))
 lift=np.maximum(0,ov)+ease*ease/.008
 p[:,1:]+=n[1:]*((np.maximum(lift,.13*d*b))/max(.22,n[1:]@n[1:]))[:,None]
 result[tyre]=p
 return result
for k,rim in enumerate(roster):
 p,t=read(k*2);c,j=read(k*2+1)
 rigid=(t!=3)&(t!=4)
 stat=.325*(.03+.015*(259-rim)/63)
 spans=[];bulges=[]
 for scale in (.78,1,1.17):
  for ang in (0,.045,.15):
   for phi in np.arange(0,6.28,.19):
    n=np.array([np.sin(ang)*scale,np.cos(ang)*np.cos(phi),np.cos(ang)*np.sin(phi)])
    for load in (0,.3,1,1.56):
     d=stat*load
     m=deform(p,t,n,d,rim*.001)
     assert np.array_equal(c,deform(c,j,n,d,rim*.001))
     assert np.array_equal(p[rigid],m[rigid])
     if not load:
      assert np.array_equal(p,m);continue
     gap=m@n+.325-d
     assert min(gap)>=-1e-7,(k,min(gap))
     assert min(gap)<.0002,(k,min(gap))
     if ang==0 and load==1:
      spans.append(np.ptp(m[gap<.0003,1:]@[-n[2],n[1]]))
      bulges.append(np.max(abs(p[:,0]-m[:,0])))
 print('%2d static sag %.2f mm, patch %.1f..%.1f mm, max bulge %.2f mm'%(k,stat*1000,min(spans)*1000,max(spans)*1000,max(bulges)*1000))
print('all tests passed')
