from pathlib import Path
import numpy as np, re,struct,sys
root=Path(sys.argv[1])
meshes=root/'NEW_R08_Garage/Meshes'
from hashlib import sha256
import json
resource=root/'NEW_R10/Resources'
if not resource.exists():resource=root/'Resources'
def digest(x):return sha256(x).hexdigest()
slots=[0,15,1,15,16,0,1,15,16]
names=['','ClassicV8Fastback','ElectricSportsSaloon','Hypercar','PocketRocketHatch','RallyHatchback','TargaSportsCar','TrackDayCoupe','WidebodyDriftCoupe']
def read(slot):
 b=(meshes/(names[slot]+'_Body.asset')).read_text('utf8')
 field=lambda p: re.search(p+r': ([^\n]+)',b).group(1)
 fmt='<u4' if int(field("m_IndexFormat")) else '<u2'
 offset,size,base,first,vc=map(int,re.findall('firstByte: (\\d+)\\s+indexCount: (\\d+)\\s+topology: 0\\s+baseVertex: (\\d+)\\s+firstVertex: (\\d+)\\s+vertexCount: (\\d+)',b)[slots[slot]])
 t=np.frombuffer(bytes.fromhex(field('m_IndexBuffer')),fmt,count=size,offset=offset).astype(int)+base
 a=np.frombuffer(bytes.fromhex(field('_typelessdata')),dtype='<f4').reshape(int(field("m_VertexCount")),-1)
 return a,t.reshape(-1,3)


path=Path(__file__).with_name('checks.json')
stamp=json.loads(path.read_text('utf8')) if path.exists() else {}
found={}
kit=(resource/'R10Kit.bytes').read_bytes()
assert digest(kit)=='035a4e2d5d3e50bcf2d68a443c6d4e577beb13c1003457feb5d58daa757ad96a'
nv,ni=struct.unpack_from('<ii',kit)
assert (nv,ni)==(64918,351186)
k=np.frombuffer(kit,dtype='<f4',count=nv*7,offset=8).reshape(nv,7)
t=np.frombuffer(kit,dtype='<i4',count=ni,offset=8+nv*28).reshape(-1,3)
v=k[:,:3].astype(float);n=k[:,3:6].astype(float)
fn=np.cross(v[t[:,1]]-v[t[:,0]],v[t[:,2]]-v[t[:,0]])
assert np.min((fn*n[t].mean(1)).sum(1))>0
print('812 verified',nv,'vertices,',ni//3,'outward triangles')
if len(sys.argv)==3 and sys.argv[2]!='--record':
 src=Path(sys.argv[2])
 old=(src/'NEW_R10/Resources/R10Kit.bytes').read_bytes()
 assert digest(old)=='65b2e63ab681bb9a790a81061549912edf674379eb5a045bda666e8bad229f8a'
 assert old[8+nv*28:]==kit[8+nv*28:]
 a=np.frombuffer(old,dtype='<f4',count=nv*7,offset=8).reshape(nv,7)
 assert np.array_equal(a[:,[0,1,2,6]],k[:,[0,1,2,6]])
else:src=None
for slot in range(1,9):
 a,t=read(slot)
 assert a.shape[1]==12
 idx=np.unique(t)
 name=names[slot]+'_Body.asset'
 b=(meshes/name).read_bytes()
 start=b.index(b'_typelessdata: ',b.index(b'm_VertexData:'))+len(b'_typelessdata: ')
 offsets=(idx[:,None]*a.shape[1]+np.arange(3,6)[None,:])*8+start
 offsets=(offsets[:,:,None]+np.arange(8)).ravel()
 m=np.frombuffer(b,np.uint8).copy()
 m[offsets]=0
 found[name]=dict(normals=digest(a[idx,3:6].astype('<f4').tobytes()),nonpaint=digest(m.tobytes().replace(b'\r\n',b'\n')))
 if src:
  old=(src/'NEW_R08_Garage/Meshes'/name).read_bytes()
  ostart=old.index(b'_typelessdata: ',old.index(b'm_VertexData:'))+len(b'_typelessdata: ')
  x=np.frombuffer(old,np.uint8).copy()
  oo=offsets-start+ostart
  changed=np.any((x[oo]!=np.frombuffer(b,np.uint8)[offsets]).reshape(-1,24),axis=1).sum()
  assert changed>0
  x[oo]=0
  assert m.tobytes().replace(b'\r\n',b'\n')==x.tobytes().replace(b'\r\n',b'\n')
  print(name,changed,'paint normals changed. All other bytes identical after EOL normalization.')
 if stamp:assert found[name]==stamp[name],name
blob=(resource/'R168Polish.bytes').read_bytes()
found['R168Polish.bytes']=digest(blob)
version,items=struct.unpack_from('<ii',blob)
pos=8
assert version==168 and items==30
counts=np.zeros(12,int)
for _ in range(items):
 slot,nv,count,width=struct.unpack_from('<iiiB',blob,pos)
 pos+=13+width+36
 rows=np.frombuffer(blob,dtype=[('id','<i4'),('n','<i2',(3,))],offset=pos,count=count)
 pos+=10*count
 assert rows['id'].min()>=0 and rows['id'].max()<nv
 assert len(np.unique(rows['id']))==count
 assert np.max(abs(np.linalg.norm(rows['n'].astype(float),axis=1)-32767))<1
 counts[slot]+=count
assert pos==len(blob) and counts.tolist()==[0]+[1]*8+[136,148,88]
print('8 baked primary surfaces, 22 import parts. Eligible native split corners:',*counts[9:])
if len(sys.argv)==3 and sys.argv[2]=='--record':
 path.write_text(json.dumps(found,indent=2)+'\n',encoding='utf8')
else:assert found==stamp
