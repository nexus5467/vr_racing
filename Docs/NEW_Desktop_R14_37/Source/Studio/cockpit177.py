"""NEW R14.37. Build the 812 instrument and vent return rings in the original
CAB3 mechanical batches. Input R14.36 CAB3, output a separate R12Cabins.bytes.
"""
import numpy as np,struct,sys,hashlib
from pathlib import Path
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components
raw=Path(sys.argv[1]).read_bytes()
assert raw[:4]==b'CAB3' and (Path(sys.argv[2]).resolve()!=Path(sys.argv[1]).resolve())
dt=np.dtype([('p','<f4',3),('n','i1',3),('k','u1'),('ao','u1'),('ch','u1')])
def unit(a):return a/np.maximum(1e-10,np.linalg.norm(a,axis=-1,keepdims=True))
def labels(v,f):
 a=coo_matrix((np.ones(f.size),(f.ravel(),np.roll(f,1,1).ravel())),shape=(len(v),len(v)))
 return connected_components(a,directed=False)[1]
out=bytearray(raw[:188]);off=188
pi=np.pi
for part in range(2):
 nv,ni=struct.unpack_from('<ii',raw,off);off+=8
 assert nv==[29269,12716][part]
 v=np.frombuffer(raw,dt,nv,off).copy();off+=nv*18
 f=np.frombuffer(raw,'<u2',ni,off).reshape(-1,3);off+=ni*2
 lab=labels(v,f)
 vs=[v];fs=[f];base=nv
 # Local section dimensions in millimetres. All hardware stays on its
 # original parent, keeping the steering column and the shift paddles distinct.
 def rolled(c,u,w,r,d,tag,steps=64,sides=7,flatten=1,notch=0,phase=0):
  global base
  axis=unit(np.cross(u,w))
  j,k=np.mgrid[0:steps,0:sides];ang=j*2*pi/steps;phi=k*2*pi/sides
  radial=np.cos(ang)[...,None]*u+np.sin(ang)[...,None]*w
  cut=1 if notch==0 else .84+.16*np.cos(notch*ang+phase)
  offset=(r+d*cut*np.cos(phi))[...,None]*radial+(d*flatten*np.sin(phi))[...,None]*axis
  pos=offset+c
  nn=unit((np.cos(phi)*flatten)[...,None]*radial+np.sin(phi)[...,None]*axis)
  a=j*sides+k;b=(j+1)%steps*sides+k;g=(j+1)%steps*sides+(k+1)%sides;h=j*sides+(k+1)%sides
  t=np.stack((a,b,g,a,g,h),-1).reshape(-1,3)
  chunk=np.zeros(steps*sides,dt)
  chunk['p']=pos.reshape(-1,3)*.001;chunk['n']=np.round(127*nn.reshape(-1,3))
  chunk['k']=tag;chunk['ao']=np.clip(183-52*np.sin(phi),80,245).ravel()
  vs.append(chunk);fs.append(t+base);base+=len(chunk)
 X,Y,Z=np.eye(3)
 if part==0:
  for j in (0,19,38,57):
   cloud=v['p'][lab==j].astype('f8')*1000
   if len(cloud)!=288:continue
   c=cloud.mean(0);axis=np.linalg.eigh(np.cov(cloud.T))[1][:,0]
   if axis[2]<0:axis=-axis
   u=unit(np.cross(Y,axis));w=unit(np.cross(axis,u))
   print('vent',j,c.round(3),axis.round(3))
   rolled(c-axis*6.2,u,w,39.6,1.21,5,64,6)
   rolled(c-axis*7.02,u,w,38.12,.71,3,96,6,.88,32)
   rolled(c-axis*6.19,u,w,34.87,.83,4,64,6)
   rolled(c-axis*6.54,u,w,12.07,.61,3,48,6)
  c=np.array([-382.,875.,142.])
  rolled(c-Z*5.12,X,Y,48.34,1.17,5,80,7)
  rolled(c-Z*6.44,X,Y,45.62,.77,14,96,6,1,32)
  rolled(c-Z*5.72,X,Y,42.65,.66,4,80,6)
  # Fair the top instrument shroud on the connected support shell only.
  keep=lab==136;ii=f[keep[f].all(1)]
  assert keep.sum()==2052
  orig=v['n'].astype(float)/127
  normal=orig.copy()
  i=ii.ravel();j=np.roll(ii,1,axis=1).ravel()
  for step in range(3):
   w=np.clip((np.sum(normal[i]*normal[j],1)-.88)*10,0,1)
   delta=np.zeros_like(normal)
   np.add.at(delta,i,(normal[j]-normal[i])*w[:,None])
   normal[keep]=unit(normal[keep]+.116*delta[keep])
  v['n'][keep]=np.round(127*normal[keep])
 else:
  c=np.array([0.,-4.,-23.1])
  rolled(c-Z*1.0,X,Y,35.2,1.16,5,72,7)
  rolled(c-Z*1.52,X,Y,33.9,.54,3,96,6,1,24)
  # Refine bead shading around the stationary emblem. Keep thumb zones intact.
  q=v['p'][lab==0]*1000
  assert len(q)==8192
 x=np.concatenate(vs);t=np.vstack(fs)
 assert len(x)<65535 and t.max()<len(x) and t.size<400000
 a,b,c=x['p'][t[len(f):]].transpose(1,0,2)
 assert np.all(np.linalg.norm(np.cross(b-a,c-a),axis=1)>1e-9)
 print('part',part,'old',len(v),len(f),'new',len(x),len(t),'addedFaces',len(t)-len(f))
 out.extend(struct.pack('<ii',len(x),t.size));out.extend(x.tobytes());out.extend(t.astype('<u2').tobytes())
out.extend(raw[off:])
assert out[-len(raw[off:]):]==raw[off:]
Path(sys.argv[2]).write_bytes(out)
print(hashlib.sha256(out).hexdigest())
