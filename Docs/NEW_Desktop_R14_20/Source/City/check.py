"""Validate R05 pane coordinates, R10Places layers and the installed R160 shader sources."""
from pathlib import Path
import sys,re,numpy as np,struct,hashlib,json
root=Path(sys.argv[1])
src=root/'NEW_R10';kit=root/'NEW_R05'
def digest(p):return hashlib.sha256(('\n'.join(l.rstrip() for l in p.read_text('utf-8-sig').splitlines()).rstrip()+'\n').encode()).hexdigest()
pref=(kit/'Prefabs/NEW_R05_City.prefab').read_text(encoding='utf-8-sig')
ids=[int(x) for x in re.findall(r'm_Name: Shop(\d+)_\d+',pref)]
assert set(ids)==set(range(12))
areas=[]
for k in range(12):
 s=(kit/'Geometry'/f'Shop{k}.asset').read_text(encoding='utf-8-sig')
 offset,count=[int(t) for t in re.findall(r'firstByte: (\d+)\s+indexCount: (\d+)',s)[3]]
 assert 'm_IndexFormat: 0' in s
 v=np.frombuffer(bytes.fromhex(re.search(r'_typelessdata: (\w+)',s)[1]),'<f4').reshape(-1,6)
 f=np.frombuffer(bytes.fromhex(re.search(r'm_IndexBuffer: (\w+)',s)[1]),'<u2',count,offset).reshape(-1,3)
 tri=v[f]
 # Test glass surface behind the original front reveal, ignoring frame and canopy.
 face=tri[(np.abs(tri[:,:,2]+.58)<.0001).all(1)&(tri[:,:,5]<-.99).all(1)]
 widths=[]
 for x,w in ((-2.68,2.21),(0,2.82),(2.68,2.21)):
  xyz=face[np.abs(face[:,:,0].mean(1)-x)<w*.5,:,:3]
  assert np.allclose(xyz.min((0,1)),[x-w*.5,.155,-.58],atol=.0003)
  assert np.allclose(xyz.max((0,1)),[x+w*.5,3.025,-.58],atol=.0003)
  a,b,c=xyz.transpose(1,0,2)
  area=np.linalg.norm(np.cross(b-a,c-a),axis=1).sum()*.5
  assert abs(w*2.87-area)<.01
  widths.append(round(float(area),4))
 areas.append(widths)
assert np.allclose(areas[0],areas)
tiles={}
with (src/'Resources/R10Places.bytes').open('rb') as f:
 while b:=f.read(12):
  kind,n,c=struct.unpack('<iii',b)
  v=np.fromfile(f,'<f4',7*n).reshape(-1,7)
  t=np.fromfile(f,'<i4',c).reshape(-1,3)
  if kind not in (0,5):continue
  tile=tiles.setdefault(kind,dict(groups=0,glass_faces=0,walk_faces=0,kerb_faces=0,tactile_faces=0))
  tile['groups']+=1
  slot=np.floor(v[t[:,0],6]+.01)
  for i,name in ((26,'glass'),(15,'walk'),(18,'kerb'),(19,'tactile')):
   tile[name+'_faces']+=int((slot==i).sum())
paths=['Runtime/R146World.cs','Resources/R146Facade.shader','Resources/R10Street.shader','Resources/R160City.cginc']
w,s,t,h=[(src/p).read_text('utf-8-sig') for p in paths]
assert 'R160Quality.Tier==0?1:2' in w and 'if(type!=0)' in w
assert all('R160City.cginc' in x for x in [s,t])
assert 'R160Receiver(' in t and 'R160Receiver(' in h
assert 'UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX' in t
assert 'LitPassFragment(i,c)' in s
assert 'R160Range' in h and 'R10Env(' in h
print(json.dumps(dict(prefab_shops=len(ids),prefab_glass_panels=3*len(ids),models=len(areas),front_glass_area_m2=areas[0],route_tiles=tiles,sha256={p:digest(src/p) for p in paths}),indent=2))
