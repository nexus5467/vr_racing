"""Regenerate and audit mountain/karst pieces with Python 3.10+, NumPy and SciPy.
Usage: python highlands.py OUTPUT_DIRECTORY
The surveyed inputs are distributed next to this script. Chassis units are metres.
"""
from pathlib import Path
from collections import Counter
from io import BytesIO
import numpy as np,math,struct,hashlib,sys,json
from scipy.spatial import cKDTree
base=Path(__file__).resolve().parent
Y=np.array([0.,1.,0.])
def unit(p):return p/max(1e-9,np.linalg.norm(p))
def frame(normal):
 u=unit(np.cross(Y,normal))
 return u,np.cross(u,Y)

class Tile:
 def __init__(self):
  self.blocks=[];self.faces=[];self.count=0
 def shell(self,rows,material):
  rows=np.array(rows);h,n,_=rows.shape
  pos=np.vstack((rows.reshape(-1,3),rows[0].mean(0),rows[-1].mean(0)))
  # Caps use independent centres, eliminating very long fan diagonals.
  u=np.arange((h-1)*n);v=np.roll(u.reshape(-1,n),-1,axis=1).ravel()
  k=np.arange(n);j=(k+1)%n;b=(h-1)*n
  f=np.vstack((np.c_[u,u+n,v],np.c_[v,u+n,v+n],np.c_[k,j,k*0+h*n],np.c_[k+b,k*0+h*n+1,j+b]))
  a,c,d=pos[f].transpose(1,0,2)
  normals=np.cross(c-a,d-a)
  normals/=np.linalg.norm(normals,axis=1,keepdims=True)
  ns=np.zeros_like(pos)
  for side in range(3):np.add.at(ns,f[:,side],normals)
  ns/=np.linalg.norm(ns,axis=1,keepdims=True)
  mt=np.broadcast_to(material,(h,n))
  self.blocks.append(np.c_[pos,ns,np.r_[mt.ravel(),mt[0].mean(),mt[-1].mean()]])
  self.faces.append(f+self.count);self.count+=len(pos)

def ribs(tile,p,n,h,limestone,far,rng):
 # A whole sweep follows the strike. Fluting and the erosional notch stay
 # aligned between rings. One thinner fin forks from alternate faces.
 u,w=frame(n)
 angle=rng.uniform(0,math.tau);width=h*(.34 if limestone else .56)
 depth=h*(.33 if limestone else .315)
 tilt=rng.uniform(-.16,.16)
 if far:profile=[(-.54,.58),(-.16,1),(.21,.86),(.55,.48),(.72,.18)]
 elif limestone:profile=[(-.71,.62),(-.42,.90),(-.27,.77),(-.217,1),(.17,.95),(.326,.80),(.412,.84),(.615,.55),(.68,.31)]
 else:profile=[(-.54,.58),(-.29,.81),(-.116,.79),(-.088,1),(.128,.94),(.173,.69),(.22,.72),(.33,.39)]
 sides=9 if far else 12
 a=np.arange(sides)*math.tau/sides+angle
 x,z=np.cos(a),np.sin(a)
 r=rng.uniform(.84,1.12,sides)
 r[2]*=.69;r[7]*=.76
 x=np.sign(x)*abs(x)**.73*r;z=np.sign(z)*abs(z)**.76*r
 rows=[]
 strike=.049*np.sin(2*a+angle)+tilt*x*.56
 for y,rad in profile:
  c=rad*rng.uniform(.954,1.046,sides)
  rows.append(p+np.outer((x*c+tilt*y)*width,u)+np.outer((z*c+.23-.45*y*y)*depth,w)+np.outer(h*(y+strike),Y))
 tile.shell(rows,24.5)
 if not far and rng.random()<.70:
  a=np.arange(7)*math.tau/7+angle
  centre=p+u*width*rng.choice([-1,1])*.67+w*depth*.33
  plan=np.outer(np.cos(a)*rng.uniform(.83,1.2,7)*width*.45,u)+np.outer(np.sin(a)*depth*.84,w)
  rows=[]
  for y,rad in [(-.45,.45),(-.14,1),(.07,.91),(.15,.64),(.265,.34)]:
   rows.append(centre+plan*rad+np.outer(y+.032*np.cos(a),Y)*h+u*h*y*.13)
  tile.shell(rows,24.5)

def foot(tile,p,n,h,rng):
 # A partly submerged angular gravel shoulder, sunk into the waterline
 # and through its parent limestone face. The exposed lip projects outward.
 u,w=frame(n)
 ang=np.arange(6)*math.tau/6+rng.uniform(.03,.55)
 edge=rng.uniform(.77,1.24,6)
 bank=np.outer(.78*np.cos(ang)*edge,u)+np.outer(.56*np.sin(ang)*edge,w)
 rows=[]
 for y,rad in [(-.34,.86),(.048,1),(.298,.42)]:
  rows.append(p+h*(rad*bank+w*(.217-.32*y)+np.outer(y+.052*np.cos(ang*2),Y)))
 tile.shell(rows,24.5)

def shoremap(dest,stats):
 # Exact surveyed y=2 intersections are rasterised at one metre per texel.
 # Store a blurred distance field, then load the single channel at runtime.
 from scipy.ndimage import distance_transform_edt,gaussian_filter
 import zlib
 lines=np.load(base/'shore.npz')['segments']
 span=lines[:,1]-lines[:,0]
 n=np.maximum(1,np.ceil(np.linalg.norm(span,axis=1)*3).astype(int))
 k=np.repeat(np.arange(len(n)),n)
 t=(np.arange(len(k))-np.repeat(np.cumsum(n)-n,n))/n[k]
 q=np.floor(lines[k,0]+span[k]*t[:,None]+512).astype(int)
 q=q[(q.min(1)>=0)&(q.max(1)<1024)]
 mask=np.ones((1024,1024),bool);mask[q[:,1],q[:,0]]=False
 field=gaussian_filter(np.maximum(0,1-distance_transform_edt(mask)/19),.91)
 texture=np.rint(field*255).astype('u1').tobytes()
 encoder=zlib.compressobj(9,zlib.DEFLATED,-15);packed=encoder.compress(texture)+encoder.flush()
 assert zlib.decompress(packed,-15)==texture
 (dest/'R160Shore.bytes').write_bytes(packed)
 stats['waterline_sha256']=hashlib.sha256(packed).hexdigest()
 stats['waterline_segments']=len(lines);stats['waterline_bytes']=len(packed)
 stats['waterline_pixels_sha256']=hashlib.sha256(texture).hexdigest()
def canopy(tile,p,n,h,shrub,rng):
 u,w=frame(n)
 phase=rng.uniform(0,math.tau)
 if shrub:
  # On cliffs, juvenile shrubs trail down and out along a damp seam.
  a=np.arange(7)*math.tau/7+phase
  shape=np.outer(np.cos(a)*rng.uniform(.37,.76,7),u)+np.outer(np.sin(a)*rng.uniform(.27,.48,7),w)
  offset=np.outer(np.sin(a*2+phase)*.081,Y)
  rows=[];colors=[]
  mt=rng.choice([7,9,11,21,25],p=[.19,.16,.28,.15,.22])
  for y,r in [(-.41,.18),(-.095,.91),(.113,1),(.264,.36)]:
   rows.append(p+h*(shape*r+Y*y+offset+w*(.119-.28*y)))
   colors.append(mt+np.clip(.52+.94*y+rng.uniform(-.15,.15,7),.08,.94))
  tile.shell(rows,colors)
  return
 # Bent trunk with three offset asymmetric bough tiers. The boughs pass
 # through the centreline of the trunk so none float above the rock.
 tilt=(w*.126+u*.091)*h
 a=np.arange(5)*math.tau/5+phase
 circle=np.c_[np.cos(a),np.zeros(5),np.sin(a)]
 tile.shell([p+y*(Y*h+tilt)+h*r*circle for y,r in [(-.16,.041),(.41,.027),(.96,.012)]],10.28)
 needle=rng.choice([11,21,25])
 for j in range(3):
  a=np.arange(6)*math.tau/6+phase+j*1.17
  fan=np.c_[np.cos(a),np.zeros(6),np.sin(a)]*rng.uniform(.72,1.23,6)[:,None]
  height=.288+.219*j
  spread=.292-.074*j
  rows=[];colors=[]
  for y,r,level in [(-.048,.30,.16),(.036,1,.4),(.328,.145,.75)]:
   z=height+y
   rows.append(p+z*(Y*h+tilt)+h*(fan*(spread*r)+np.outer(.046*np.sin(3*a+phase),Y)))
   colors.append(needle+level+rng.uniform(-.08,.089,6))
  tile.shell(rows,colors)

def ranges(kind):
 return {9:(230,340,465),10:(145,219,322),11:(674,890,1120),12:(93,147,214)}[kind]
def validate_contacts(a,b):
 # Separating axes of two triangles, including coplanar edge normals.
 a=np.stack(a).astype('<f4').astype(float);b=np.stack(b).astype('<f4').astype(float)
 u=a-np.roll(a,1,1);v=b-np.roll(b,1,1)
 n=np.cross(u[:,0],u[:,1]);m=np.cross(v[:,0],v[:,1])
 axes=np.concatenate([n[:,None],m[:,None],np.cross(u[:,:,None],v[:,None,:]).reshape(-1,9,3),
                      np.cross(n[:,None],u),np.cross(m[:,None],v)],axis=1)
 axes/=np.maximum(np.linalg.norm(axes,axis=2,keepdims=True),1e-15)
 pa=a@axes.transpose(0,2,1);pb=b@axes.transpose(0,2,1)
 gap=np.maximum(pa.min(1)-pb.max(1),pb.min(1)-pa.max(1)).max()
 assert gap<.00025,gap
 return round(float(max(0,gap*1000)),6)
def build(dest):
 route=np.load(base/'track.npz')['route'].astype(float)
 a=np.load(base/'anchors.npz')
 groups={};stats=Counter()
 proof=np.load(base/'contacts.npz')
 witness=proof['source'];pairs=proof['links'];sideA=[];sideB=[]
 for i,(p,n,h,role,source,stage) in enumerate(zip(*(a[k] for k in ('pos','normal','h','role','mesh','stage')))):
  # The supplied terrain face is a three-point witness, preserving a
  # compact offline proof of surface placement without a scene export.
  tri=a['triangle'][i].astype(float)
  fac=(tri[1:]-tri[0]).T;uv=np.linalg.lstsq(fac,p-tri[0],rcond=None)[0]
  assert np.min(uv)>-.001 and np.sum(uv)<1.001 and np.linalg.norm(tri[0]+fac@uv-p)<.001
  kind=[9,10,11,12,9][role];pitch={9:212,10:196,11:399,12:175}[kind]
  rng=np.random.default_rng(71601+i);tile=Tile()
  if role==4:foot(tile,p,n,h,rng)
  elif role in (0,2):ribs(tile,p,n,h,source!=473,role==2,rng)
  else:canopy(tile,p,n,h,role==3 or h<2.5,rng)
  for j,block in enumerate(tile.blocks):
   ix=len(sideA)
   aid,comp,parent,face,other=pairs[ix]
   assert i==aid and j==comp and -1<=parent<j
   def points(piece,triangle):
    f=tile.faces[piece]
    return tile.blocks[piece][f[triangle]-f.min(),:3]
   sideA.append(points(j,face))
   sideB.append(witness[ix] if parent<0 else points(parent,other))
  key=(kind,math.floor(p[0]/pitch),math.floor(p[2]/pitch))
  group=groups.setdefault(key,Tile())
  group.blocks.extend(tile.blocks);group.faces.extend(f+group.count for f in tile.faces);group.count+=tile.count
  stats['kind'+str(kind)]+=1;stats['stage'+str(stage)]+=1
 assert len(sideA)==len(pairs)
 stats['components']=len(sideA)
 stats['direct_terrain_links']=int(np.sum(pairs[:,2]==-1))
 stats['largest_contact_gap_mm']=validate_contacts(sideA,sideB)
 stream=BytesIO();bounds=[];alltri=[]
 for key,tile in sorted(groups.items()):
  pos=np.vstack(tile.blocks).astype('<f4');faces=np.vstack(tile.faces).astype('<i4')
  assert 3<=len(pos)<65536 and faces.size<400000 and faces.min()==0 and faces.max()==len(pos)-1
  assert np.isfinite(pos).all() and np.linalg.norm(pos[:,3:6],axis=1).min()>.999
  assert not np.ptp(np.floor(pos[faces,6]),axis=1).any()
  x,y,z=pos[faces,:3].transpose(1,0,2)
  assert np.min(np.linalg.norm(np.cross(y-x,z-x),axis=1))>1e-6
  stream.write(struct.pack('<iii',key[0],len(pos),faces.size));stream.write(pos.tobytes());stream.write(faces.tobytes())
  xyz=pos[:,:3];lo=xyz.min(0);hi=xyz.max(0)
  bounds.append((key[0],lo,hi,len(faces)))
  stats['triangles']+=len(faces);stats['vertices']+=len(pos);stats['tiles']+=1
  alltri.append(pos[faces,:3])
 # Upper bound nearest-segment error by half the longest sample interval.
 # Enclose each full triangle in its centroid sphere, no vertex-only tests.
 t=np.vstack(alltri).astype(float);c=t.mean(1);radius=np.linalg.norm(t-c[:,None],axis=2).max(1)
 minimum=np.inf
 for st in range(5):
  section=route[route[:,0]==st]
  v=section[:,1:4];step=np.linalg.norm(np.diff(v,axis=0),axis=1).max()*.5
  dist=cKDTree(v).query(c)[0]
  margin=np.sqrt(np.maximum(0,dist**2-step**2))-radius-section[:,4].max()*.5
  minimum=min(minimum,margin.min())
 stats['safety_margin_m']=round(float(minimum),4)
 for tier in range(3):
  used=route[(route[:,0]>=1)&(route[:,0]<=3),1:4][::5]
  draws=np.zeros(len(used),int);tris=draws.copy()
  for kind,lo,hi,nt in bounds:
   vis=np.linalg.norm(used-np.clip(used,lo,hi),axis=1)<ranges(kind)[tier]+16
   draws+=vis;tris+=vis*nt
  stats['tier%d_max_blocks'%tier]=int(draws.max());stats['tier%d_max_triangles'%tier]=int(tris.max())
 stats['toe_boulders']=int(np.sum(a['role']==4))
 dest.mkdir(exist_ok=True,parents=True)
 shoremap(dest,stats)
 stats['sha256']=hashlib.sha256(stream.getvalue()).hexdigest();stats['bytes']=stream.tell()
 print(dict(stats))
 assert minimum>=3.2 and stats['triangles']<=165000
 dest.mkdir(exist_ok=True,parents=True)
 (dest/'R160Highlands.bytes').write_bytes(stream.getvalue())
 (dest/'metrics.json').write_bytes((json.dumps(dict(stats),indent=2)+'\n').encode())
if __name__=='__main__':build(Path(sys.argv[1]))
