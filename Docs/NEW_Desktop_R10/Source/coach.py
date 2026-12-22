# NEW R10. Units in metres. Points specified in the driving frame (right, up, forward).
import bpy,bmesh,numpy as np,math,struct
from math import sin,cos,tau,pi
from pathlib import Path
from inspect10 import get,components
bpy.ops.wm.read_factory_settings(use_empty=True)
scene=bpy.context.scene
scene.unit_settings.system='METRIC'
X,Y,Z=np.eye(3);O=0*X
mats=[]
for name,c in [('Obsidian','131921'),('BrushedTitanium','8596a8'),('Nickel','d4dce6'),('CarbonCeramic','464e59'),('Amber','ffac27'),('BrakeRed','d12418'),('Ruby','670311'),('Guide','ff0b06'),('Projector','cbedff'),('DRL','eaffff'),('Tint','293950'),('CeramicWhite','e8ddce'),('Gold','b99251'),('Gunmetal','394150'),('Cabin','262c35')]:
 m=bpy.data.materials.new(name=name);m.diffuse_color=tuple((int(c[k:k+2],16)/255)**2.2 for k in (0,2,4))+(1,);mats.append(m)
class Part:
 def __init__(self):self.v=[];self.f=[];self.mt=[];self.flat=[]
 def group(self,v,f,slot,smooth=False):
  i=len(self.v);self.v.extend(v)
  for tri in f:self.f.append([i+t for t in tri]);self.mt.append(slot);self.flat.append(not smooth)
 def lathe(self,c,a,r,profile,slot,n=48,closed=True):
  a=np.array(a,float);a/=np.linalg.norm(a);b=np.array(r,float);b-=a*b.dot(a);b/=np.linalg.norm(b);z=np.cross(a,b)
  rings=[c+u*a+v*(np.cos(t)*b+np.sin(t)*z) for u,v in profile for t in np.arange(n)*tau/n]
  f=[]
  for k in range(len(profile) if closed else len(profile)-1):
   for j in range(n):
    i=k*n;j1=(j+1)%n;h=(k+1)%len(profile)*n;f.append((i+j,i+j1,h+j1,h+j))
  self.group(rings,f,slot,True)
 def tube(self,c,a,r,radius,width,slot,n=48):
  self.lathe(c,a,r,[(sin(t)*width,radius+cos(t)*width) for t in np.arange(6)*tau/6],slot,n)
 def disc(self,c,a,r,radius,depth,slot,n=20):
  z=np.cross(a,r);c=np.array(c)
  v=[c+a*d+radius*(cos(t)*r+sin(t)*z) for d in [0,depth] for t in np.arange(n)*tau/n]
  self.group(v,[(i,(i+1)%n,n+(i+1)%n,n+i) for i in range(n)]+[list(reversed(range(n))),list(range(n,2*n))],slot)
 def box(self,c,axes,dims,slot,b=.001):
  axes=np.array(axes);w,h,s=np.array(dims)*.5;b=min(w*.67,h*.67,b)
  v=[]
  for d in [-s,s]:
   for xx,yy in [(-w+b,-h),(w-b,-h),(w,-h+b),(w,h-b),(w-b,h),(-w+b,h),(-w,h-b),(-w,-h+b)]:
    v.append(c+xx*axes[0]+yy*axes[1]+d*axes[2])
  self.group(v,[(i,(i+1)%8,8+(i+1)%8,8+i) for i in range(8)]+[tuple(range(7,-1,-1)),tuple(range(8,16))],slot)
 def make(self,name,move=O):
  mesh=bpy.data.meshes.new(name);vv=np.array(self.v,float)
  mesh.from_pydata(vv[:,[0,2,1]].tolist(),[],self.f)
  for m in mats:mesh.materials.append(m)
  for p,mt,flat in zip(mesh.polygons,self.mt,self.flat):p.material_index=mt;p.use_smooth=not flat
  bm=bmesh.new();bm.from_mesh(mesh);bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
  bmesh.ops.triangulate(bm,faces=list(bm.faces),quad_method='BEAUTY');bm.normal_update()
  for e in bm.edges:
   if e.is_manifold and e.calc_face_angle(0)>.72:e.smooth=False
  bm.to_mesh(mesh);bm.free();mesh.update()
  obj=bpy.data.objects.new(name,mesh);scene.collection.objects.link(obj);obj.location=move[[0,2,1]]
  emit(mesh,name)
  return obj
def emit(mesh,name):
 mesh.calc_loop_triangles()
 count=len(mesh.loops)
 idx=np.empty(count,np.int32);mesh.loops.foreach_get('vertex_index',idx)
 positions=np.empty((len(mesh.vertices),3),'f');mesh.vertices.foreach_get('co',positions.ravel())
 normals=np.empty((count,3),'f');mesh.corner_normals.foreach_get('vector',normals.ravel())
 slots=np.array([p.material_index for p in mesh.polygons],dtype='f')
 data=np.column_stack([positions[idx][:,[0,2,1]],normals[:,[0,2,1]],np.repeat(slots,3)])
 data=data.reshape(-1,3,7)
 area=np.linalg.norm(np.cross(data[:,1,:3]-data[:,0,:3],data[:,2,:3]-data[:,0,:3]),axis=1)
 data=data[area>1e-11].reshape(-1,7)
 a,i=np.unique(data.round(6),axis=0,return_inverse=True)
 assert np.isfinite(a).all()
 Path('parts').mkdir(exist_ok=True)
 Path('parts/'+name+'.bin').write_bytes(struct.pack('<ii',len(a),len(i))+a.astype('<f4').tobytes()+i.astype('<i4').tobytes())
 print(name,len(a),len(i)//3)
def wheel():
 # Outboard direction +X, axle at origin. Ten splayed spokes in five swept pairs.
 w=Part()
 w.lathe(O,X,Y,[(-.113,.265),(-.112,.273),(.106,.274),(.132,.284),(.142,.282),(.144,.27),(.132,.257),(.086,.249),(-.105,.253)],13,72)
 w.tube(X*.142,X,Y,.277,.0031,2,80)
 w.lathe(O,X,Y,[(.124,.26),(.138,.263),(.14,.266),(.13,.27)],1,72)
 w.lathe(O,X,Y,[(.073,.024),(.085,.074),(.121,.089),(.137,.064),(.145,.035),(.143,.023)],13,42)
 for j in range(5):
  q=j*tau/5+.3
  for k in [-1,1]:
   v=[]
   for radius,d,bend,h in [(.055,.13,.02,.020),(.105,.139,.115,.018),(.188,.14,.15,.012),(.244,.132,.193,.014),(.267,.13,.199,.017)]:
    angle=q+k*bend+.29*(radius-.11)
    radial=Y*cos(angle)+Z*sin(angle);side=Y*-sin(angle)+Z*cos(angle)
    for width,depth in [(-h+.004,0),(h-.004,0),(h,-.004),(h*.83,-.031),(-h*.83,-.031),(-h,-.004)]:
     v.append(radial*radius+side*width+X*(d+depth))
   for a in range(6):
    w.group(v,[(i*6+a,i*6+(a+1)%6,i*6+6+(a+1)%6,i*6+6+a) for i in range(4)],1 if a==0 else 2 if a in [1,5] else 13,True)
  rad=Y*cos(q+.615)+Z*sin(q+.615)
  w.disc(rad*.052+X*.137,X,Y,.0106,.004,0,12);w.disc(rad*.052+X*.140,X,Y,.0075,.0065,2,6)
 w.disc(X*.134,X,Y,.035,.012,0,32);w.tube(X*.145,X,Y,.034,.002,2,36)
 w.disc(X*.145,X,Y,.028,.003,4,32)
 for i in (-1,0,1):w.box(X*.1485+Y*(i*.009),[Y,Z,X],[.004,.016,.001],0)
 # Cross drilled disc. Holes are shallow dark inserts with bevel rims.
 w.lathe(O,X,Y,[(.007,.094),(.007,.213),(.028,.215),(.031,.21),(.031,.084),(.018,.084)],3,72)
 w.lathe(O,X,Y,[(.028,.011),(.028,.108),(.053,.094),(.063,.056),(.062,.011)],13,42)
 for radius in [.12,.165,.207]:w.tube(.0313*X,X,Y,radius,.0006,1,52)
 for i in range(25):
  for j in range(4):
   q=i*tau/25+.027*j;a=cos(q)*Y+sin(q)*Z
   w.disc(a*(.131+.021*j)+X*.0312,X,Y,.004,.0005,0,6)
 w.make('Alloy',np.array([.83,.36,1.36]))
 b=Part();u=Z;v=Y
 b.box(.175*u+.047*X,[u,v,X],[.073,.199,.068],5,.021)
 b.box(.18*u+.083*X,[u,v,X],[.06,.167,.017],5,.018)
 for t in [-.057,.057]:b.disc(.089*X+v*t+u*.18,X,Y,.009,.004,13,10)
 for i in range(-3,4):b.box(X*.092+Y*.010*i+Z*.183,[Y,Z,X],[.004,.017,.002],11)
 b.make('Caliper',np.array([.83,.36,1.36]))
def lamps():
 v,f=get(4);r=Part()
 for pts,z in list(components(v,f[3]))[:4]:
  s=np.sign(pts[:,0].mean());a=np.array([s*.423,0,-.906]);a/=np.linalg.norm(a)
  depth=pts@a;front=pts[depth>depth.max()-.026]
  c=front.mean(0);c+=a*(depth.max()-c@a+.0037)
  r.lathe(c,a,Y,[(-.019,.073),(.001,.0755),(.006,.07),(.005,.053),(-.016,.053)],0,52)
  r.tube(c+a*.005,a,Y,.069,.0024,12,52)
  r.lathe(c,a,Y,[(0,.016),(.003,.06),(.009,.063),(.012,.051),(.012,.036),(.009,.019)],6,56)
  r.tube(c+a*.012,a,Y,.055,.0057,7,56);r.tube(c+a*.012,a,Y,.036,.0015,7,42)
  r.disc(c+a*.002,a,Y,.029,.01,0,32);r.tube(c+a*.013,a,Y,.024,.0015,1,32)
  r.disc(c+a*.011,a,Y,.017,.002,10,22)
  for n in range(20):
   q=tau*n/20;rad=cos(q)*Y+sin(q)*np.cross(a,Y)
   r.box(c+.012* a+.044*rad,[rad,np.cross(a,rad),a],[.007,.008,.003],7,.001)
 for s in (-1,1):
  c=np.array([.024+s*.732,.6478,1.899-.007*s]);a=np.array([s*.19,.11,1]);a/=np.linalg.norm(a);b=np.cross(Y,a);b/=np.linalg.norm(b)
  r.lathe(c,a,b,[(-.028,.066),(.004,.061),(.009,.053),(.006,.042),(-.03,.043)],1,40)
  r.tube(c+.01*a,a,b,.048,.004,9,36)
  r.disc(c-.003*a,a,b,.041,.012,10,36);r.disc(c+.011*a,a,b,.029,.006,8,36)
  r.tube(c+.012*a,a,b,.031,.0015,0,36)
  r.tube(c+.018*a,a,b,.024,.0014,10,36)
  r.tube(c+.018*a,a,b,.020,.002,8,36)
  for j in range(9):
   u=j/8
   p=np.array([.024+s*(.789+.041*u),.701+.055*u,1.796-.153*u-.007*s])
   r.box(p,[X,Y,Z],[.046-.012*u,.005,.006],9,.002)
  for i in range(5):
   u=i/4
   p=np.array([.027+s*(.471+.096*u),.553+.022*u,2.170-.054*u-.005*s])
   r.box(p,[X,Y,Z],[.013,.005,.006],9)
 for s in (-1,1):
  for x in [.575,.687]:
   a=np.array([s*.18,0,-.984]);c=np.array([s*x-.009,.382,-2.277+(x-.575)*.448+.007*s])
   r.lathe(c,a,Y,[(-.075,.054),(-.015,.054),(0,.055),(.003,.051),(-.005,.045),(-.076,.044)],1,36)
   r.tube(c,a,Y,.05,.003,2,34);r.disc(c-.05*a,a,Y,.044,.004,0,24)
 # Fins sit in the grille volume. Dark vent baffles prevent light leaks through the lamp sockets.
 for s in (-1,1):
  edges=[]
  for x,y,z in [(.46,.54,2.14),(.605,.615,2.012),(.703,.680,1.844),(.762,.712,1.688),(.777,.75,1.58)]:
   edges.extend([np.array([.022+s*(x-.090),y-.095,z-.015]),np.array([.022+s*(x-.090),y+.042,z-.047])])
  r.group(edges,[(j,j+1,j+3,j+2) for j in range(0,8,2)],0)
 for j in range(-13,14):
  x=.039*j
  a=np.array([.73*x,0,1]);a/=np.linalg.norm(a)
  r.box(np.array([.027+x,.354,2.206-.362*x*x]),[np.cross(Y,a),Y,a],[.003,.154-.25*x*x,.017],0,.0006)
 for j in range(5):
  for k in range(-13,13):
   x=(k+.5)*.039
   a=np.array([.73*x,0,1]);a/=np.linalg.norm(a)
   r.box(np.array([.027+x,.354+(j-2)*(.037-.045*x*x),2.212-.362*x*x]),[np.cross(Y,a),Y,a],[.0395+.012*x*x,.0035,.009],0,.0005)
 r.make('Optics')
wheel();lamps()
