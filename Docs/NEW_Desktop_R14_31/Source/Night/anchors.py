import numpy as np,struct,sys,pathlib,collections
root=pathlib.Path(sys.argv[1])
def meshes(name,kind=True):
 with (root/(name+'.bytes')).open('rb') as f:
  while b:=f.read(4):
   k=struct.unpack('<i',b)[0] if kind else -1
   v,t=struct.unpack('<ii',(b'' if kind else b)+f.read(8 if kind else 4))
   m=np.frombuffer(f.read(v*28),dtype='f4').reshape(-1,7)
   f.seek(t*4,1)
   yield k,m
m=np.vstack([m for k,m in meshes("R10Places") if m[:,0].max()>1100])
def region(k):
 return m[(np.floor(m[:,6])==k)&(m[:,0]>1100)]
points=[]
for x,y,z in region(6)[:,:3].reshape(-1,24,3).astype(float).mean(axis=1):
 points.append((x,y-0.05,z,1.0 if y>8 else 2.0))
g=region(36)
for part in np.split(g,np.flatnonzero((np.abs(np.diff(g[:,:3],axis=0))>2.5).any(axis=1))+1):
 if len(part)<50:continue
 x,y,z=part[:,:3].astype(float).mean(axis=0)
 a,b,c=part[:,3:6].astype(float).mean(axis=0)
 if np.linalg.norm([a,c])<.9:continue
 points.append((x+a*.08,y,z+c*.08,3+int(round(x*a+z*c))%3))
import re
text=(root.parent/'Runtime/R171Night.cs').read_text('utf8')
expected=np.asarray([list(map(float,r)) for r in re.findall(r'new Vector4\(([0-9.]+)f,([0-9.]+)f,([0-9.]+)f,([1-5])\),',text)])
assert expected.shape==(107,4)
assert np.abs(np.asarray(points)-expected).max()<=.00051
by_tag=collections.Counter(int(q[3]) for q in points)
print('Matched world anchors, rounded to nearest mm',dict(by_tag))
for f in ['R162Pack','R163Fastback','R163Rally','R166PG86','R166S34']:
 k,m=next(meshes(f,False))
 for tag in [6,8]:
  g=m[(np.round(m[:,6])==tag)&(m[:,0]>0)]
  assert len(g)>0
  print(f,('rear' if tag==6 else 'front'),len(g),'vertices',g[:,:3].mean(axis=0).round(3),'min',g[:,:3].min(axis=0).round(3),'max',g[:,:3].max(axis=0).round(3))
line=np.fromfile(root/'R164Line.bytes',dtype='<f4',count=612*5,offset=4).reshape(-1,5)
p=np.asarray(points,dtype=float)
origins=line[:,:3]+np.array([0,1.07,0])
axis=np.gradient(origins,axis=0)
axis=axis/np.linalg.norm(axis,axis=1,keepdims=True)
delta=p[None,:,:3]-origins[:,None,:]
sq=np.einsum('ijk,ijk->ij',delta,delta)
cost=sq*(2.55-1.97*np.clip(.28+np.einsum('ijk,ik->ij',delta,axis)/np.sqrt(sq+.01),0,1))*np.where(p[None,:,3]==1,.29,np.where(p[None,:,3]==2,1.34,.37))
for limit in (10,6):
 top=np.argsort(np.where(sq<6400,cost,1e10),axis=1)[:,:limit]
 valid=np.take_along_axis(sq,top,axis=1)<6400
 print('Budget',limit,'at least one static emitter in 80 m:',np.count_nonzero(valid.any(axis=1)),'of',len(origins))
 print('Grid candidate counts',collections.Counter(p[top[4],3].astype(int)))
 # A mirrored point should project to the same world-space azimuth and opposite elevation.
 source=p[top,:3]
 for ipd in (-.032,.032):
  o=origins[:,None,:]+np.cross(axis[:,None,:],np.array([0,1,0]))*ipd
  q=source.copy()
  road=line[:,1:2]
  q[:,:,1]=2*road-source[:,:,1]
  h=o[:,:,1]-road
  s=h/(h+source[:,:,1]-road)
  hit=o+(q-o)*s[:,:,None]
  incident=hit-o
  reflected=incident.copy();reflected[:,:,1]*=-1
  target=source-hit
  diff=reflected/np.linalg.norm(reflected,axis=2,keepdims=True)-target/np.linalg.norm(target,axis=2,keepdims=True)
  err=np.max(np.abs(diff[valid]))
  assert err<1e-5
  print('Eye',ipd,'flat-road reflection unit-vector error',round(err,9))
# Optical glass carrier, stop-ring and projector measurements from original player meshes.
import zlib
raw=(root/'R152TailFit.bytes').read_bytes()
n,t=struct.unpack('<ii',raw[:8])
v=np.frombuffer(raw[8:8+20*n],dtype='<f4').reshape(-1,5)
stop=v[(v[:,3]==6)&(v[:,0]>0),:3]
for outer in [0,1]:
 group=stop[(stop[:,0]>.625)==outer]
 assert len(group)>8
 print('812 player rear ring',outer,'stand centre',group.mean(axis=0).round(3))
raw=zlib.decompress((root/'R152FrontOptics.bytes').read_bytes(),-15)
n,t=struct.unpack('<ii',raw[4:12])
v=np.frombuffer(raw[12:12+9*n],dtype=[('pos','<i2',(3,)),('q','u1',(3,))])
p=v['pos']*.0001
projector=p[(v['q'][:,2]==11)&(p[:,0]>0)]
assert len(projector)>8
print('812 player projector stand centre',projector.mean(axis=0).round(3))
