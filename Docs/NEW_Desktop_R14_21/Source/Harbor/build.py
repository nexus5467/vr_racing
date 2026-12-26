"""R14.21 night harbour. Distances in metres in the local R08Passage frame."""
from pathlib import Path
from math import pi,sin,cos
import numpy as np,struct,io,hashlib,sys
C=529.53394
rng=np.random.default_rng(161832)
X,Y,Z=np.eye(3)
stone,cap,iron,plaster,tile,trim,wood,window,warm,ice,signal,pine,copper,glass,flag,sea,rail,brick,snow=range(19)
class Batch:
 def __init__(self):self.v=[];self.f=[];self.n=0
 def patch(self,P,T,k,b=.5):
  p=np.asarray(P,dtype=float);t=np.asarray(T,dtype=int)
  A,B,D=p[t].transpose(1,0,2)
  n=np.cross(B-A,D-A)
  assert np.linalg.norm(n,axis=1).min()>1e-6
  ns=np.zeros_like(p)
  for j in range(3):np.add.at(ns,t[:,j],n)
  ns/=np.linalg.norm(ns,axis=1)[:,None]
  self.v.append(np.c_[p,ns,np.broadcast_to(k+b,(len(p),))])
  self.f.append(t+self.n);self.n+=len(p)
 def face(self,p,k,b=.5):
  self.patch(p,[[0,j,j+1] for j in range(1,len(p)-1)],k,b)
 def bar(self,a,b,r,k,sides=5):
  a,b=map(np.array,[a,b]);d=b-a
  u=np.cross(d,X if abs(d[1])>abs(d[0]) else Y);u/=np.linalg.norm(u)
  w=np.cross(d,u);w/=np.linalg.norm(w)
  rim=[r*(u*cos(i*2*pi/sides)+w*sin(i*2*pi/sides)) for i in range(sides)]
  self.sides([rim+a,rim+b],k)
 def box(self,p,w,h,d,k,b=.5,axes=(X,Y,Z)):
  x,y,z=np.asarray(axes)*np.array([w,h,d])[:,None]*.5
  for a,f,e in ((x,y,z),(y,z,x),(z,x,y)):
   for s in (-1,1):
    q=np.asarray(p)+e*s
    self.face([q-a-f*s,q+a-f*s,q+a+f*s,q-a+f*s],k,b)
 def sides(self,rows,k,b=.5):
  n=len(rows[0]);m=len(rows)
  a=np.arange(n*(m-1));d=a+1-(a%n==n-1)*n
  self.patch(np.vstack(rows),np.vstack([np.c_[a,d,a+n],np.c_[d,d+n,a+n]]),k,b)
 def lathe(self,p,rings,k,n=12,b=.5,ends=True):
  a=(np.arange(n)+.5)*2*pi/n
  edge=np.c_[np.cos(a),a*0,-np.sin(a)]
  seq=[np.asarray(p)+edge*r+Y*h for h,r in rings]
  self.sides(seq,k,b)
  if ends:self.face(seq[0][::-1],k,b);self.face(seq[-1],k,b)
 def encode(self,index,out):
  v=np.vstack(self.v).astype('<f4');f=np.vstack(self.f).astype('<i4')
  assert len(v)<65536 and f.max()<len(v) and f.size<=400000 and np.isfinite(v).all()
  A,B,D=v[f,:3].transpose(1,0,2)
  assert np.min(np.linalg.norm(np.cross(B-A,D-A),axis=1))>1e-6
  # A gap in the scene as well as the roadway. No triangle can span the air lane.
  tri=v[f,:3]
  hit=(tri[:,:,0].min(1)<561)&(tri[:,:,0].max(1)>544)&(tri[:,:,2].min(1)<3097)&(tri[:,:,2].max(1)>3081)
  assert not hit.any()
  print('group',index,'vertices',len(v),'faces',len(f),'bounds',v[:,:3].min(0),v[:,:3].max(0))
  out.write(struct.pack('<ii',len(v),f.size));out.write(v.tobytes());out.write(f.tobytes())
base,medium,fine=Batch(),Batch(),Batch()
def top(side,z):
 if side<0:return 130.79
 return 124.79+2.408*((z-3026)/56)**2 if z<3082 else 126.748-.055*(min(3126,z)-3096)
def island(side,lo,hi,depth):
 # The inner shelf meets the road soffit with 290 mm of overlap. Vary the
 # outer cliff line only. Both ends of the right channel remain unbridged.
 x=C+side*23;steps=20 if side<0 else 10
 zs=np.linspace(lo,hi,steps+1)
 inner=[];outer=[];edge=[]
 for j,z in enumerate(zs):
  r=1 if j not in (0,steps) else .71
  p=np.array([x,top(side,z),z])
  a=p-side*X*rng.uniform(7.4,9.1)
  b=p+side*X*(rng.uniform(29,33)*r)
  inner.append(a);outer.append(b)
  edge.append(p+side*X*8.4)
 for j in range(steps):
  if side>0:
   # A shoulder joint 1.25 m beyond the carriageway lets bypass mode
   # move the rock under the road, without moving the district.
   c1=inner[j].copy();c2=inner[j+1].copy();c1[0]=c2[0]=x+7.25
   e1=inner[j].copy();e2=inner[j+1].copy();e1[0]=e2[0]=x+9.05
   base.face([inner[j],c1,c2,inner[j+1]],cap,.25)
   base.face([c1,e1,e2,c2],stone,.52)
   base.face([e1,outer[j],outer[j+1],e2],cap,.25)
  else:
   base.face([inner[j],outer[j],outer[j+1],inner[j+1]],cap,.25)
  # Coping and a line of recessed lights on the exposed rock face.
  for a,b in ((inner[j],inner[j+1]),(outer[j],outer[j+1])):
   base.face([a+Y*.06,b+Y*.06,b-Y*1.95,a-Y*1.95],iron)
   base.bar(a+Y*.03,b+Y*.03,.178,trim,6)
   medium.bar(a-Y*.4,b-Y*.4,.081,ice,4)
 ring=np.array(inner+list(reversed(outer)))
 # Add vertices across the broad ends for the angular fracture pattern.
 def end(a,b):
  if side<0:return [a*(1-t)+b*t for t in np.arange(1,7)/7]
  xs=[x+f for f in (-4,0,4,7.25,9.05,16)]
  if a[0]>b[0]:xs.reverse()
  return [a+X*(u-a[0]) for u in xs]
 ring=np.array(inner+end(inner[-1],outer[-1])+list(reversed(outer))+end(outer[0],inner[0]))
 o=np.array([x+side*9.,ring[:,1].mean(),(lo+hi)*.5])
 prev=ring
 for i,(drop,s,jitter) in enumerate([(1.98,.99,.01),(4,.98,.02),(9,1,.044),(15,.87,.081),(depth*.58,.67,.075),(depth*.79,.4,.084),(depth,.095,.043)]):
  p=ring.copy()
  p[:,[0,2]]=o[[0,2]]+(ring[:,[0,2]]-o[[0,2]])*rng.uniform(s-jitter,s+jitter,size=(len(ring),1))
  p[:,1]-=drop*rng.uniform(.88,1.12,size=len(p))
  for j in range(len(p)):
   q=[prev[j-1],prev[j],p[j],p[j-1]]
   b=rng.uniform(.29,.92)
   base.face(q[:3],stone,b)
   base.face([q[2],q[3],q[0]],stone,b*.89)
  prev=p
 for a,b in zip(prev,np.roll(prev,1,axis=0)):base.face([a,b,o-Y*(depth+6)],stone)
 # Clustered hanging basalt spurs.
 for j in range(len(ring)):
  u=ring[j]*.87+o*.13
  r=rng.uniform(1.24,2.52);h=rng.uniform(.34,.79)*depth
  g=medium if j%3 else base
  g.lathe(u,[(-h,.13),(-h*.63,r*.73),(-6,r),(-2,r*.78)],stone,6,rng.uniform(.23,.74))
 # A weathered terrace and connecting service walkway on the outside of the route.
 for a,b in zip(edge,edge[1:]):
  if a[2]<lo+2 or b[2]>hi-2:continue
  t=(a+b)*.5;L=b[2]-a[2]
  medium.box(t+X*side*4.6+Y*.21,7.5,.48,L+.02,cap)
def beacon(p,h):
 p=np.array(p)
 base.lathe(p,[(-1,4.4),(.85,4.4),(1.15,3.96),(h*.71,2.16),(h*.83,2.03)],plaster,12)
 for t in [.14,.42,.72]:
  r=4.02-t*2.32
  base.lathe(p,[(h*t,r+.15),(h*t+.32,r+.21)],copper,12)
 for j in range(4):
  a=pi*j/2
  axis=X*sin(a)-Z*cos(a)
  for l in range(3):
   t=.23+l*.196
   q=p+Y*(h*t)+axis*(3.93-t*2.38)
   medium.box(q,.86,1.53,.86,iron)
   medium.box(q+axis*.45,.5,1.12,.5,window)
 o=p+Y*(h*.835)
 base.lathe(o,[(-1.6,2),(-.55,4.1),(-.23,4.1),(0,3.95)],iron,16)
 base.lathe(o,[(-.24,4.13),(-.07,4.13)],ice,16)
 base.lathe(o,[(0,2.8),(.75,2.8),(.98,2.67)],trim,12)
 base.lathe(o,[(.93,2.51),(4.61,2.51)],signal,16)
 for j in range(12):
  a=j*pi/6;n=Z*cos(a)+X*sin(a)
  base.bar(o+n*2.54+Y*.88,o+n*2.54+Y*4.92,.123,iron)
  medium.bar(o+n*3.9,o+n*3.9+Y*1.39,.081,rail)
 medium.lathe(o,[(1.24,3.93),(1.39,3.93)],trim,12,ends=False)
 base.lathe(o,[(4.56,3.43),(4.9,3.43),(5.15,2.76),(7.71,.52),(8.1,.3)],copper,12)
 base.bar(o+Y*7.7,o+Y*12.1,.115,iron)
 base.lathe(o,[(11.8,.2),(12.52,.23)],warm,8)
def lodge(x,y,z,w,d,floors,cream=False):
 p=np.array([x,y,z]);h=floors*3.53+1.1
 # Stepped pilasters, inset windows and raised ridge roofs.
 base.box(p+Y*(h/2-.89),w,h+1.8,d,plaster if cream else brick,rng.uniform(.24,.75))
 base.box(p+Y*.24,w+.6,.87,d+.53,iron)
 for j in range(floors):
  level=p+Y*(j*3.53+2.56)
  base.box(level,w+.046,2.36,d+.046,window,rng.random()*.84+.11)
  base.box(level+Y*1.41,w+.49,.29,d+.49,trim)
 for side in [-1,1]:
  for j in np.linspace(-w/2+.32,w/2-.32,int(w/2.4)+1):
   base.box(p+[j,h*.5,side*d*.5],.35,h,.58,iron)
  for j in np.linspace(-d/2+.32,d/2-.32,int(d/2.6)+1):
   base.box(p+[side*w*.5,h*.5,j],.58,h,.35,iron)
  for j in range(floors):
   q=p+[side*(w*.5+.47),j*3.53+1.28,0]
   medium.box(q,1.03,.18,d+.61,rail)
   medium.box(q+X*side*.44+Y, .083,.13,d+.56,trim)
   for u in np.linspace(-d/2,d/2,int(d/1.4)+1):fine.box(q+[side*.44,.51,u],.09,1.05,.09,rail)
 y0=p+Y*h;r=min(w,d)*.42
 base.box(y0,w+1.47,.5,d+1.47,iron)
 for side in (-1,1):
  a=y0+[side*(w*.5+.93),.21,0];b=y0+Y*r
  base.face([a-Z*(d*.5+.91),a+Z*(d*.5+.91),b+Z*(d*.5+.45),b-Z*(d*.5+.45)],tile)
  base.bar(a-Z*(d*.5+.94),a+Z*(d*.5+.94),.14,copper)
  for t in np.linspace(-d/2,d/2,int(d*.6)+1):fine.bar(a+Z*t,b+Z*t,.065,trim)
  q=y0+Z*side*(d*.5+.03)
  base.face([q-X*(w*.5+.45),q+X*(w*.5+.45),q+Y*r],wood)
  base.box(q+[0,r*.4,0],w*.3,r*.45,.15,window,.61)
 base.bar(y0+Y*r-Z*(d*.5+.86),y0+Y*r+Z*(d*.5+.86),.17,trim)
 medium.box(y0+[w*.25,r*.55,d*.26],1.3,r+1.9,1.21,brick)
 medium.box(y0+[w*.25,r+1.48,d*.26],1.57,.29,1.45,iron)
def pineTree(p,h):
 g=medium
 g.bar(p-Y*.21,p+Y*h*.62,.18,wood)
 for i in range(3):
  z=h*(.17+.195*i);w=h*(.267-.046*i)
  g.lathe(p,[(z,w*.71),(z+.27,w),(z+h*.42,.064)],pine,7,.23+i*.21)
  fine.lathe(p,[(z+.41,w*.97),(z+h*.42+.11,.057)],snow,7,.19+i*.11)
def wharf(side,z):
 # Local harbour benches, slatted crates, canopy, hanging signal lamps and bunting.
 x=C+side*23;y=top(side,z)
 p=np.array([x+side*11.7,y,z])
 for j in [-1,1]:
  q=p+Z*j*3.6
  base.bar(q-Y*.54,q+Y*5.1,.18,iron)
  base.bar(q+Y*3.9,q+Y*4.7-X*side*1.7,.11,copper)
  medium.bar(q+Y*4.61-X*side*1.58,q+Y*3.81-X*side*1.58,.052,rail)
  medium.lathe(q-X*side*1.58,[(3.21,.18),(3.29,.38),(3.85,.38),(3.94,.1)],warm,8)
 base.box(p+Y*4.91,4.3,.43,8.68,tile)
 base.box(p+Y*4.71-X*side*2.13,.18,.17,8.65,warm)
 base.box(p+Y*.53,4.24,.77,8.31,cap)
 for j in [-1,1]:
  seat=p+Z*j*1.71+Y*.94-X*side*.43
  for k in [-1,1]:medium.box(seat+Z*k*.89+Y*.25,.55,.49,.16,iron)
  for k in range(4):medium.box(seat+Y*.52+X*(k-1.5)*.18,.16,.12,2.41,wood)
  for k in [-1,1]:medium.box(seat+Z*k*.89+Y*.94+X*side*.29,.091,.84,.14,rail)
  for k in range(2):fine.box(seat+X*side*.29+Y*(1.04+k*.21),.093,.19,2.3,wood)
 for j in range(4):
  q=p+Z*(5.38+j*.86)+Y*.91
  medium.box(q,.98,1.19,.8,wood,.11+.18*j)
  for k in (-1,1):
   fine.box(q+Z*k*.27,1,1.21,.08,iron)
   fine.box(q+Y*k*.46,1.04,.1,.81,trim)
 for j in range(2):
  q=p+X*side*.96+Z*(5.21+j*6.5)
  medium.bar(q-Y*.61,q+Y*4.82,.082,trim)
  medium.lathe(q,[(4.74,.17),(5.07,.17)],ice,6)
 for j in range(10):
  q=p+X*side*.96+Z*(5.21+.65*(j+.5))+Y*(4.58-.48*sin((j+.5)*pi/10))
  medium.face([q-Z*.24,q+Z*.24,q+X*.16-Y*.65],flag,.12+.34*(j%3))
 for j in range(10):
  def anchor(k):return p+X*side*.96+Z*(5.21+.65*k)+Y*(4.58-.48*sin(k*pi/10))
  medium.bar(anchor(j),anchor(j+1),.038,iron,4)
def satellite(x,y,z,r,h):
 p=np.array([x,y,z])
 base.lathe(p,[(-h,.31),(-h*.67,r*.43),(-h*.32,r*.82),(-6,r),(-.91,r*.92)],stone,11)
 base.lathe(p,[(-2,r*.94),(-.73,r*.96),(0,r*.94)],cap,11)
 base.lathe(p,[(-1.01,r*.978),(-.75,r*.978)],ice,11,ends=False)
 for a in range(12):
  q=p+r*.76*(X*cos(a*pi/6)+Z*sin(a*pi/6))
  medium.lathe(q,[(-h*rng.uniform(.36,.64),.09),(-7,r*.21),(-1.2,r*.16)],stone,7,.39)
 return p
island(-1,3050.25,3129.75,61)
island(1,3050.25,3080.25,34)
island(1,3097.75,3127.25,42)
for side,zs in [(-1,[3058,3079,3107]),(1,[3061,3108])]:
 for z in zs:wharf(side,z)
lodge(486,130.79,3063,12,14,3,True)
lodge(485,130.79,3081,13,15,2)
beacon([486,130.79,3101],29)
lodge(486,130.79,3118,12,11,4,True)
lodge(573.8,top(1,3064),3064,12,14,2)
beacon([573,top(1,3111),3111],26)
for side,zs in [(-1,[3054,3069,3074,3093,3102,3118,3124]),(1,[3055,3073,3101,3118])]:
 for z in zs:
  pineTree(np.array([C+side*37.1,top(side,z),z]),rng.uniform(4,7.7))
# Outboard islets frame the long view without occupying the landing channel.
for side,x,z,h in [(-1,448,3117,48),(1,610,3178,41)]:
 p=satellite(x,129,z,18,56)
 lodge(x-7*side,129,z-6,9,10,4)
 beacon(p+X*side*4+Z*4,h)
 for j in range(6):pineTree(p+X*side*(11-j*4)+Z*10,rng.uniform(5.5,10))
# Amber and blue approach lights mounted on the lower edge, clear of the side lanes.
for side,zs in [(-1,range(3054,3128,6)),(1,[3054,3060,3066,3072,3078,3101,3107,3113,3119,3125])]:
 for z in zs:
  q=np.array([C+side*33.3,top(side,z),z])
  base.bar(q-Y*.4,q+Y*2.72,.112,iron)
  base.lathe(q,[(2.4,.22),(2.68,.22),(2.81,.13)],warm if side<0 else ice,6)
  medium.lathe(q,[(.32,.26),(.62,.26),(.85,.13)],rail,6)
out=io.BytesIO()
for i,g in enumerate((base,medium,fine)):g.encode(i,out)
target=Path(sys.argv[1] if len(sys.argv)>1 else 'R161Cliffs.bytes')
target.write_bytes(out.getvalue())
print(len(out.getvalue()),hashlib.sha256(out.getvalue()).hexdigest())
