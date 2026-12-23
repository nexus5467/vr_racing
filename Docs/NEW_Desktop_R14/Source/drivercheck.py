"""Audit the CAB3 package, mechanical registration and roof clearance. Work from a source copy."""
from pathlib import Path
import sys,struct,numpy as np
import bpy
from mathutils.bvhtree import BVHTree
def load(file):
 out={}
 with file.open('rb') as stream:
  assert stream.read(8)==b'CAB3'+struct.pack('<i',20)
  for i in range(20):
   row=[stream.read(180)]
   for part in range(2):
    n,t=struct.unpack('<ii',stream.read(8))
    data=np.fromfile(stream,dtype=[('p','<3f4'),('n','3i1'),('slot','u1'),('ao','u1'),('tag','u1')],count=n)
    faces=np.fromfile(stream,'<u2',t).reshape(-1,3)
    row.append((data,faces))
   out[i]=row
  assert not stream.read()
 return out
def main(old,new,folder):
 a,b=load(old),load(new)
 topology=['id,part,vertices,triangles,edges']
 active=[0,1,3,4,6,7,9,10,12,13,15,17]
 for i in range(20):
  pa,pb=[np.frombuffer(data[0],'<f4').reshape(15,3) for data in (a[i],b[i])]
  delta=pb-pa
  assert np.count_nonzero(delta[[0,*range(3,15)]])==0
  assert np.max(np.abs(delta[1:3]))<.18
  for j in (1,2):
   u,v=a[i][j];q,f=b[i][j]
   if j==2 or i not in active:assert np.array_equal(u,q) and np.array_equal(v,f),i
   if not len(f):continue
   assert len(q)<65536 and f.max()<len(q)
   assert np.isfinite(q['p']).all()
   assert np.min(np.linalg.norm(q['n'].astype(float),axis=1))>124
   for link in np.unique(q['tag']):
    if link==0:continue
    before=u['p'][u['tag']==link]; after=q['p'][q['tag']==link]
    assert before.shape==after.shape
    assert np.max(np.abs(after-before-delta[link]))<.000003,(i,link)
   A,B,C=q['p'][f].astype(float).transpose(1,0,2)
   assert np.min(np.linalg.norm(np.cross(A-B,C-B),axis=1))>0
   pairs=np.stack([f,np.roll(f,1,axis=1)],axis=2).reshape(-1,2)
   e,c=np.unique(np.sort(pairs,axis=1),axis=0,return_counts=True)
   assert np.all(c==2)
   topology.append('%02d,%s,%d,%d,%d'%(i,'interior' if j==1 else 'wheel',len(q),len(f),len(e)))
 (folder/'Topology.csv').write_bytes(('\n'.join(topology)+'\n').encode())
 print('20 slots: identical steering meshes, pivot-relative motion verified, closed shells')
 if not (folder/'DriverEyes.csv').exists():return
 import csv,math
 import itertools
 eyes=list(csv.DictReader((folder/'DriverEyes.csv').open()))
 sizes={int(s['id']):s for s in csv.DictReader((folder/'Driver.csv').open())}
 angles=['id,minimum_pitch_deg,front_pitch_deg,left_yaw_deg,right_yaw_deg']
 for row in eyes:
  i=int(row['id'])
  eye=[float(row[z]) for z in ('x','y','z')]
  n=int(sizes[i]['original_vertices'])
  q,f=b[i][1]
  roof=q['p'][n:];face=f[f[:,0]>=n]-n
  assert len(roof)==int(sizes[i]['canopy_vertices'])
  assert len(face)==int(sizes[i]['canopy_triangles'])
  tree=BVHTree.FromPolygons(roof.tolist(),face.tolist(),all_triangles=True)
  def hit(yaw,pitch):
   x,y=map(math.radians,(yaw,pitch))
   d=[math.sin(x)*math.cos(y),math.sin(y),math.cos(x)*math.cos(y)]
   return tree.ray_cast(eye,d,1.3)[0] is not None
  heights=[next((k/4 for k in range(240) if hit(y,k/4)),60) for y in range(-15,16)]
  side=[next((k/4 for k in range(340) if hit(k*s/4,0)),85) for s in [-1,1]]
  assert min(heights)>=10.5 and min(side)>15
  angles.append(','.join(map(str,[i,min(heights),heights[15],*side])))
 assert len(angles)==13
 (folder/'View.csv').write_bytes(('\n'.join(angles)+'\n').encode())
 print('12 eye points checked')
if __name__=='__main__':main(*map(Path,sys.argv[1:]))
