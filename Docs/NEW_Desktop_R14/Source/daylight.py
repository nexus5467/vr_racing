"""Compile a compact, lane-aware light field. Only the editor needs the survey and route."""
from pathlib import Path
import numpy as np,bpy,struct,sys
from mathutils.bvhtree import BVHTree
from scipy.ndimage import gaussian_filter1d
from scipy.spatial import cKDTree
folder=Path(sys.argv[1] if len(sys.argv)>1 else 'LightBase')
dest=Path(sys.argv[2] if len(sys.argv)>2 else 'R144Light.bytes')
path=np.loadtxt(folder/'routeL.csv',delimiter=',')
route=path[path[:,0]<4,1:4]
near=cKDTree(route[::6])
V=[];T=[];start=0
with (folder/'survey.dat').open('rb') as f:
 def integer():return struct.unpack('<i',f.read(4))[0]
 sun=np.fromfile(f,'<f4',3).astype(float)
 while True:
  count=integer()
  if count==0:break
  if count<0:
   lo,hi=np.fromfile(f,'<f4',6).reshape(2,3)
   v=np.array([[p[0],p[1],p[2]] for p in __import__('itertools').product(*zip(lo,hi))])
   faces=[]
   for a,b,c,d in [[0,1,2,3],[4,5,6,7],[0,1,4,5],[2,3,6,7],[0,2,4,6],[1,3,5,7]]:
    faces.extend([(a,b,c),(c,b,d)])
   tri=np.array(faces)
  else:
   v=np.fromfile(f,'<f4',count*3).reshape(-1,3)
   tri=np.vstack([np.fromfile(f,'<i4',integer()).reshape(-1,3) for j in range(integer())])
  span=np.ptp(v,axis=0)
  if near.query(v.mean(0))[0]>np.linalg.norm(span)+145:continue
  # Keep structural faces. Pebbles and tiny bevels need not drive the exposure.
  a,b,c=v[tri].transpose(1,0,2)
  keep=np.linalg.norm(np.cross(b-a,c-a),axis=1)>.031
  idx,inv=np.unique(tri[keep],return_inverse=True)
  if len(idx):
   V.append(v[idx]);T.append(inv.reshape(-1,3)+start);start+=len(idx)
v=np.vstack(V);t=np.vstack(T)
print(len(v),len(t),sun,flush=True)
tree=BVHTree.FromPolygons(v.tolist(),t.tolist(),all_triangles=True)
def sample(p,forward,right):
 def ray(d,length):
  val=tree.ray_cast(p,d,length)[3]
  return length if val is None else val
 up=np.array([0.,1.,0.]);height=ray(up,115.)
 key=np.mean([np.clip((ray(sun+d,194.)-94.)/100.,0.,1.) for d in (np.zeros(3),right*.056,-right*.056)])
 def sky(s):
  return np.mean([min(1.,.14+ray(up+s*right*a+forward*b,148.)/164.) for a,b in [(.16,0),(.68,.28),(1.35,.09),(1.75,-.39)]])
 return (key,sky(-1),sky(1),np.clip((107.-height)/47.,0.,1.))
data=[]
for stage in range(4):
 road=path[path[:,0]==stage,1:4]
 sec=road[np.unique(np.r_[np.arange(0,len(road),3),len(road)-1])]
 direct=np.gradient(sec,axis=0)
 direct/=np.linalg.norm(direct,axis=1)[:,None]
 side=np.cross(np.array([0.,1.,0.]),direct)
 side/=np.linalg.norm(side,axis=1)[:,None]
 values=np.array([[sample(p+[0,1.6,0]+r*lane,d,r) for lane in [-6.,0.,6.]] for p,d,r in zip(sec,direct,side)])
 values=gaussian_filter1d(values,.83,axis=0,mode="nearest")
 print(stage,len(sec),'sky',np.percentile(values[:,1,1],[1,50,99]),'cover',np.percentile(values[:,1,3],[50,90,99]),flush=True)
 for j in range(len(sec)):
  data.append(struct.pack('<6f12B',*sec[j],*side[j],*np.rint(values[j].ravel()*255).astype(int)))
 np.savetxt(folder/('day%d.csv'%stage),np.c_[np.arange(len(sec))*6,sec,values[:,1]],fmt='%.3f',delimiter=',')
dest.write_bytes(b'DAY1'+struct.pack('<i3f',len(data),*sun)+b''.join(data))
print('samples',len(data),dest.stat().st_size)
