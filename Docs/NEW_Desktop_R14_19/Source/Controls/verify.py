"""Inspect a complete assembled CAB3 against the R158 source using NumPy."""
import io,struct,json,sys
from pathlib import Path
from hashlib import sha256
import numpy as np
def parse(path):
 data=io.BytesIO(path.read_bytes())
 assert data.read(8)==b'CAB3\x14\x00\x00\x00'
 cars=[]
 for i in range(20):
  parts=[]
  piv=np.frombuffer(data.read(180),'<f4').reshape(15,3)
  for j in range(2):
   n,count=struct.unpack('<ii',data.read(8))
   assert n<=65535 and 0<=count<=400000 and count%3==0
   v=np.frombuffer(data.read(n*18),[('p','<f4',3),('n','i1',3),('m','u1'),('a','u1'),('k','u1')])
   f=np.frombuffer(data.read(count*2),'<u2').reshape(-1,3)
   if len(v):
    assert f.max()<n and np.unique(f).size==n
    assert np.isfinite(v['p']).all() and np.max(v['m'])<32
    assert np.max(abs(np.linalg.norm(v['n'].astype(float),axis=1)-127))<1.1
    a,b,c=v['p'][f].transpose(1,0,2)
    assert np.min(np.linalg.norm(np.cross(b-a,c-a),axis=-1))>0
    for key in ('k','m'):assert not np.any(np.ptp(v[key][f],axis=1))
   parts.append((v,f))
  cars.append((piv,parts))
 assert not data.read()
 return cars
def selector(v,f,pivot):
 # Four isolated eight-sided bevelled slabs on the sequential cap.
 label=(v['k']==3)&(v['m']==26)
 assert label.sum()==136
 faces=f[label[f[:,0]]]
 assert len(faces)==256
 groups=(v['p'][label].astype(float).reshape(4,34,3)-pivot)*1000
 sizes=np.ptp(groups,axis=1)
 assert np.allclose(sizes,[[2.3,1.2,11.6],[11.6,1.2,2.3],[3.6,1.2,1.5],[11.6,1.5,2.3]],atol=.001)
 assert np.allclose(groups.mean(axis=1)[:,2],[-9.4,9.4,0,-9.4],atol=.001)
 assert groups[:,:,1].min()>82 and np.linalg.norm(groups[:,:,[0,2]],axis=2).max()<18.9
 a,b,c=v['p'][faces].astype(float).transpose(1,0,2)
 n=np.cross(b-a,c-a)
 assert (np.sum(n*v['n'][faces].astype(float).mean(1),axis=1)>0).all()
 # R13Motion reaches full weight at 82 mm on this donor. Compare winding
 # against each individual slab centre, not against the cap's centre.
 origin=groups.mean(1)
 centres=((a+b+c)/3-pivot)*1000
 assert np.all(np.sum(n*(centres-np.repeat(origin,64,axis=0)),axis=1)>0)
 return {'cab':15,'slabs':4,'channel':3,'material':26,'vertices':136,'triangles':256,
         'upshift_z_mm':-16,'downshift_z_mm':16,'mark_centres_z_mm':[-9.4,9.4,0,-9.4],
         'inverted_faces':0}
def audit(before,after):
 assert sha256(before.read_bytes()).hexdigest()=='cc56abd07c0e65a807621053306e58cff38e3e273a030fc68cdbe44da615cbbd'
 slots=[0,1,3,4,6,7,9,10,12,13,15,17]
 stats=[]
 for i,((p,aa),(q,bb)) in enumerate(zip(parse(before),parse(after))):
  assert p.tobytes()==q.tobytes()
  for j,((v,f),(w,g)) in enumerate(zip(aa,bb)):
   if i not in slots:
    assert v.tobytes()==w.tobytes() and f.tobytes()==g.tobytes()
    continue
   channels=set(v['k'])
   assert channels==set(w['k'])
   if j==0:
    if i==15:label=selector(w,g,q[3])
    assert v[v['k']==0].tobytes()==w[w['k']==0].tobytes()
    for k,angle in [(1,.229),(2,.158)]:
     def travel(a):
      x=a['p'][a['k']==k].astype(float)-q[k]
      across=np.linspace(0,angle,21)
      y=x[:,1,None]*np.cos(across)+x[:,2,None]*np.sin(across)
      z=-x[:,1,None]*np.sin(across)+x[:,2,None]*np.cos(across)
      return np.array([y.min(),z.max()])*1000
     delta=travel(w)-travel(v)
     stats.append({'cab':i,'pedal':k,'bottom_shift_mm':round(delta[0],4),'front_shift_mm':round(delta[1],4)})
     assert delta[0]>-1 and delta[1]<1
   else:
    offset=[0,1678,1312,1416,1312,1416,1678,1416,1416,0,0,0][slots.index(i)]
    a=v['p'][offset:offset+8192];b=w['p'][offset:offset+8192]
    assert np.array_equal(a,b)
    r=b.reshape(256,32,3).astype(float);c=r.mean(1)
    norm=w['n'][offset:offset+8192].reshape(256,32,3).astype(float)
    d=r-c[:,None]
    assert np.min(np.sum(norm*d,axis=2)/(np.linalg.norm(norm,axis=2)*np.linalg.norm(d,axis=2)))>.9999
 print(json.dumps({'before':sha256(before.read_bytes()).hexdigest(),'after':sha256(after.read_bytes()).hexdigest(),'tested_slots':len(slots),'unchanged_variants':20-len(slots),'sequential_mark':label,'pedal_envelope':stats},indent=2))
if __name__=='__main__':audit(*map(Path,sys.argv[1:]))
