import numpy as np
import zlib, struct, sys, hashlib, math
from pathlib import Path
from scipy.spatial import cKDTree
from scipy.sparse import coo_matrix, csgraph
asset=Path('_Import/Leviathan/MoonHarvest_Leviathan.fbx')
class File:
 def __init__(self,p):
  self.b=Path(p).read_bytes()
  assert self.b[:18]==b'Kaydara FBX Binary' and struct.unpack_from('<I',self.b,23)[0]==7400
  self.changes={}
 def read(self,src,limit):
  while src+13<=limit:
   off,c,n,size=struct.unpack_from('<IIIB',self.b,src)
   if not off:return
   k=self.b[src+13:src+13+size].decode()
   yield k,src+13+size,n,off
   src=off
 def children(self,t):
  k,i,n,e=t
  return self.read(i+n,e)
 def get(self,t,key):return next(v for v in self.children(t) if v[0]==key)
 def prop(self,v):return self.b[v[1]:v[1]+v[2]]
 def array(self,v):
  raw=self.prop(v)
  n,c,l=struct.unpack_from('<III',raw,1)
  arr=np.frombuffer(zlib.decompress(raw[13:]) if c else raw[13:],dtype='<'+chr(raw[0]))
  assert len(arr)==n and len(raw)==l+13
  return arr
 def meshes(self):
  for t in self.read(27,len(self.b)):
   if t[0]=='Objects':
    for g in self.children(t):
     if g[0]=='Geometry' and self.prop(g).endswith(b'Mesh'):yield g
def graph(p,idx):
 a=idx.flatten()
 b=np.roll(idx,-1,axis=1).flatten()
 M=coo_matrix((np.ones(len(a)),(a,b)),shape=(len(p),)*2).tocsr()
 return csgraph.connected_components(M,directed=False)[1]
def geometry(f,g):
 p=f.array(f.get(g,'Vertices')).reshape(-1,3)
 q=f.array(f.get(g,'PolygonVertexIndex')).reshape(-1,4)
 idx=np.where(q<0,~q,q)
 uv=f.get(g,'LayerElementUV')
 u=f.array(f.get(uv,'UV')).reshape(-1,2)[f.array(f.get(uv,'UVIndex'))]
 return p.copy(),idx,u
def info(f,g):
 p,idx,uv=geometry(f,g)
 u,v=uv.T
 n=f.array(f.get(f.get(g,'LayerElementNormal'),'Normals')).reshape(-1,3)
 tooth=((u<.28)&(v<.806))|((u>.488)&(u<.628)&(v<.65))|((u>.523)&(u<.595)&(v<.691))
 regions=tooth.reshape(-1,4).all(1)
 root=np.intersect1d(idx[regions],idx[~regions])
 return p,idx,uv,n,regions,root
def normalize(v):
 return v/np.maximum(np.linalg.norm(v,axis=-1,keepdims=True),1e-12)
def smooth(a,b,x):
 t=np.clip((x-a)/(b-a),0,1)
 return t*t*(3-2*t)
def disp(f,g):
 p,idx,uv,n,reg,root=info(f,g)
 n=normalize(n)
 d=np.zeros_like(p)
 def push(w):d[:]+=w[:,None]*n
 x,y,z=p.T
 X=np.abs(x)
 if len(p)==764:
  # Sculpt the corneal dome around the visible pupil, not the occluded UV pole.
  radius=np.sqrt((X-.303)**2+(y-.512)**2+(z-2.367)**2)
  push(.0036*np.exp(-(radius/.034)**2)-.00073*np.exp(-((radius-.043)/.013)**2))
 elif len(p)==13924:
  # Long shallow overlapping folds along the flanks. Leave the spine and tips.
  strength=smooth(.085,.31,X)*(1-smooth(.49,.83,X))*smooth(-1.50,-.44,z)*(1-smooth(.67,1.15,z))
  push(.0033*strength*np.sin(28*z+6.3*y+3*X)*(.75+.25*np.cos(19*y))**2)
 elif len(p) in (8866,1928):
  if len(p)==8866:
   # The eye socket follows the sloping ridge. Raise its wet lip and sink a groove in the surrounding skin.
   u=.713*(z-2.367)-.701*(X-.303)
   v=(y-.513)+.356*u
   along=.713*(X-.303)+.701*(z-2.367)
   radial=np.sqrt((u/.085)**2+(v/.025)**2)
   mask=np.exp(-(along/.041)**2)*smooth(.20,.26,X)
   push(mask*(.0038*np.exp(-((radial-1.15)/.36)**2)-.00168*np.exp(-((radial-1.78)/.48)**2)))
   d[:,1]+=.00196*np.tanh(v/.01)*np.exp(-((radial-.93)/.44)**2)*mask
  # Upper palate and floor have different depth and orientation.
  roof=(len(p)==8866)
  zone=smooth(1.98,2.12,z)*(1-smooth(2.45,2.57,z))*(1-smooth(.085,.184,X))
  inside=(1-smooth(.405,.49,y)) if roof else smooth(-.135,-.045,y)
  face=smooth(.08,.55,(-1 if roof else 1)*n[:,1])
  waves=z*54+13*X+1.4*np.sin(19*X)
  wave=.0024*(.5+.5*np.cos(waves))**2-.0007
  if not roof:wave+=.0038*np.exp(-(X/.058)**2)
  push(zone*inside*face*wave)
  # The collar polygons are shared by the head mesh and the tooth islands.
  # Build contiguous rolled gums on the head side and narrow the crown on the other side.
  dist=cKDTree(p[root]).query(p)[0]
  cuff=.0029*np.exp(-(dist/.016)**2)-.0012*np.exp(-((dist-.024)/.013)**2)
  enamel=np.unique(idx[reg])
  cuff[enamel]=0
  push(cuff)
  d[enamel]=0
  groups=graph(p,idx[reg])
  count=0
  for j in np.unique(groups[enamel]):
   teeth=np.flatnonzero(groups==j)
   base=np.intersect1d(teeth,root)
   center=p[base].mean(0)
   vec=p[teeth]-center
   furthest=vec[np.argmax(np.linalg.norm(vec,axis=1))]
   length=np.linalg.norm(furthest)
   direction=furthest/length
   shaft=(vec@direction)[:,None]
   flank=vec-shaft*direction
   t=smooth(.025,.98,(shaft/length).clip(0,1))
   rim=(1-smooth(.0,.22,t))*.036
   taper=-.083*smooth(.26,.89,t)
   bend=normalize(np.array([-.36*np.sign(center[0]),.07,-1.]))
   bend-=direction*(bend@direction)
   d[teeth]=flank*(rim+taper)+t*t*length*(.024*direction+.032*bend)
   d[base]=.022*(p[base]-center)+.00128*n[base]
   count+=1
  assert count==(10 if roof else 6)
  print('tooth islands',count,'shared gum rim vertices',len(root))
 else:return
 # Limit changes by both diagonals. Guard small triangles and imported quads.
 tri=np.concatenate([idx[:,a] for a in ((0,1,2),(0,2,3),(1,2,3),(1,3,0))])
 def normals(q,t):
  a,b,c=q[t[:,0]],q[t[:,1]],q[t[:,2]]
  return np.cross(b-a,c-a)
 raw=normals(p,tri)
 size=np.linalg.norm(raw,axis=1)
 valid=size>1e-11
 for _ in range(20):
  new=normals(p+d,tri)
  scale=np.linalg.norm(new,axis=1)/np.maximum(size,1e-11)
  dot=(normalize(raw)*normalize(new)).sum(1)
  bad=valid & ((dot<.954)|(scale<.73)|(scale>1.32))
  if not np.any(bad):break
  d[np.unique(tri[bad])]*=.67
 assert not np.any(bad)
 # Preserve the imported split/smooth shading by transporting each normal
 # through the change of its area-weighted local tangent plane.
 def field(q):
  faces=normals(q,idx[:,(0,1,2)])+normals(q,idx[:,(0,2,3)])
  sums=np.zeros_like(q)
  for corner in idx.T:np.add.at(sums,corner,faces)
  return normalize(sums)
 before=field(p)
 after=field(p+d)
 v=np.cross(before,after)
 n1=normalize(n+np.cross(v,n)+np.cross(v,np.cross(v,n))/np.maximum(1+(before*after).sum(1)[:,None],1e-8))
 verts=(np.linalg.norm(d,axis=1)>1e-7).sum()
 print('mesh',len(p),'moved',verts,'max move',round(float(np.linalg.norm(d,axis=1).max()),6),'min cos',round(float(dot[valid].min()),5),'area range',round(float(scale[valid].min()),5),round(float(scale[valid].max()),5))
 assert np.isfinite(n1).all() and np.max(np.abs(np.linalg.norm(n1,axis=1)-1))<1e-5
 for node,values in [(f.get(g,'Vertices'),p+d),(f.get(f.get(g,'LayerElementNormal'),'Normals'),n1)]:
  old=f.prop(node)
  assert old[:1]==b'd' and len(f.array(node))==values.size
  buf=zlib.compress(values.astype('<f8').tobytes(),6)
  f.changes[node[1]]=b'd'+struct.pack('<III',values.size,1,len(buf))+buf
def export(f):
 out=bytearray(f.b[:27])
 def encode(start,end):
  cur=start
  for item in f.read(start,end):
   key,i,n,nextstart=item
   offset=len(out)
   out.extend(f.b[cur:i])
   payload=f.changes.get(i,f.prop(item))
   out.extend(payload)
   struct.pack_into('<I',out,offset+8,len(payload))
   if i+n<nextstart:encode(i+n,nextstart)
   struct.pack_into('<I',out,offset,len(out))
   cur=nextstart
  if end>cur:
   assert end-cur==13 and not any(f.b[cur:end])
   out.extend(f.b[cur:end])
 last=list(f.read(27,len(f.b)))[-1][-1]
 encode(27,last+13)
 tail=f.b[last+13:]
 assert tail[:16].hex()=='fabcab09d2c9d763b777f8801efc2a72' or tail[:16].hex()=='fabca809d2c9d763b777f8801efc2a72'
 out.extend(tail[:16])
 out.extend(bytes(16-len(out)%16))
 out.extend(tail[-144:])
 return out
if __name__=='__main__':
 src=Path(sys.argv[1])/asset
 f=File(src)
 assert hashlib.sha256(f.b).hexdigest()=='a572d54f3980274ecf17411cec8ba6d953a51e32f76bbf41d2532c629fb14dff'
 for g in f.meshes():disp(f,g)
 assert len(f.changes)==8
 buf=export(f)
 target=Path(sys.argv[2])/asset
 assert target.resolve()!=src.resolve()
 target.parent.mkdir(exist_ok=True,parents=True)
 target.write_bytes(buf)
 print('output',len(buf),hashlib.sha256(buf).hexdigest())
