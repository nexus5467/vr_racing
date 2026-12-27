"""R14.37 S34 screen ray check. Run with a folder containing Probe151/10.dat.
Static car meshes only. No claim about UI overlays, FOV, stereo or runtime performance.
"""
from pathlib import Path
import numpy as np, struct, sys
def meshes(f):
 with open(f,'rb') as stream:
  while True:
   size=stream.read(4)
   if not size:break
   name=stream.read(int.from_bytes(size,'little')).decode('utf8')
   n,k=struct.unpack('<ii',stream.read(8))
   p=np.fromfile(stream,'<f4',n*3).reshape(-1,3).astype(np.float64)
   t=np.fromfile(stream,'<i4',k).reshape(-1,3)
   assert np.isfinite(p).all() and abs(p).max()<20 and t.min()>=0 and t.max()<len(p),name
   yield name,p,t
stand=np.array([0,.13718177,.018342495])
def trace(eye,xoff,zoff):
 x,y=np.meshgrid(np.linspace(-.0694,.0694,27),np.linspace(-.0289,.0289,13))
 off=np.array([0,.13718177,.018342495]); tar=off+[.092+xoff,.951,.486+zoff]+np.c_[x.ravel(),y.ravel(),np.zeros(x.size)]
 d=tar-eye
 out=np.zeros(len(d),bool)
 for n,p,t in meshes(Path(sys.argv[1])/'10.dat'):
  if not n in ['G34_Body','R150 cabin','Dashboard','R150 steering']:continue
  low=np.minimum(eye,tar.min(0));high=np.maximum(eye,tar.max(0))
  faces=p[t];valid=(faces.min(1)<=high).all(1)&(faces.max(1)>=low).all(1)
  if not valid.any():continue
  A,B,C=faces[valid].transpose(1,0,2)
  X=B-A;Y=C-A; normal=np.cross(X,Y)
  g=(normal*d[:,None]).sum(2)
  u=((A-eye)*normal).sum(1)/(g+1.e-28)
  h=eye+u[:,:,None]*d[:,None,:]
  xx=((np.cross(h-A,Y))*normal).sum(2)
  yy=((np.cross(X,h-A))*normal).sum(2)
  den=(normal*normal).sum(1)
  hits=((u>0)&(u<.99999)&(den>0)&(xx>=0)&(yy>=0)&(xx+yy<=den)).any(1)
  if hits.any():print(n,hits.sum(),'/',len(hits),end=' ')
  out|=hits
 print('total',out.sum(),'/',len(d))
 return out.sum()
# S34_Race.prefab FirstPerson_CameraPos + Player Target, gallery photo pose.
drivers=stand+np.array([.408,1.082,-.184])+[0,-.001,.317]
for label,delta,eye,sx,sz in [('booth',0,stand+[.408,1.107,-.229],-.035,-.010),
                               ('player',0,drivers,-.019,-.008),
                               ('left',-.032,drivers,-.019,-.008),
                               ('right',.032,drivers,-.019,-.008)]:
 print(label,'baseline',end=' ')
 assert trace(eye+[delta,0,0],0,0)>0
 print(label,'revised',end=' ')
 assert trace(eye+[delta,0,0],sx,sz)==0
