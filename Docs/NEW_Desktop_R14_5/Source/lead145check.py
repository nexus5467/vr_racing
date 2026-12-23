"""NEW R14.5. Offline envelope screen based on the game's FBX, source and serialized canopy.
Run with bpy and NumPy as python lead145check.py ASSETS OUTPUT.
Output units are metres. Geometry remains in memory.
This is a sampled clearance screen for a specific encounter. It does not
simulate Unity, skinning compression, accessories, rocks or dynamic collisions.
The heading lag tests use constant travel speeds, not the vehicle physics.
Glass margins compare occupied surface voxels to the sampled tube. The two
signed margin columns are positive when separated. Water is measured at Y=0.
"""
from pathlib import Path
import sys,re,math,csv
import bpy,numpy as np
from scipy.spatial import cKDTree, ConvexHull
from scipy.ndimage import distance_transform_edt,map_coordinates
from scipy.spatial.transform import Rotation
base=Path(sys.argv[1]).resolve()
output=Path(sys.argv[2]); output.mkdir(parents=True,exist_ok=True)
lead=(base/'NEW_R10/Runtime/R145Lead.cs').read_text('utf-8-sig')
escort=(base/'NEW_R10/Runtime/R11Companion.cs').read_text('utf-8-sig')
leaderScale=float(re.search(r'const float Size\s*=\s*([\d.]+)',lead)[1])
escortScale=float(re.search(r'Companion.transform.localScale\s*=\s*Vector3.one\s*\*\s*([\d.]+)',escort)[1])
knots=np.array([[float(a.rstrip('f')) for a in row.split(',')] for row in re.findall(r'new Knot\(([^)]+)\)',escort)])
def number(text, expr):
 return float(re.search(expr,text)[1])
compact=re.sub(r'\s+','',escort)
assert 'axis.y=0;' in compact, 'This model expects level heading and bank only'
bankMax=number(compact,r'Quaternion.Euler\(0,0,([\d.]+)f?\*Mathf.Sin')
heave=number(compact,r'at.y\+=([\d.]+)f?\*Mathf.Sin')
sway=number(compact,r'at.z\+=([\d.]+)f?\*Mathf.Sin')
lag=number(compact,r'Quaternion.Slerp\(a.rotation,turn,1-Mathf.Exp\(-dt\*([\d.]+)f?')
main=re.sub(r'\s+','',lead)
lift=number(main,r'floaty=-51f\+([\d.]+)f?\*lift')
assert '+.72f*Mathf.Sin' in main and '1.25f*Mathf.Sin' in main and '+.16f*Mathf.Sin' in main
s=(base/'_Game/Environment/OceanTunnel/Meshes/Ocean_GlassCanopy.asset').read_text('utf8')
nv=int(re.search(r'm_VertexCount: (\d+)',s)[1])
v=np.frombuffer(bytes.fromhex(re.search(r'_typelessdata: ([0-9a-fA-F]+)',s)[1]),'<f4').reshape(nv,-1)[:,:3]
# Each serialized cross section consists of twelve quads. A 12 m sphere
# around its base centre covers the glass and a small outward margin.
rim=v.reshape(-1,48,3)
road=(rim[:,0]+rim[:,45])*.5
wide=np.max(np.linalg.norm(rim[:,::4]-road[:,None],axis=2),axis=1)>12
spread=(rim[wide,0]-rim[wide,45])*.5
road=np.vstack([road,*[road[wide]+k*spread for k in [-.6,-.3,.3,.6]]])
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=str(base/'_Import/Leviathan/MoonHarvest_Leviathan.fbx'))
meshes=[o for o in bpy.context.scene.objects if o.type=='MESH']
def coords(obj):
 o=obj.evaluated_get(bpy.context.evaluated_depsgraph_get())
 p=np.empty(3*len(o.data.vertices),'f4')
 o.data.vertices.foreach_get('co',p)
 mat=np.asarray(o.matrix_world)
 return p.reshape(-1,3)@mat[:3,:3].T+mat[:3,3]
def geometry():
 lo=1000;hi=-1000
 samples=[]
 for frame in np.arange(1.,60.01,.25):
  bpy.context.scene.frame_set(int(frame),subframe=frame-int(frame))
  p=np.vstack([coords(o) for o in meshes])[:,[0,2,1]]*[1,1,-1]
  bank=np.abs(p[:,0])*np.sin(np.radians(1.41))
  lo=min(lo,np.min(p[:,1]-bank))
  hi=max(hi,np.max(p[:,1]+bank))
  # Every integral frame retained for escort screening. Both possible
  # lateral conventions are considered. A voxel keeps all extremities.
  if frame==int(frame):samples.append((p*escortScale).astype('f4'))
 lo=lo*leaderScale-51.72
 hi=hi*leaderScale-50.28+lift
 crest=v[v[:,0]<-7600,1].max()
 lines=['MoonHarvest_Leviathan.fbx / main','scale %.0f'%leaderScale,'237 poses, frames 1 to 60 by quarter frame, 5 source meshes', 'roll bound 1.41 degrees, root Y -51 +/- 0.72 m + [0,%.3f] m lift'%lift,'lowest Y %.3f'%lo,'highest Y %.3f'%hi,'canopy crest X < -7600 %.3f'%crest,'minimum sampled vertical gap %.3f'%(lo-crest),'nominal water level 0, gap %.3f'%(-hi),'Source mesh sample only. Excludes attached objects, rock walls and runtime retargeting.']
 print('\n'.join(lines))
 (output/'LeadEnvelope.txt').write_bytes(('\n'.join(lines)+'\n').encode())
 data=np.vstack(samples)
 voxel=1.1
 q=np.round(data/voxel).astype(np.int32)
 # Round laterally outwards on both sides. The nearest sample can be up
 # to sqrt(3)*voxel/2 away from the actual occupied position.
 q[:,0]=abs(q[:,0]);code=q[:,0]+(q[:,1]+100)*512+(q[:,2]+300)*262144
 q=q[np.unique(code,return_index=True)[1]]*voxel
 q=np.vstack([q,q*[-1,1,1]])
 return q
def where(at,lane):
 i=np.clip(np.searchsorted(knots[:,0],at)-1,0,len(knots)-2)
 def asvec(k):
  t,x,y,n,s=knots[np.clip(k,0,len(knots)-1)].T
  return t,np.array([-x,y,n+lane*(s-n)]).T
 a,va=asvec(i-1);b,vb=asvec(i);c,vc=asvec(i+1);d,vd=asvec(i+2)
 t=np.clip((at-b)/(c-b),0,1)[:,None]
 u=(vc-va)*((c-b)/(c-a))[:,None]
 w=(vd-vb)*((c-b)/(d-b))[:,None]
 return vb+(vc-vb)*(t*t*(3-2*t))+t*(1-t)*((1-t)*u-t*w)
def norm(v):return v/np.linalg.norm(v,axis=-1,keepdims=True)
def axes(at,lane):
 f=where(at+3,lane)-where(at-3,lane);f[:,1]=0;f=norm(f)
 r=norm(np.cross([0,1,0],f))
 u=np.cross(f,r)
 angle=np.radians(bankMax*np.sin(at*.009))[:,None]
 return np.stack([r*np.cos(angle)+u*np.sin(angle),u*np.cos(angle)-r*np.sin(angle),f],axis=2)

def attitude(at,lane,speed):
 basis=axes(at,lane)
 if not speed:return basis
 qa=Rotation.from_matrix(basis).as_quat()
 weight=1.-math.exp(-lag*abs(float(at[1]-at[0])/speed))
 for i in range(1,len(qa)):
  dot=qa[i]@qa[i-1]
  if dot<0:qa[i]*=-1;dot=-dot
  angle=math.acos(min(dot,1.))
  if angle>1e-7:
   qa[i]=(qa[i-1]*math.sin((1-weight)*angle)+qa[i]*math.sin(weight*angle))/math.sin(angle)
 return Rotation.from_quat(qa).as_matrix()
def clearances(at,lane,speed):
 p=where(at,lane);basis=attitude(at,lane,speed)
 # Search all canopy stations within the bounding reach. Use a distance
 # field first, then exact nearest-voxel queries for the closest subset.
 ii,jj=np.where((abs(road[None,:,0]-p[:,None,0])<220)&(abs(road[None,:,2]-p[:,None,2])<220))
 local=np.einsum('ij,ijk->ik',road[jj]-p[ii],basis[ii])
 dist=map_coordinates(field,(local/voxel-origin).T,order=1,mode='constant',cval=140.)
 exact=dist<26.
 dist[exact]=body.query(local[exact])[0]
 # 12 m includes the 11.6 m lateral radius, the 2 m station interval
 # and a small safety margin. At both flares additional centres are used.
 tube=np.full(len(at),180.)
 np.minimum.at(tube,ii,dist-12.-halfDiagonal-math.hypot(heave,sway))
 water=-(basis[:,1]@skin.T).max(axis=1)-p[:,1]-heave-halfDiagonal
 return np.c_[at,p,tube,water]

voxel=1.1
halfDiagonal=voxel*math.sqrt(3)/2
q=geometry()
body=cKDTree(q);skin=q[ConvexHull(q).vertices]
cells=(q/voxel).round().astype(int)
origin=cells.min(0)-28
occupancy=np.ones(cells.max(0)+28-origin,bool)
occupancy[tuple((cells-origin).T)]=False
field=distance_transform_edt(occupancy)*voxel
lines=['lane,progress_m_per_s,samples,min_glass_margin_m,at_glass,min_surface_margin_m,at_surface']
for speed in [0,20,39,60,85,-15]:
 for lane in [0.,.25,.5,.75,1.]:
  at=np.arange(4360.,8691.,2.)
  if speed<0:at=at[::-1]
  values=clearances(at,lane,speed)
  worst,high=np.argmin(values[:,4:6],axis=0)
  lines.append('%.2f,%d,%d,%.3f,%.1f,%.3f,%.1f'%(lane,speed,len(at),values[worst,4],at[worst],values[high,5],at[high]))
  if speed==39 and lane in (0.,1.):
   np.savetxt(output/('EscortNorth.csv' if lane==0 else 'EscortSouth.csv'),values,delimiter=',',header='progress,rootX,rootY,rootZ,glass_margin_m,surface_margin_m',comments='',fmt='%.3f')
 print('progress rate',speed,lines[-1],flush=True)
(output/'EscortEnvelope.csv').write_bytes(('\n'.join(lines)+'\n').encode())
print('Escort',escortScale,'angular response',lag,'roll',bankMax,'amplitudes',heave,sway)
print('Nominal water level Y=0. Positive margins denote separation in the sampled model.')
