"""High-elevation stands, tied to the original shoulder and cliff triangles."""
from karst146 import entries,road
from outdoor import X,Y,Z,Mesh,unit
from pathlib import Path
import math,numpy as np,json,sys
from scipy.spatial import cKDTree
root=Path(__file__).resolve().parent
def survey():
 import bpy
 from mathutils.bvhtree import BVHTree
 path=road();index=cKDTree(path[:,1:4])
 for i,v,t in entries():
  if i==473:break
 assert len(v)==265608
 tree=BVHTree.FromPolygons(v.tolist(),t.tolist(),all_triangles=True)
 rng=np.random.default_rng(146018)
 scenes=[(0,410,-23),(0,389,16),(0,560,7)]+[(1,u,0) for u in (120,538,880,1250,1580,1970,2330,2770,3210,3590,688,835,2110,2550,2910,3480)]
 places=[];taken=np.zeros((4096,4))
 for st,distance,yaw in scenes:
  r=path[path[:,0]==st,1:4]
  j=distance//2
  f=unit(r[j+4]-r[j-4]);side=unit(np.cross(Y,f))
  eye=r[j]+Y*1.65
  candidates=[]
  for step in range(3300):
   ang=math.radians(yaw+rng.uniform(-58,58))
   elev=rng.uniform(.093 if not st else .026,.43 if not st else .31)
   aim=unit(math.cos(ang)*f+math.sin(ang)*side+Y*elev)
   p,n,k,d=tree.ray_cast(eye,aim,856)
   if p is None or d<39:continue
   p=np.asarray(p);n=np.asarray(n)
   if np.dot(n,aim)>0:n=-n
   if n[1]<.34:continue
   if np.dot(n,aim)>-.21:continue
   if tree.ray_cast(p+Y*.46+n*.4,Y,36)[0] is not None:continue
   roadgap,node=index.query(p);margin=roadgap-path[node,4]*.5
   h=min(22.,max(6.,d*.032),margin*.65)
   if h<5:continue
   score=rng.uniform(.52,1.)*(.44+.56*n[1])*(1-.37*abs(ang-math.radians(yaw)))
   candidates.append((score,p,n,h,d))
  print(st,distance,len(candidates),np.percentile([row[-1] for row in candidates],[0,50,100]).round() if candidates else 'none',flush=True)
  target=17 if st==0 and distance==410 else 6 if st==0 else 10 if distance in (538,880,1250,1970,2770) else 3
  batches=[]
  for score,p,n,h,d in sorted(candidates,key=lambda x:-x[0]):
   if len(batches)>=target:break
   if any(np.linalg.norm(p-prev[0])<h*1.42+prev[1]*1.5 for prev in batches):continue
   tangent=unit(np.cross(Y,n));slope=unit(np.cross(n,tangent))
   groupSize=rng.integers(8,16);count=0
   for k in range(52):
    if k==0:w=p
    else:w=p+tangent*rng.normal(0,h*.97)+slope*rng.normal(0,h*.56)
    hit,s,_,_=tree.ray_cast(w+n*h,-n,1.87*h)
    if hit is None:continue
    q=np.array(hit);s=np.asarray(s)
    if np.dot(n,s)<0:s=-s
    if s[1]<.32 or np.dot(s,n)<.55:continue
    if tree.ray_cast(q+Y*.45+s*.25,Y,h*1.4)[0] is not None:continue
    margin,ix=index.query(q)
    size=min(h*rng.uniform(.47,1.2),(margin-.5*path[ix,4]-3)*.80)
    if size<3.2:continue
    shrub=s[1]<.43 or rng.random()<.20
    if shrub:size*=.53
    old=taken[:len(places)]
    if np.any(np.sum((q-old[:,:3])**2,axis=1)<(.28*(old[:,3]+size))**2):continue
    taken[len(places)]=[*q,size]
    places.append([q.astype(float).round(4).tolist(),s.astype(float).round(5).tolist(),round(size,4),bool(shrub),distance])
    count+=1
    if count>=groupSize:break
   if count>=3:batches.append([p,h])
  print('stands',len(batches),'total',len(places))
 (root/'upland146.json').write_bytes(json.dumps(places,separators=(',',':')).encode())

def tuft(m,p,u,h,a,b,color,rng):
 # A low fan rooted into the soil, weighted towards the downhill side.
 angle=np.arange(5)*math.tau/5+rng.uniform(-.13,.13)
 radius=rng.uniform(.76,1.13,5)
 rim=np.outer(np.cos(angle)*radius,X)*a+np.outer(np.sin(angle)*radius,Z)*b
 levels=[];tone=[]
 for y,r in ((-.36,.53),(.03,1),(.36,.38)):
  levels.append(p+h*(rim*r+np.outer(y+rng.uniform(-.09,.09,5),Y)+u*.07*y))
  tone.extend(color+rng.uniform(.32,.52,5)+y*.66)
 m.rings(levels,tone,True)

def plant(m,ix,site):
 p,n,h,shrub,scene=site
 rng=np.random.default_rng(45425+ix)
 p=np.array(p);n=np.array(n);u=unit(n-Y*n[1])
 if shrub:
  tuft(m,p,u,h,.72,.57,int(rng.choice([11,21,25])),rng)
  tuft(m,p+u*.29*h,u,h*.79,.55,.59,int(rng.choice([9,21])),rng)
  return
 # One dark tapered trunk, three staggered whorls. The lower dark tips
 # and upper cool tips remain legible at distance without alpha cards.
 lean=(u*rng.uniform(.035,.124)+X*.054+Z*.026)*h
 m.branch([p-Y*.16*h,p+Y*.59*h+lean*.59],[.034*h,.018*h],10.42,4)
 width=h*rng.uniform(.158,.268)
 phase=rng.uniform(-math.pi,math.pi)
 color=int(rng.choice([7,11,11,25,25]))
 levels=[];tone=[]
 for j,(y,w,c) in enumerate([(.16,.97,.15),(.45,.49,.51),(.391,.82,.31),(.644,.34,.68),(.582,.62,.41),(1,.044,.84)]):
  theta=phase+np.arange(6)*math.tau/6+.12*j
  radius=width*w*rng.uniform(.72,1.19,6)
  rim=np.outer(np.cos(theta)*radius,X)+np.outer(np.sin(theta)*radius,Z)
  levels.append(p+lean*y+rim+np.outer(y+rng.uniform(-.06,.033,6)*w,Y)*h)
  tone.extend(color+c+rng.uniform(-.078,.078,6))
 # Close the underside of the lower whorl where it meets the trunk.
 start=len(m.vertices)
 m.rings(levels,tone,True)
 for a in range(1,5):m.triangles.append((start,start+a,start+a+1))

def build(group):
 sites=json.loads((root/'upland146.json').read_text())
 count=0;tris=0
 for j,site in enumerate(sites):
  g=group(8,np.asarray(site[0]))
  before=len(g.triangles)
  plant(g,j,site)
  tris+=len(g.triangles)-before
  count+=int(site[3])
 print('R14.6 upland',len(sites)-count,'pines',count,'scrub',tris,'triangles')
 return len(sites)
if __name__=='__main__':
 if '--survey' in sys.argv:survey()
 from karst146 import gapcheck
 g=Mesh()
 build(lambda kind,p:g)
 a=np.array(g.vertices,dtype='f4')
 f=np.array(g.triangles)
 v=a[f,:3]
 assert np.linalg.norm(np.cross(v[:,1]-v[:,0],v[:,2]-v[:,0]),axis=1).min()>1e-6
 assert np.linalg.norm(a[:,3:6],axis=1).min()>.99
 print('road edge margin',gapcheck(g))
