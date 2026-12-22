from inspect10 import *
import bpy
from mathutils.bvhtree import BVHTree
from mathutils import Vector
from coach import Part,emit, X,Y,Z,O
def scan(ix,slots):
 v,f=get(ix)
 return BVHTree.FromPolygons(v.tolist(),np.vstack([f[n] for n in slots]).tolist(),all_triangles=True)
eye=np.array([-.38,1.069,-.534])
frame=scan(4,[2,5]);dash=scan(5,[0])
def point(mesh,x,y):
 d=np.array([(x-640)/536,(360-y)/536-.023,1])
 p,n,j,distance=mesh.ray_cast(Vector(eye),Vector(d))
 if not p:return None
 return np.array(p)
def survey():
 for x in [380,435,540,640,805,933,1060,1250]:
  line=[point(frame,x,y) for y in range(40,310,2)]
  pts=[p for p in line if p is not None and p[1]>1.145]
  if pts:print(x,fmt(pts[0]),fmt(pts[len(pts)//2]),fmt(pts[-1]))
 for x in [380,440,560,690,805,933,1060,1250]:
  print('dash',x,[fmt(p) for p in (point(dash,x,y) for y in (461,475,490,510,531)) if p is not None][:4])
if __name__=='__main__':survey()
