"""Check original stand and active race transforms without importing the project."""
from pathlib import Path
import re,struct,sys
import numpy as np
from scipy.spatial.transform import Rotation
assets=Path(sys.argv[1]);data=Path(sys.argv[2]).read_bytes()
def meshes(path):
 with path.open('rb') as f:
  while True:
   b=f.read(4)
   if not b:return
   key=f.read(int.from_bytes(b,'little')).decode()
   n,m=struct.unpack('<2I',f.read(8))
   v=np.fromfile(f,'<f4',3*n).reshape(n,3).astype(float)
   t=np.fromfile(f,'<i4',m).reshape(-1,3)
   yield key,(v,t)

src=assets/'UniversalVehicleController/ART/Prefabs/Vehicles'
def hierarchy(path):
 names={};transforms={};mapping={}
 for k,i,body in re.findall(r'^--- !u!(1|4) &(\d+)\n(.*?)(?=^--- !u!|\Z)',path.read_text('utf-8-sig'),re.M|re.S):
  if k=='1':
   name=re.search('  m_Name: (.*)',body)
   if name:names[i]=name[1]
   continue
  game=re.search(r'm_GameObject: {fileID: (\d+)',body)
  if not game:continue
  def vec(key):return [float(x.split(':')[1]) for x in re.search('  m_Local'+key+': {([^}]+)}',body)[1].split(',')]
  transform=np.eye(4)
  transform[:3,:3]=Rotation.from_quat(vec('Rotation')).as_matrix()@np.diag(vec('Scale'))
  transform[:3,3]=vec('Position')
  transforms[i]=(re.search(r'm_Father: {fileID: (\d+)',body)[1],transform)
  mapping[i]=game[1]
 rev={names.get(m,''):k for k,m in mapping.items()}
 def world(name,stand=None):
  key=rev[name]; matrix=np.eye(4)
  while key!=stand:
   parent,local=transforms[key]
   if parent=='0':break
   matrix=local@matrix
   key=parent
  return matrix
 return world
scene=assets/'Scenes/NEW_R147_Showroom.unity'
hall=hierarchy(scene)
ids=re.findall(r'root: {fileID: (\d+)}\s+prefab: ',scene.read_text('utf-8-sig'))
rows=[
 ('PG86/PG86_Drift',['PG86_Bumper_F_Light_2_3_R_','PG86_Wing_R','PG86_Hood_2','PG86_Bumper_F_2'],[0,.09517111,-.0035583973]),
 ('S34/S34_Race',['G34_Body_Glass_Headlight_F_R_','G34_Bumper_F_2','G34_Body_Light_Brake_R_'],[0,.13718177,.018342495]),
 ('GMS_4x4/GMS_4x4',['GMS_4x4_Body_MainLight_FR','GMS_4x4_Bumper_Front','GMS_4x4_Body'],[0,.20800008,.010267496])]
for i,(path,names,off) in enumerate(rows):
 race=hierarchy(src/(path+'.prefab'))
 d=dict(meshes(Path(sys.argv[3])/(str(9+i)+'.dat')))
 P=d[names[0]][0]
 M=hall(names[0],ids[9+i])
 model=(P-M[:3,3])@np.linalg.inv(M[:3,:3]).T
 centre=(model.min(0)+model.max(0))*.5
 raw=M[:3,:3]@centre+M[:3,3]
 expected=np.array([[.6200,.5936,2.0171],[.58498654,.77029654,2.02678853],[.51645,.9564,2.14485]])[i]
 print('slot',i+9,'lamp AABB centre',raw,'expected',expected,'delta mm',np.linalg.norm(raw-expected)*1000)
 assert np.linalg.norm(raw-expected)<.0001
 for part in names:
  A=hall(part,ids[9+i]);B=race(part);B[:3,3]+=off
  xyz=np.linalg.norm((A-B)[:3,3])*1000
  rot=abs((A-B)[:3,:3]).max()
  print(path,part,'translation mm',round(float(xyz),6),'linear delta',round(float(rot),7))
  assert xyz<.05 and rot<1e-4
 start,end=struct.unpack_from('<II',data,4+4*i)
 nv,nt,drv,dt=struct.unpack_from('<4I',data,start)
 assert start+16+nv*16+nt*2==end and dt<=nt and drv<=nv
 a=np.frombuffer(data,'(3,)<f4,(3,)i1,u1',nv,start+16)
 t=np.frombuffer(data,'<u2',nt,start+16+16*nv).reshape(-1,3)
 assert t.max()<nv and t[:dt//3].max()<drv
 p=a['f0'];A,B,C=p[t].transpose(1,0,2)
 n=a['f1'].astype(float)[t].sum(axis=1)
 assert np.all((np.cross(B-A,C-A)*n).sum(axis=1)>0)
 print('slot',9+i,'hall / race faces',nt//3,dt//3)
 if i==0:
  for z in [1.2605,-1.137]:
   mask=(np.abs(p[:,2]-z)<.411)&(np.abs(p[:,0])>.724)
   margin=np.hypot(p[mask,1]-.415,p[mask,2]-z).min()-.325
   print('static fender-trim radial separation (mm)',round(float(1000*margin),2))
   assert margin>.03
