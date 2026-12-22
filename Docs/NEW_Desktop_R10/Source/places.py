# Roadside models. Source centreline, mountain triangle surface and reserved street furniture kept outside the drivable strip.
import numpy as np,math,struct,sys,csv
from pathlib import Path
from scipy.spatial import ConvexHull,cKDTree
import bpy
from mathutils.bvhtree import BVHTree
sys.path.insert(0,'../R6')
from metrics import read
X,Y,Z=np.eye(3)
rng=np.random.default_rng(109340)
class Mesh:
 def __init__(self):self.v=[];self.t=[]
 def face(self,v,c):
  p=np.array(v);n=np.cross(p[1]-p[0],p[2]-p[0]);n=n/max(1e-10,np.linalg.norm(n))
  i=len(self.v)
  for q in p:self.v.append([*q,*n,c])
  self.t.extend([[i,i+j,i+j+1] for j in range(1,len(v)-1)])
 def box(self,p,w,h,d,c,axes=(X,Y,Z)):
  a,b,l=axes;a=a*w*.5;b=b*h*.5;l=l*d*.5
  for u,v,k in [(a,b,l),(b,l,a),(l,a,b)]:
   for s in [-1,1]:
    q=p+k*s
    self.face([q-u-v*s,q+u-v*s,q+u+v*s,q-u+v*s],c)
 def bush(self,p,r,c,res=15):
  arr=rng.normal(size=(res,3));arr/=np.linalg.norm(arr,axis=1,keepdims=True);arr=arr*r+p
  for tri in ConvexHull(arr).simplices:
   a,b,l=arr[tri];v=np.cross(b-a,l-a)
   self.face([a,b,l] if v@(a-p)>0 else [a,l,b],c+rng.uniform(0,.78))
 def save(self,w,zone):
  if not len(self.v):return
  assert len(self.v)<65536
  w.write(struct.pack('<iii',zone,len(self.v),len(self.t)*3));w.write(np.array(self.v,'<f4').tobytes());w.write(np.array(self.t,'<i4').tobytes())
class Site:
 def __init__(self):
  self.cityTrees=self.lights=self.pines=self.planters=0;self.sites={}
 def get(self,k):return self.sites.setdefault(k,Mesh())
scene=Site()
route=np.loadtxt('right.csv',delimiter=',')
path=route[route[:,0]==0,1:4]
kerb=cKDTree(path[:,[0,2]])
blocks=list(csv.DictReader(open("shape/blocks.csv")))
objects=[x for x in blocks if x['root'] in ('CitySite_Buildings_Random','NEW_R05_City','Sixpercentstreet') and x['object']!='Far' and float(x['sy'])>1 and float(x['sx'])<70 and float(x['sz'])<70 and float(x['y'])-float(x['sy'])*.5<7]
p0=np.array([[float(x[i]) for i in ['x','z']] for x in objects]);half=np.array([[float(x[i]) for i in ['sx','sz']] for x in objects])*.5
def clear(p,r):
 x=p[[0,2]]
 return kerb.query(x)[0]>11.48+r and np.linalg.norm(np.maximum(0,abs(p0-x)-half),axis=1).min()>r
for j in range(7,len(path)-8,6):
 t=path[j+3]-path[j-3];t[1]=0;t/=np.linalg.norm(t);n=np.cross(Y,t)
 for s in [-1,1]:
  u=n*s;p=path[j]*[1,0,1]+Y*2.812
  g=scene.get((0,j//51));axes=[n,Y,t]
  def box(x,y,z,w,h,d,k):g.box(p+u*x+Y*y+t*z,w,h,d,k,axes)
  if j%12==7 and clear(p+u*12.1,.37):
   box(12.1,.047,0,.63,.1,1.35,0)
   for e in range(-5,6):box(12.1,.107,e*.102,.51,.015,.035,1)
  if (j//6+s)%4==2 and clear(p+u*12.95,.45):
   box(12.95,3.5,0,.116,7,.116,2);box(12.95,.38,0,.246,.75,.246,2)
   box(12.95,.71,0,.254,.086,.254,4);box(12.12,6.94,0,1.78,.126,.14,2)
   box(11.22,6.86,0,.94,.144,.38,1);box(11.22,6.78,0,.83,.043,.30,6)
   for k in (-1,1):
    box(12.95,5.17,k*.76,.071,2.1,1.21,3 if k==1 else 5)
    for a in range(3):box(12.95,4.47+a*.15,k*.76,.084,.065,.9-a*.21,6)
   scene.lights+=1
  for radius in [14.6,16.8,19.16]:
   centre=p+u*radius
   if not clear(centre,1.19):continue
   if rng.random()<.11:break
   scene.planters+=1
   box(radius,.24,0,1.24,.48,2.6,1);box(radius,.492,0,1.26,.056,2.63,8)
   for h in (.13,.215,.305):box(radius-.626,h,0,.024,.038,2.57,10)
   for delta in [-.82,0,.82]:g.bush(centre+t*delta+.58*Y,[.58,.34,.55],7,17)
   if rng.random()>.21:
    scale=rng.uniform(.8,1.25);box(radius,1.89*scale,0,.20,3.78*scale,.18,10)
    for i in range(8):
     theta=i*2.4
     c=centre+(4.56+.61*math.cos(i*4.2))*scale*Y+scale*(n*math.cos(theta)+t*math.sin(theta))
     g.bush(c,scale*np.array([1.38,1.14,1.31]),7 if i%3 else 9,23)
    scene.cityTrees+=1
   break
# Ground anchored ridge stands. All seed points are top-facing hits outside the route.
with open("../R8/mountain.data","rb") as f:
 n,m=np.fromfile(f,'<i4',2);v=np.fromfile(f,'<f4',3*n).reshape(-1,3);faces=np.fromfile(f,'<i4',m).reshape(-1,3)
terrain=BVHTree.FromPolygons(v.tolist(),faces.tolist(),all_triangles=True)
clearance=cKDTree(route[route[:,0]<=4,1:4]);allocated=set()
for stage in (0,1,3):
 a=route[route[:,0]==stage,1:4]
 for j in range(4,len(a)-4,14):
  d=a[j+4]-a[j-4];right=np.cross(Y,d);right/=np.linalg.norm(right)
  for s in [-1,1]:
   for k in range(5):
    origin=a[j]+right*rng.uniform(24,153)*s+Y*135+rng.normal(size=3)*[11,0,11]
    hit,N,_,dist=terrain.ray_cast(origin,-Y,254)
    if hit is None or N[1]<.41:continue
    q=np.array(hit)
    if q[1]<5 or clearance.query(q)[0]<20:continue
    cell=tuple(np.floor(q/4).astype(int))
    if cell in allocated:continue
    allocated.add(cell)
    g=scene.get((1,*np.floor(q/198).astype(int)))
    h=rng.uniform(5.9,14.8);g.box(q+Y*.19*h,.033*h,h*.71,.033*h,10)
    for t in range(4):
     rad=h*(.227-.028*t)
     z=q+Y*h*(.225+.162*t);tip=z+Y*h*(.416-.02*t)
     ring=[]
     for k in range(8):
      angle=k*math.pi/4+.47*t
      ring.append(z+rad*(X*math.cos(angle)+Z*math.sin(angle))*rng.uniform(.8,1.1)+Y*rng.uniform(-.45,.45))
     for i,u in enumerate(ring):g.face([u,tip,ring[(i+1)%8]],(7 if t>1 else 11)+rng.uniform(0,.85))
    if scene.pines%3==0:g.bush(q,[h*.34,h*.23,h*.29],12,15)
    scene.pines+=1
# Compact aerial trams for the harbour's service route.
g=scene.get((2,0))
g.box(Y*0,10,2.68,3.05,2);g.box(Y*.13,10.13,1.53,3.16,14)
for x in np.linspace(-4.93,4.93,9):g.box(X*x, .14,2.27,3.29,13)
g.box(Y*1.52,10.55,.49,3.46,5);g.box(Y*-1.31,10.34,.33,3.29,4)
for s in [-1,1]:
 g.box(Y*2.71+X*s*2.78,.16,2.15,.16,2);g.box(Y*3.76+X*s*2.78,1.12,.35,.46,1)
 g.box(Y*1+Z*1.62*s,9.9,.104,.14,6)
g=scene.get((3,0))
for y in [0,.69]:g.box([0,y,0],711,.06,.063,2)
for s in [-1,1]:
 g.box([s*351,-31,0],1.68,65,1.68,1);g.box([s*351,1,0],7,1.15,3,3)
with Path('../../VR_Racing_R10_Playtest/Assets/NEW_R10/Resources/R10Places.bytes').open('wb') as output:
 for key,g in scene.sites.items():g.save(output,key[0])
print('roadside',scene.cityTrees,'trees',scene.planters,'planters',scene.lights,'lamps',scene.pines,'ridge pines',sum(len(g.t) for g in scene.sites.values()),'triangles')
