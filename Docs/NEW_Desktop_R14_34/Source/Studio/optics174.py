"""NEW R14.34: form the 812 heat exchanger, extrusion profiles and projector retainers.
Input: the R14.33 Resources folder. Never modifies inputs. Units below are millimetres.
"""
import numpy as np, struct, hashlib, json, zlib, sys
from pathlib import Path
src=Path(sys.argv[1]);out=Path(sys.argv[2]);out.mkdir(exist_ok=True,parents=True)
assert src.resolve()!=out.resolve()
report={}
def unit(x):return x/np.maximum(np.linalg.norm(x,axis=-1,keepdims=True),1.e-12)
X,Y,Z=np.eye(3)
def front():
 data=(src/'R155AeroData.bytes').read_bytes()
 nv,ni=struct.unpack_from('<ii',data)
 assert (nv,ni)==(29472,97092)
 a=np.frombuffer(data,'<f4',nv*7,8).reshape(nv,7)
 t=np.frombuffer(data,'<u4',ni,8+28*nv).reshape(-1,3)
 assert t[:4084].max()==4515 and t[4084:].min()==4516 and set(a[:4516,6])=={0.,1.,2.}
 verts=[a[4516:]];faces=[t[4084:].astype(int)-4516]
 def strip(left,right,tag,guide):
  i=sum(len(v) for v in verts)
  p=np.stack((left,right),axis=1).reshape(-1,3)
  n=unit(np.cross(right-left,np.gradient((left+right)*.5,axis=0)))
  if (n*guide).sum()<0:n*=-1
  assert np.isfinite(n).all() and (np.linalg.norm(n,axis=1)>.99).all()
  k=i+np.arange(len(left)-1)*2
  faces.append(np.vstack([np.c_[k,k+1,k+2],np.c_[k+1,k+3,k+2]]))
  verts.append(np.c_[p*.001,np.repeat(n,2,0),np.full(len(p),tag)])
 def form(x,v,d=0):
  x,v=np.broadcast_arrays(x,v)
  x=x*(.836+.164*v)
  lo=259+40*(x/560)**4
  hi=461-16*(x/560)**4
  return np.c_[26+x,lo+v*(hi-lo),2242-.000255*x*x-.009*x-9*(v-.55)**2-17*(1-v)**3+d]
 def blade(p,axis,w,deep,tag):
  # Curved shoulder with a brushed crown and a dark, recessed web.
  profile=[(-w,-deep),(-w,-1.45),(-.91*w,-.56),(-.65*w,-.1),(.65*w,-.1),(.91*w,-.56),(w,-1.45),(w,-deep)]
  for j,((x0,z0),(x1,z1)) in enumerate(zip(profile,profile[1:])):
   strip(p+x0*axis+z0*Z,p+x1*axis+z1*Z,1 if j in [0,6] else tag, (x1-x0)*Z-(z1-z0)*axis)
 # Put the narrow uprights behind the cross-bars instead of intersecting their crowns.
 for x in np.linspace(-544,544,35):
  blade(form(x,np.linspace(0,1,7),-4.4),X,2.35,17,1)
 for v in np.linspace(.025,.975,8):
  blade(form(np.linspace(-553,553,37),v),Y,2.24,13.8,2)
 span=np.linspace(-558,558,32)
 for v in (0.,1.):
  strip(form(span,v,-16),form(span,v,-72),1,(1-2*v)*Y)
 for x in (-552,552):
  t0=np.linspace(0,1,10)
  strip(form(x,t0,-16),form(x,t0,-72),1,-np.sign(x)*X)
 # Folded core, two visible faces of each aluminium fin, longitudinal stays and rear wall.
 for v in np.linspace(.025,.975,23):
  x=np.linspace(-552,552,16)
  r=form(x,v,-57)
  strip(r-.91*Y-3.5*Z,r,13,Z-Y)
  strip(r,r+.64*Y-4.4*Z,14,Z+Y)
 for x in np.arange(-450,500,150):
  p=form(x,np.linspace(0,1,9),-54)
  strip(p-X*2,p+X*2,13,Z)
 strip(form(span,0,-73),form(span,1,-73),0,Z)
 # Backstop the real bonnet air channels behind the headlamps.
 # Cover both directions of the thin fairing without obstructing the original slats.
 for side in (-1,1):
  u=np.linspace(230,570,15)
  z=1600-.00007*(u-400)**2
  base=np.c_[26+side*u,0*u+592,z]
  rim=np.c_[26+side*u,0*u+767,z+16]
  strip(base,rim,0,Z)
  strip(rim,rim+13*Y-20*Z,0,Z)
  for dy in (17,52,91,130):
   line=base+dy*Y+15*Z
   strip(line-3*Y,line+1.8*Y+3*Z,13,Z)
 v=np.vstack(verts).astype('<f4');f=np.vstack(faces)
 assert len(v)<65536 and f.size<400001 and f.min()>=0 and f.max()<len(v)
 q=v[f,:3];n=np.cross(q[:,1]-q[:,0],q[:,2]-q[:,0])
 assert np.isfinite(v).all() and (np.linalg.norm(n,axis=1)>1e-11).all()
 flip=(n*v[f,3:6].mean(1)).sum(1)<0
 f[flip]=f[flip,::-1]
 assert np.array_equal(v[:nv-4516],a[4516:]) and np.array_equal(f[:len(t)-4084],t[4084:]-4516)
 blob=struct.pack('<ii',len(v),f.size)+v.tobytes()+f.astype('<i4').tobytes()
 (out/'R155AeroData.bytes').write_bytes(blob)
 report['duct']={'before':len(t),'triangles':len(f),'vertices':len(v),'sha256':hashlib.sha256(blob).hexdigest()}
def lenses():
 d=zlib.decompress((src/'R152FrontOptics.bytes').read_bytes(),-15)
 count,n,ni=struct.unpack_from('<iii',d)
 assert (count,n,ni)==(12,5076,21252)
 fmt=np.dtype([('p','<i2',3),('uv','i1',2),('tag','u1')])
 v=np.frombuffer(d,fmt,n,12)
 t=np.frombuffer(d,'<u2',ni,12+n*9).reshape(-1,3)
 other=d[12+n*9+ni*2:]
 a=[v];f=[t];bases=[]
 for side in (-1,1):
  ids=(v['tag']==11)&(v['p'][:,0]*side>0)
  uv=v['uv'][ids].astype(float)/127
  o,e,y,sag=np.linalg.lstsq(np.c_[np.ones(len(uv)),uv,(uv**2).sum(1)],v['p'][ids]*.1,rcond=None)[0]
  b=np.stack([unit(e),unit(y),unit(np.cross(e,y))]);bases.append(o.tolist())
  assert abs(e@e-676)<7 and b[2,2]>.96
  def band(points,tag,angles):
   start=sum(len(w) for w in a)
   u=np.c_[np.cos(angles),np.sin(angles)]
   rings=[]
   for radius,z in points:
    layer=np.c_[radius*u,np.full(len(u),z)]
    r=np.zeros(len(u),fmt);r['p']=np.rint((layer@b+o)*10);r['tag']=tag
    r['uv']=np.rint(119*u);a.append(r)
    if len(rings):
     i=start+np.arange(len(angles)-1);j=i-len(u)
     tr=np.vstack([np.c_[j,i,j+1],np.c_[j+1,i,i+1]])
     f.append(tr)
    start+=len(u);rings.append(1)
  phi=np.linspace(0,np.pi*2,81)
  band([(24.7,-15.5),(24.85,-13.8),(25.5,-12.7),(26.5,-12.7),(27.1,-13.35),(27.2,-16.2)],16,phi)
  band([(34.4,-17.8),(34.65,-15.8),(35.5,-15.1),(35.95,-16.5)],17,phi)
  for k in range(28):
   a0=(k+.06)*np.pi/14;a1=(k+.94)*np.pi/14
   band([(27.45,-16.65),(28.65,-14.6),(33.3,-14.1),(34.25,-16.4)],18 if k%2 else 19,np.linspace(a0,a1,4))
  for k in range(6):
   th=(k+.5)*np.pi/3
   band([(39.65,-19.8),(40.45,-15.05),(42.1,-15.3),(42.5,-19.95)],17,th+np.linspace(-.083,.083,6))
 final=np.hstack(a);tri=np.vstack(f)
 pos=final['p'].astype(float)*.1
 q=pos[tri[len(t):]]
 assert (np.linalg.norm(np.cross(q[:,1]-q[:,0],q[:,2]-q[:,0]),axis=1)>.00001).all()
 assert len(final)<65536 and tri.size<300000 and tri.max()<len(final)
 result=struct.pack('<iii',count,len(final),tri.size)+final.tobytes()+tri.astype('<u2').tobytes()+other
 assert result[12:12+n*9]==v.tobytes() and result.endswith(other)
 blob=zlib.compress(result,level=9,wbits=-15)
 (out/'R152FrontOptics.bytes').write_bytes(blob)
 report['projectors']={'before':len(t),'triangles':len(tri),'vertices':len(final),'centres_mm':bases,'unchanged_cars':11,'sha256':hashlib.sha256(blob).hexdigest()}
front();lenses()
print(json.dumps(report,indent=2))
