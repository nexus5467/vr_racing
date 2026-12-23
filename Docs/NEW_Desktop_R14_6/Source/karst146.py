"""Driver-facing geology for the R14.6 mountain pass and limestone forest.
Run --survey once with bpy and the original geometry stream. Ordinary kit
builds use just the surveyed anchors in karst146.json and the route CSV.
Dimensions in metres, +Y up.
"""
from pathlib import Path
import numpy as np,struct,math,json
from scipy.spatial import cKDTree
from collections import Counter
from outdoor import X,Y,Z,Mesh,unit
root=Path(__file__).resolve().parent
def road():
 a=np.loadtxt(root/'right.csv',delimiter=',')
 return a[a[:,0]<=4]

def entries():
 with (root/'LightBase/survey.dat').open('rb') as f:
  def integer():return struct.unpack('<i',f.read(4))[0]
  sun=np.fromfile(f,'<f4',3)
  i=0
  while True:
   count=integer()
   if count==0:return
   i+=1
   if count<0:f.seek(24,1);continue
   v=np.fromfile(f,'<f4',count*3).reshape(-1,3)
   fcs=[np.fromfile(f,'<i4',integer()).reshape(-1,3) for j in range(integer())]
   if fcs:yield i,v,np.vstack(fcs)

def survey():
 import bpy
 from mathutils.bvhtree import BVHTree
 # The R14 survey records 10..455 for the limestone batches, then the
 # highway and its barriers. Object 473 is the flanking mountain terrain.
 p=[];f=[];source=[];offset=0
 for i,v,tri in entries():
  if not (10<=i<=455 or i==473):continue
  extent=np.ptp(v,axis=0)
  if i==473:assert len(v)==265608
  elif extent[1]<20 or extent[1]<max(extent[0],extent[2])*.52:continue
  p.append(v);f.append(tri+offset);source.append(np.full(len(tri),i))
  offset+=len(v)
 v=np.vstack(p);tri=np.vstack(f);source=np.concatenate(source)
 print(len(v),len(tri),flush=True)
 tree=BVHTree.FromPolygons(v.tolist(),tri.tolist(),all_triangles=True)
 path=road()
 route=cKDTree(path[:,1:4])
 old=json.loads((root/'sites.json').read_text())[1]
 dressed=cKDTree(np.asarray([r[0] for r in old]))
 rng=np.random.default_rng(48233)
 picks=[];stats=Counter()
 for stage in [1,2,3]:
  r=path[path[:,0]==stage,1:4]
  for j in range(5,len(r)-6,3):
   ahead=unit(r[j+4]-r[j-4]);side=unit(np.cross(Y,ahead))
   eye=r[j]+Y*1.62
   for sign in [-1,1]:
    for k in range(5):
     # Include shoulder and horizon. The centre of the road remains clear.
     yaw=rng.uniform(.16,.85) if k else rng.uniform(-.03,.22)
     elev=rng.uniform(.043,.265) if k!=4 else rng.uniform(.05,.42)
     vec=unit(ahead*math.cos(yaw)+sign*side*math.sin(yaw)+Y*elev)
     point,n,index,dist=tree.ray_cast(eye,vec,235)
     if index is None:continue
     point=np.array(point);n=np.array(n)
     if np.dot(vec,n)>0:n=-n
     if n[1]<-.24 or np.dot(n,vec)>-.23:continue
     d,idx=route.query(point);gap=d-.5*path[idx,4]
     if gap<5 or dist<23:continue
     # Reject points already detailed by R14 and candidates needing
     # oversized geometry for only a few pixels of apparent relief.
     if dressed.query(point)[0]<6:continue
     h=min(rng.uniform(.06,.115)*dist,gap*.6,16)
     if h<2:continue
     # Decide which face can actually support vertical plantings.
     sky=tree.ray_cast(point+n*.35,Y,53)[0] is None
     score=(1-.32*abs(yaw-.45))*(1-.28*dist/235)*rng.uniform(.65,1)
     if not k:score*=1.13
     picks.append((score,stage,j,point,n,sky,h,dist,source[index]))
     stats[stage,bool(sky),source[index]==473]+=1
 print('hits',stats,flush=True)
 chosen=[]
 for stage,limit in [(1,163),(2,126),(3,26)]:
  bins=Counter()
  for score,st,j,p,n,sky,h,d,src in sorted(picks,key=lambda x:-x[0]):
   if st!=stage or bins[j//36]>=4:continue
   if any(np.dot(p-q[0],p-q[0])<(max(h,q[2])*.88+3.8)**2 for q in chosen):continue
   chosen.append([p,n,h,stage,bool(sky),int(src),j,d]);bins[j//36]+=1
   if sum(bins.values())>=limit:break
  print(stage,sum(bins.values()))
 # Lower road shoulder transects on exposed ground. The initial viaduct
 # is hundreds of metres above terrain and intentionally receives no trees.
 for st,limit in ((1,48),(3,16)):
  r=path[path[:,0]==st,1:4];candidates=[];used=0
  for j in range(15,len(r)-12,4):
   ahead=unit(r[j+4]-r[j-4]);side=unit(np.cross(Y,ahead))
   for sign in (-1,1):
    origin=r[j]+side*sign*rng.uniform(24 if st==1 else 28,41)+Y*9
    q,n,k,d=tree.ray_cast(origin,-Y,16)
    if q is None:continue
    q=np.array(q);n=np.array(n)
    if n[1]<.65:continue
    if tree.ray_cast(q+Y*.4,Y,46)[0] is not None:continue
    gap,idx=route.query(q)
    h=min(gap-path[idx,4]*.5-2,rng.uniform(4.,9.3))
    if h<3.2 or dressed.query(q)[0]<4:continue
    if any(np.linalg.norm(q-prev[0])<max(h,prev[2])+3.5 for prev in chosen):continue
    candidates.append([q,n,h,st,True,-int(source[k]),j,round(float(d),3)])
  rng.shuffle(candidates)
  for item in candidates:
   if any(np.linalg.norm(item[0]-prev[0])<max(item[2],prev[2])+3.5 for prev in chosen):continue
   chosen.append(item);used+=1
   if used>=limit:break
  print('shoulders',st,used)
 out=[[p.astype(float).round(5).tolist(),n.astype(float).round(6).tolist(),round(h,3),st,sky,src,j,round(d,2)] for p,n,h,st,sky,src,j,d in chosen]
 (root/'karst146.json').write_bytes(json.dumps(out,separators=(',',':')).encode())

def limestone(g,base,width,depth,height,normal,rng,shape):
 """One coherent jointed face. Local X tracks strike, Z points into air.
 Preserve a back half through the contact plane below the fault line."""
 side=unit(np.cross(Y,normal))
 if np.linalg.norm(side)<.5:side=X
 inward=unit(np.cross(side,Y))
 # Different erosion at the foot and summit. Longitudinal flutes persist
 # across the ledges, so a single face does not read as a stack of plates.
 if shape==0: # blocky, slabby foothold
  profile=[(-.55,.54),(-.28,.91),(-.13,1),(.03,.91),(.055,.97),(.20,.88),(.235,.72),(.36,.68),(.394,.42)]
 elif shape==1: # narrow, undercut spur on a karst tower
  profile=[(-.68,.53),(-.41,.79),(-.31,.68),(-.25,.80),(-.13,.84),(.08,1),(.32,.89),(.38,.67),(.62,.58),(.72,.23)]
 elif shape==2: # resistant cap on a fractured weak seam
  profile=[(-.63,.25),(-.42,.47),(-.33,.73),(-.17,.78),(-.06,.89),(.05,.77),(.081,.96),(.19,1),(.24,.82),(.27,.54)]
 else: # eroded shoulder boulder, partly buried
  profile=[(-.48,.78),(-.13,1),(.09,.93),(.30,.67),(.44,.27)]
 count=(12,11,11,8)[shape]
 theta=np.arange(count)*math.tau/count+rng.uniform(.04,.37)
 phase=rng.uniform(0,math.tau)
 softness=rng.uniform(.61,.92)
 a=np.sign(np.cos(theta))*np.abs(np.cos(theta))**softness
 b=np.sign(np.sin(theta))*np.abs(np.sin(theta))**softness
 groove=1+.095*np.sin(theta*3+phase)+.084*np.cos(theta*5-phase)+rng.uniform(-.084,.11,count)
 skew,fall=rng.uniform(-.16,.16,2)
 rings=[]
 for z,r in profile:
  bias=groove*r*rng.uniform(.953,1.06,count)
  lateral=width*(a*bias+z*skew)
  outward=depth*(b*bias+.14-z*z*.54)
  vertical=height*(z+.043*np.sin(theta*2+phase)+fall*a*.22)
  rings.append(base+np.outer(lateral,side)+np.outer(outward,inward)+np.outer(vertical,Y))
 # The crown uses an irregular raised centre rather than a triangle fan
 # anchored at the rim, avoiding the diagonal highlight of a flat cap.
 faces=[]
 for j in range(len(rings)-1):
  for k in range(count):
   ix=j*count+k;b0=j*count+(k+1)%count
   faces.extend([(ix,ix+count,b0),(b0,ix+count,b0+count)])
 ix=len(rings)*count
 for k in range(count):
  a0=ix-count+k;b0=ix-count+(k+1)%count
  faces.extend([(a0,ix,b0),(k,(k+1)%count,ix+1)])
 high=np.mean(rings[-1],axis=0)+Y*height*.032
 low=np.mean(rings[0],axis=0)-Y*height*.059
 g.patch(np.vstack([*rings,high,low]),faces,24.5)
 return high

def sprig(g,p,h,mat,rng,aspect=1.,sides=7):
 """Layered foliage masses with a darker underside and lit projecting tips."""
 a=rng.uniform(0,math.tau)+np.arange(sides)*math.tau/sides
 edge=rng.uniform(.71,1.27,sides);rings=[];colors=[]
 for y,k in ((-.45,.32),(-.21,.98),(.14,.8),(.34,.23)):
  r=edge*k
  dy=y+rng.uniform(-.112,.078,sides)
  rings.append(p+h*np.c_[np.cos(a)*r,dy,np.sin(a)*r*aspect])
  colors.extend(mat+np.clip(dy*.66+.49+rng.uniform(-.11,.11,sides),.08,.91))
 g.rings(rings,colors,cap=True)

def pine(g,root,h,wind,rng):
 """Wind-bent trunks and asymmetrically spaced branch pads."""
 lean=wind*rng.uniform(.11,.30)*h
 trunk=[root-Y*.105*h,root+Y*.29*h+lean*.12,root+Y*.68*h+lean*.38,root+Y*.92*h+lean]
 g.branch(trunk,[h*.047,h*.032,h*.019,h*.009],10.43,6)
 phase=rng.uniform(0,math.tau)
 # Each branch starts on a trunk segment, including the bent crown.
 for j in range(5):
  level=1 if j<3 else 2
  t=[.16,.48,.82,.17,.76][j]
  origin=trunk[level]*(1-t)+trunk[level+1]*t
  turn=phase+j*2.4
  dir0=X*np.cos(turn)+Z*np.sin(turn)
  tip=origin+dir0*h*(.25-.036*j)+lean*.29+Y*h*rng.uniform(.034,.122)
  g.branch([origin,tip],[h*.013,h*.006],10.37,4)
  sprig(g,tip,h*(.235-.016*j),11 if j<3 else 25,rng,.85,6)
 sprig(g,trunk[-1],h*.163,7,rng,.81,6)

def batch(index,item):
 p,n,h,stage,sky,src,j,dist=item
 p=np.array(p);n=unit(np.array(n))
 rng=np.random.default_rng(146019+index*409)
 rock=Mesh();leaves=Mesh()
 counts=Counter()
 ground=src<0
 side=unit(np.cross(Y,n))
 if np.linalg.norm(side)<.5:side=X
 horizontal=unit(np.cross(side,Y))
 if ground:
  # Foundation sits below the survey hit on a gentle, uncovered slope.
  seat=p-.052*h*n
  high=limestone(rock,seat,.45*h,.35*h,.52*h,n,rng,3)
  counts['scree']+=1
  pine(leaves,p,.96*h,side,rng)
  counts['trees']+=1
 else:
  karst=src!=473
  shape=int(rng.choice([0,1,2],p=[.18,.54,.28] if karst else [.59,.13,.28]))
  width=h*rng.uniform(.27,.45) if shape==1 else h*rng.uniform(.46,.72)
  depth=h*rng.uniform(.24,.41)
  height=h*rng.uniform(.93,1.44) if shape==1 else h*rng.uniform(.52,.98)
  high=limestone(rock,p,width,depth,height,n,rng,shape)
  counts[('slabs','flutes','caps')[shape]]+=1
  # A broken shoulder, sometimes split on both sides. Base still bites the
  # first rock. Alternating heights give different silhouettes to the towers.
  for k in range(1+int(shape==1 and rng.random()<.41)):
   sign=1 if (index+k)%2 else -1
   q=p+sign*side*width*rng.uniform(.57,.86)+Y*height*rng.uniform(-.28,.18)-horizontal*depth*.08
   child=1 if shape==1 else 3
   limestone(rock,q,width*rng.uniform(.35,.57),depth*.78,height*rng.uniform(.52,.87),n,rng,child)
   counts['satellites']+=1
 # Thin soil beds enter the crown. Plant roots and scree start within
 # these beds rather than on free-standing points in the air.
 if ground or (sky and n[1]>-.08) or (stage==2 and n[1]>.08 and index%3==1):
  size=h*(.185 if ground else .158)
  sprig(leaves,high-Y*size*.22,size*1.23,16,rng,.86,7)
  for k in range(3):
   q=high+side*size*(k-1)*.72+horizontal*size*.24
   sprig(leaves,q,size*rng.uniform(.64,1.13),[7,9,11,21,25][(index+k)%5],rng,.88)
  counts['brush']+=1
  if not ground and sky and index%4==1:
   pine(leaves,high,h*rng.uniform(.45,.88),side,rng)
   counts['trees']+=1
 return rock,leaves,counts

def build(group):
 path=road()
 route=cKDTree(path[:,1:4])
 items=json.loads((root/'karst146.json').read_text())
 tally=Counter(); net=0
 minimum=float('inf')
 for index,item in enumerate(items):
  rock,leaves,counts=batch(index,item)
  local=len(rock.triangles)+len(leaves.triangles)
  if net+local>198800:continue
  # All vertices plus centroids and edge midpoints. Distances use the
  # corresponding road's half-width, also accounting for stacked roads.
  good=True;dmin=float('inf')
  for g in (rock,leaves):
   if not g.vertices:continue
   q=np.array(g.vertices)[:,:3]
   tr=q[np.asarray(g.triangles)]
   cloud=np.vstack([q,tr.mean(axis=1),(.5*(tr+np.roll(tr,1,axis=1))).reshape(-1,3)])
   d,ii=route.query(cloud)
   clearance=np.min(d-.5*path[ii,4])
   dmin=min(dmin,clearance)
   if clearance<3.4:good=False;break
  if not good:continue
  for kind,g in ((6,rock),(7,leaves)):
   if not g.vertices:continue
   target=group(kind,np.asarray(item[0]))
   target.triangles.extend(np.asarray(g.triangles)+len(target.vertices))
   target.vertices.extend(g.vertices)
  minimum=min(minimum,dmin)
  tally.update(counts)
  tally['stage'+str(item[3])]+=1
  net+=local
 print('R14.6 karst',dict(tally),'triangles',net,'minimum sampled road-edge gap',round(minimum,3),flush=True)
 return dict(tally)

def gapcheck(g):
 path=road()
 trees=[]
 for k in [0,1,2,3,4]:
  r=path[path[:,0]==k,1:4];w=.5*np.max(path[path[:,0]==k,4])
  trees.append((cKDTree(r),w,np.max(np.linalg.norm(np.diff(r,axis=0),axis=1))*.5))
 q=np.asarray(g.vertices)[:,:3];t=q[np.asarray(g.triangles)]
 minimum=float('inf')
 for depth in range(12):
  if not len(t):return minimum
  center=t.mean(axis=1)
  # Max distance from the centroid to each face; subtract this from
  # point-to-road distance to bound the entire triangle, including edges.
  radius=np.linalg.norm(t-center[:,None],axis=2).max(axis=1)
  margins=[]
  for tree,w,step in trees:
   d=tree.query(center,distance_upper_bound=w+radius.max()+6)[0]
   margins.append(np.sqrt(np.maximum(0,d*d-step**2))-w-radius)
  safe=np.min(margins,axis=0)
  protected=safe>=3.2
  minimum=min(minimum,float(np.min(safe[protected],initial=np.inf)))
  t=t[~protected]
  if not len(t):return minimum
  a,b,c=t.transpose(1,0,2)
  u=(a+b)/2;v=(b+c)/2;w=(a+c)/2
  t=np.vstack([np.stack(p,axis=1) for p in [(a,u,w),(u,b,v),(w,v,c),(u,v,w)]])
  if len(t)>20000:raise ValueError('road proximity')
 raise ValueError('unsolved proximity')

def verify():
 g=Mesh()
 build(lambda kind,p:g)
 a=np.asarray(g.vertices);f=np.asarray(g.triangles);p=a[f,:3].astype('f4')
 area=np.linalg.norm(np.cross(p[:,1]-p[:,0],p[:,2]-p[:,0]),axis=1)
 assert len(f)<=200000 and np.isfinite(a).all()
 assert np.linalg.norm(a[:,3:6],axis=1).min()>.99
 assert area.min()>1e-6 and f.max()<len(a) and f.min()>=0
 print('Karst: conservative distance to road envelope %.3f m.'%gapcheck(g))

def verify_anchors():
 """Optional. Requires the raw geometry survey and bpy."""
 import bpy
 from mathutils.bvhtree import BVHTree
 import numpy as np
 from scipy.sparse.csgraph import connected_components
 from scipy.sparse import coo_matrix
 def tree(p,f):return BVHTree.FromPolygons(p.tolist(),f.tolist(),all_triangles=True)
 P=[];F=[];offset=0
 for i,v,tri in entries():
  if not (10<=i<=455 or i==473):continue
  extent=np.ptp(v,axis=0)
  if i!=473 and (extent[1]<20 or extent[1]<max(extent[0],extent[2])*.52):continue
  P.append(v);F.append(tri+offset);offset+=len(v)
 terrain=tree(np.vstack(P),np.vstack(F))
 def pieces(g):
  if not g.vertices:return []
  p=np.array(g.vertices)[:,:3]
  f=np.asarray(g.triangles)
  rr=coo_matrix((np.ones(f.size),(f.ravel(),np.roll(f,1,axis=1).ravel())),shape=(len(p),len(p)))
  n,j=connected_components(rr,directed=False)
  return [tree(p,f[j[f[:,0]]==n0]) for n0 in range(n)]
 items=json.loads((root/"karst146.json").read_text())
 free=[]
 for ix,item in enumerate(items):
  r,l,c=batch(ix,item)
  rg=pieces(r)
  mesh=rg+pieces(l)
  isfree=[not(terrain.overlap(b) or any(other.overlap(b) for other in mesh[:j])) for j,b in enumerate(mesh)]
  if any(isfree):free.append((ix,len(rg),np.flatnonzero(isfree).tolist()))
 assert not free,free[:5]
 print('Karst: all components touch a predecessor or an original terrain surface.')

if __name__=='__main__':
 import sys
 if '--survey' in sys.argv:survey()
 verify()
 if '--anchors' in sys.argv:verify_anchors()
