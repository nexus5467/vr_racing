"""R14.22 night harbour. Distances in metres in the local R08Passage frame."""
from pathlib import Path
from math import pi,sin,cos
import numpy as np,struct,io,hashlib,sys
C=529.53394
rng=np.random.default_rng(161832)
X,Y,Z=np.eye(3)
stone,cap,iron,plaster,tile,trim,wood,window,warm,ice,signal,pine,copper,glass,flag,sea,rail,brick,snow=range(19)
tag=0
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
  self.v.append(np.c_[p,ns,np.broadcast_to(k+b+32*tag,(len(p),))])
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
 # Distinct lobed branches and a windswept central leader.
 g=medium
 g.bar(p-Y*.35,p+Y*h*.73,.129,wood)
 for j in range(4):
  centre=p+Y*(.14+.175*j)*h+X*h*(.013*j)
  phase=p[2]*1.129+j*.76
  t=np.arange(8)*(2*pi/8)+phase
  rim=np.c_[np.cos(t),0*t,np.sin(t)]
  r=h*(.25-.037*j)
  a=rim*r*(.84+.18*np.cos(t[:,None]*4+phase))
  b=centre+a+np.sin(t[:,None]*3+phase)*h*.019*Y
  mid=centre+.52*a+Y*.123*h
  peak=centre+X*.12+rim*.039+Y*.382*h
  g.sides([centre+rim*.08+Y*.009*h,b,mid,peak],pine,.08+.18*j)
  if j>1:fine.sides([mid+rim*.028,peak+Y*.075],snow,.13+j*.13)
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
 if side<0:
  # The western boarding stops use a copper butterfly canopy.
  base.box(p+Y*4.87,.81,.46,8.76,iron)
  for d in [-1,1]:
   v=X*d*2.36+Y*.58
   edge=p+Y*4.77+v
   A=v/np.linalg.norm(v)
   base.box(p+Y*4.77+v*.5,2.5,.27,9.1,copper,.72,(A,np.cross(A,Z),Z))
   base.box(edge,.21,.35,9.16,rail)
   medium.box(edge-Y*.11,.224,.084,9.09,warm,.23)
   for n in (-1,1):
    base.bar(p+Z*n*3.6+Y*3.92,edge+Z*n*3.60,.126,trim)
 else:
  base.box(p+Y*4.91,4.3,.43,8.68,tile)
  base.box(p+Y*4.71-X*side*2.13,.18,.17,8.65,warm)
  for n in range(8):
   q=p+Z*(n-3.5)*1.085-X*2.25+Y*4.99
   medium.box(q,.37,.55,1.071,wood if n%2 else sea)
  medium.box(p+X*1.78+Y*2.62,.18,3.44,7.63,glass)
  for n in [-1,0,1]:medium.box(p+X*1.77+Y*2.78+Z*3.78*n,.23,4.11,.24,iron)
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
  medium.face([q-Z*.24,q+Z*.24,q+X*.16-Y*.65],flag,np.array([.12,.12,.82]))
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
# R14.22, three batches with packed motion channels. All measurements in metres.
cabinRed,cabinBlue,brass,lens,obsidian,rope,signalRed=range(19,26)
def hoop(p,u,v,r,n=12):
 return [p+r*(u*cos(i*2*pi/n)+v*sin(i*2*pi/n)) for i in range(n)]
def drum(g,p,u,v,w,r,d,k,n=12):
 rings=[hoop(p+w*t,u,v,r,n) for t in [-d*.5,d*.5]]
 g.sides(rings,k);g.face(rings[0],k);g.face(rings[1],k)
def section(x,z,b,N=4):
 a=[]
 for i,(sx,sz) in enumerate([(1,1),(-1,1),(-1,-1),(1,-1)]):
  for t in np.linspace(i*pi*.5,(i+1)*pi*.5,N):
   a.append([(x-b)*sx+b*cos(t),0,(z-b)*sz+b*sin(t)])
 return np.array(a)
def sailroof(g,p,w,d,h,k,axis=X,other=Z,arch=False):
 # A folded standing-seam roof with a continuous fascia.
 y=lambda t:h*(1-t*t if arch else 1-.92*abs(t)**1.72)
 pts=[p+axis*(w*t*.5)+Y*y(t) for t in np.linspace(-1,1,13)]
 for s in [-1,1]:
  band=np.array(pts)+other*s*d*.5
  g.sides([band,band-Y*.28],trim)
  for i in [0,-1]:g.bar(pts[i]-.5*d*other,pts[i]+.5*d*other,.11,iron)
 g.sides([np.array(pts)-other*d*.5,np.array(pts)+other*d*.5],k)
 for t in np.linspace(-.49,.49,7):
  for a,b in zip(pts,pts[1:]):fine.bar(a+t*other*d,b+t*other*d,.054,trim,4)
def arcade(x,z,y,w,d,tiers):
 p=np.array([x,y,z])
 base.box(p+Y*.46,w+.46,2.1,d+.46,cap)
 for j in range(tiers):
  o=p+Y*(1.27+j*3.65)
  base.box(o+Y*1.8,w,3.68,d,window,.22+.21*j)
  base.box(o+Y*.27,w+.48,.73,d+.48,plaster)
  for side in [-1,1]:
   g=o+Z*side*(d*.5+.09)
   for u in np.linspace(-w*.5,w*.5,6):base.box(g+X*u+Y*1.83,.23,3.66,.35,iron)
   g=o+X*side*(w*.5+.09)
   ds=np.linspace(-d*.5,d*.5,5)
   for u in ds:base.box(g+Z*u+Y*1.83,.52,3.66,.36,plaster)
   for u in (ds[:-1]+ds[1:])*.5:
    centre=g+Z*u+Y*2.19+X*side*.25
    r=d/8
    for n in range(8):
     a=pi*n/8;b=pi*(n+1)/8
     medium.bar(centre+Z*r*cos(a)+Y*1.18*sin(a),centre+Z*r*cos(b)+Y*1.18*sin(b),.125,trim,5)
    if j==0:
     medium.box(centre-Y*1.23,.44,1.88,.99,wood)
     fine.box(centre-Y*.95+X*side*.23,.051,.92,.72,window)
    else:
     fine.box(centre-Y*1.51,.44,.47,1.62,brick)
     for k in range(3):fine.lathe(centre-Y*1.36+Z*(k-1)*.47,[(0,.18),(.29,.27),(.54,.15)],pine,7)
 q=p+Y*(1.26+tiers*3.65)
 base.box(q,w+.75,.38,d+.75,trim)
 sailroof(base,q+Y*.24,w+1.4,d+1.03,2.8,tile)
 for sign in [-1,1]:
  edge=q+Z*sign*(d*.5)
  for t in np.linspace(-.89,.89,9):
   h=2.55*(1-abs(t)**1.72)
   medium.box(edge+X*t*w*.5+Y*(h*.5+.1),w/9.7,h+.27,.16,wood)
def station(x,y,s):
 # Concrete passenger tower, sheltered boarding platform, open rail bays.
 z=3070.7;p=np.array([x,y,z]);w=10.6;d=12.4
 h=152.62-y
 rear=p-X*s*3.8
 base.box(p+Y*(h*.5-.6),w-1.05,h+1.2,d-.67,brick if s==1 else plaster)
 for j in range(4):
  t=p+Y*(h-(j+1)*4.21+.22)
  base.box(t,w-.85,2.56,d-.48,window,.15+.19*j)
  base.box(t-Y*1.51,w-.51,.27,d-.09,iron)
 for i in [-1,1]:
  for v in [-1,0,1]:
   base.box(p+X*(w*.5-.46)*i+Z*v*(d*.5-.5)+Y*(h*.5),.68,h,.66,iron)
  for t in [-2.91,2.91]:
   medium.box(p+X*(w*.5-.38)*i+Z*t+Y*(h*.5),.22,h,.19,trim)
  for t in range(-3,4):
   medium.box(p+X*1.21*t+Z*(d*.5-.26)*i+Y*h*.5,.17,h,.22,wood)
  # Splayed terminal awning braces remain outboard of the car envelope.
  foot=p+Z*5.56*i+Y*h
  base.bar(foot+X*2.2,foot+X*5.14+Y*8.1,.31,iron,8)
  base.bar(foot-X*2.2,foot-X*5.14+Y*8.1,.31,iron,8)
  base.bar(foot,foot+Y*7.81,.4,plaster,8)
  base.box(foot+Y*3.51,8.41,5.94,.22,glass)
  for j in [-1,0,1]:
   medium.bar(foot+X*4*j+Y*6.63,foot+X*4*j+Y*8.03,.105,iron)
   medium.box(foot+X*4*j+Y*6.51,.48,.41,.49,warm)
 deck=np.array([x,152.62,z])
 base.box(deck-Y*.47,w+1.1,.94,d+1.2,iron)
 base.box(deck-Y*.24,w+1.18,.16,d+1.29,ice if s==1 else warm)
 base.box(deck-X*s*3.6+Y*3,2,6,d-.6,iron)
 base.box(deck-X*s*3.6+Y*6.77,1.42,1.75,11.65,wood)
 base.box(deck+Y*7.78,12.22,.44,12.91,iron)
 sailroof(base,deck+Y*8,13.84,12.65,2.76 if s==1 else 1.76,copper if s==1 else sea,Z,X,True)
 base.box(deck+Y*7.52+X*s*5.93,.19,.21,12.99,warm if s==1 else ice)
 for ds in [-2.4,2.4]:
  v=deck+Y*6.17+Z*ds-X*s*2.96
  medium.bar(v,v+Y*2.02,.227,iron)
  base.bar(v-X*s*.6,v+X*s*3.13,.132,rope)
  medium.box(v+Y*.79,3.84,.36,.62,iron)
 for t in [-1,1]:
  for u in range(6):
   q=deck+X*(-4.35+u*1.71)+Z*t*6.11
   medium.bar(q,q+Y*1.21,.092,rail)
  base.bar(deck-X*5.31+Z*t*6.11+Y*1.14,deck+X*5.31+Z*t*6.11+Y*1.14,.088,trim)
 for t in range(3):
  sign=deck+Z*(t-1)*5.68
  base.bar(sign+Y*.1,sign+Y*7.75,.17,iron)
  medium.box(sign+Y*6.86,.56,.26,.69,signalRed if t==1 else warm)
def gondola(idx,x,z):
 # Cabinet, roof ventilation and wheel suspension move as one assembly.
 global tag
 tag=idx
 o=np.array([x,154.4,z]);body=cabinRed if idx==1 else cabinBlue
 def bodypart(profile,k):
  seq=[o+section(u,v,b,3)+Y*h for (h,u,v,b) in profile]
  base.sides(seq,k)
  base.face(seq[0][::-1],k);base.face(seq[-1],k)
 bodypart([(-1.68,1.79,1.24,.31),(-1.47,2.09,1.41,.43),(-.73,2.2,1.49,.42)],body)
 bodypart([(-.73,2.13,1.42,.39),(1.15,2.16,1.45,.43)],glass)
 bodypart([(1.15,2.23,1.51,.46),(1.45,2.16,1.46,.5),(1.63,1.78,1.22,.52)],body)
 for side in [-1,1]:
  base.box(o+X*side*2.13+Y*.21,.115,1.98,.123,iron)
  base.box(o+Z*side*1.44+Y*.21,.12,2,.12,iron)
  for dx in [-1,1]:
   base.box(o+X*dx*1.73+Z*side*1.405+Y*.19,.13,1.99,.122,iron)
   medium.box(o+X*dx*1.12+Z*side*1.445+Y*.19,.076,1.99,.095,trim)
   medium.box(o+X*dx*2.023+Y*(-1.08)+Z*side*.78,.21,.23,.28,warm)
   medium.box(o+X*dx*.74-Z*side*.83-Y*.38,.93,.62,.36,wood)
   base.bar(o+Y*1.47+X*dx*1.59+Z*side*.66,o+Y*2.56+Z*.175*side,.11,iron)
  base.box(o+Z*side*1.495-Y*.83,3.61,.14,.06,warm if idx==1 else ice)
  base.box(o+Z*side*1.488+Y*1.19,3.59,.099,.06,trim)
  base.bar(o+Y*2.45+Z*side*.174,o+Y*4.30+Z*side*.174,.105,rail)
  base.box(o+Y*4.22+Z*side*.174,1.22,.16,.14,iron)
  for t in [-1,1]:
   drum(fine,o+Y*4.51+X*t*.51+Z*side*.16,X,Y,Z,.206,.14,rail,10)
 base.box(o+Y*4.46,1.42,.303,.45,iron)
 base.box(o+Y*1.76,1.08,.31,1.17,rail)
 for t in range(5):fine.box(o+Y*1.94+Z*(t-2)*.185,1.01,.065,.089,trim)
 tag=0
def tramway():
 station(486,130.79,1);station(573,top(1,3070.7),-1)
 for i,z in enumerate((3068.3,3073.1)):
  points=[np.array([487+85*t,158.8-11.2*a*(1-a),z]) for t in np.r_[0,np.linspace(.09,.91,33),1] for a in [np.clip((t-.09)/.82,0,1)]]
  for a,b in zip(points,points[1:]):base.bar(a,b,.095,rope,4)
  gondola(i+1,487 if i==0 else 572,z)
def hoist(x,z):
 global tag
 y=127.4
 o=np.array([x,y,z])
 # Two-level dock, with an open sky-truss over both loading bays.
 base.box(o-Y*1.6,12.4,3.1,24.48,cap)
 base.box(o-Y*.21,12.76,.35,24.66,iron)
 for side in [-1,1]:
  for dz in [-1,1]:
   pin=o+X*side*4.04+Z*dz*11.2
   base.box(pin+Y*.55,2.16,1.23,2.11,iron)
   base.box(pin+Y*1.12,1.95,.25,1.98,warm)
   a=pin+X*side*.11+Y*.54;b=pin-X*side*1.38+Y*19.9
   # Open double chord. Every diagonal now ends on an upright.
   for dz0 in (-.63,.63):base.bar(a+Z*dz0,b+Z*dz0,.26,copper,6)
   for c0 in (a+Y*.58,b):
    base.box(c0,.74,.56,1.94,iron)
   for n in range(9):
    c1=a+(b-a)*n/9;c2=a+(b-a)*(n+1)/9
    base.bar(c1+Z*(-1)**n*.63,c2-Z*(-1)**n*.63,.137,trim,4)
   base.bar(b,b-X*side*3+Y*1,.44,copper)
   medium.box(a+Y*.51+X*side*.77,.28,.63,.6,warm)
  q=o+X*side*2.69+Y*20.08
  base.box(q+Y*.21,1.02,.62,25.3,copper)
  base.box(q+Y*2.3,.71,.55,25.3,iron)
  base.box(q+Y*2.56,.37,.29,25.23,warm)
  for j in range(12):
   a=q+Z*(-12.2+j*2.04)
   base.bar(a+Y*(2.24 if j%2 else .22),a+Z*2.04+Y*(.22 if j%2 else 2.24),.19,trim,4)
   medium.bar(a+Y*.22,a+Y*2.41,.112,iron)
  for j in [-1,1]:
   base.box(q+Y*1.22+Z*j*12.4,1.02,2.62,.35,iron)
   base.lathe(q+Y*2.42+Z*j*12.4,[(0,.27),(.61,.28)],signalRed,6)
 for j in range(6):
  base.box(o+Z*(-11.35+j*4.5)+Y*22.17,5.86,.46,.5,rail)
 # Fixed operator's glass cabin facing the road, with an access ladder.
 q=o-X*4.31+Y*18.8-Z*8.64
 base.box(q,3.52,2.8,3.4,window)
 for h,k in [(-1.49,iron),(1.48,copper)]:
  base.box(q+Y*h,3.9,.53,4.0,k)
 for j in [-1,1]:
  base.box(q-X*1.7+Z*1.59*j,.191,2.8,.22,iron)
  medium.bar(o-X*4.92+Z*(-8.79+.42*j),q-X*.61+Z*.42*j,.072,trim)
 for k in range(28):
  fine.bar(o-X*4.92+Y*(.29+.6*k)+Z*(-9.21+.15*k/28),o-X*4.92+Y*(.29+.6*k)+Z*(-8.37+.15*k/28),.059,rail)
 for j in [-1,1]:
  pad=o+Z*j*8
  base.box(pad+Y*.24,4.35,.59,4.47,wood)
  medium.box(pad+Y*.52,4.5,.17,4.6,trim)
  for l in [-1,1]:
   medium.box(pad+X*l*2.05+Y*.63,.16,.09,4.4,ice)
 # Gantry carriage, four hauling falls, spreader and single reusable crate.
 tag=3
 base.box(o+Y*19.49,6.21,1.03,2.47,iron)
 base.box(o+Y*19.09,5.95,.42,2.86,brass)
 for side in [-1,1]:
  medium.box(o+X*side*3.1+Y*19.49,.135,.39,1.64,ice)
  for zdir in [-1,1]:
   drum(medium,o+X*side*2.64+Y*20.05+Z*zdir*.87,Y,Z,X,.43,.39,rail,8)
 tag=4
 for side in [-1,1]:
  for t in [-1,1]:
   tie=o+X*side*1.29+Z*t*1.07
   base.bar(tie+Y*3.34,tie+Y*19.22,.079,rope,5)
 tag=5
 base.box(o+Y*2.15,3.46,2.79,3.12,sea)
 base.box(o+Y*3.61,3.76,.21,3.34,brass)
 base.box(o+Y*.69,3.54,.16,3.24,iron)
 for side in [-1,1]:
  for t in [-1,1]:
   base.box(o+X*side*1.73+Y*2.15+Z*t*1.54,.21,2.81,.23,trim)
   medium.box(o+X*side*1.747+Y*2.15+Z*t*.83,.14,2.81,.11,rail)
  for n in range(9):fine.box(o+Z*side*1.565+X*(n-4)*.345+Y*2.15,.11,2.61,.14,rail)
  medium.box(o+X*side*1.754+Y*2.19,.08,.8,.87,brass)
 tag=0
def observatory(x,z,y,r):
 # Split copper dome, equatorial slit and inclined refractor with an objective hood.
 p=np.array([x,y,z]);b=p+Y*(r*1.55)
 base.lathe(p,[(-1,r*1.11),(.62,r*1.12),(.95,r*.94),(r*.83,r*.87)],plaster,12)
 base.lathe(p,[(r*.82,r*.91),(r*1.44,r*.91)],window,14,.87)
 base.lathe(b,[(-.97,r*.93),(-.54,r*1.14),(.13,r*1.15)],trim,20)
 base.lathe(b,[(-.41,r*1.18),(-.29,r*1.18)],warm,20,ends=False)
 for j in range(14):
  a=j*pi/7
  d=X*sin(a)+Z*cos(a);q=b+d*r*.94
  base.bar(q-Y*r*.82,q,.21,iron)
  medium.bar(q+d*r*.18,q+d*r*.18+Y*1.31,.088,rail)
  fine.bar(q-Y*r*1.41,q-Y*r*.78,.32,plaster)
 medium.lathe(b,[(1.16,r*1.13),(1.3,r*1.13)],iron,20,ends=False)
 # East-facing opening and protective oculus.
 base.lathe(b,[(r*sin(a),r*cos(a)) for a in np.linspace(0,pi*.491,10)],copper,24)
 for j in range(12):
  a=j*pi/6;u=X*sin(a)+Z*cos(a)
  pts=[b+(Y*sin(t)+u*cos(t))*(r+.091) for t in np.linspace(.03,pi*.495,10)]
  for a,b1 in zip(pts,pts[1:]):medium.bar(a,b1,.095,rail)
 axis=np.array([.714,.64,-.282]);axis/=np.linalg.norm(axis)
 a=b+axis*r*.86;c=b+axis*r*1.76
 base.bar(a,c,1.48,tile,12)
 base.bar(c,c+axis*.7,1.76,trim,12)
 base.bar(c+axis*.7,c+axis*1.86,1.71,iron,12)
 up=np.cross(Z,axis);up/=np.linalg.norm(up)
 drum(base,c+axis*1.77,up,np.cross(axis,up),axis,1.58,.13,lens,20)
 def rimNode(t,r):return hoop(c+axis*t,up,np.cross(axis,up),r,20)
 base.sides([rimNode(.68,1.77),rimNode(.84,1.79),rimNode(.94,1.74)],copper)
 base.sides([rimNode(1.74,1.74),rimNode(1.93,1.78),rimNode(2,1.53),rimNode(1.68,1.48)],trim)
 medium.sides([rimNode(1.95,1.62),rimNode(2.015,1.575)],ice,.19)
 for j in range(3):
  t=-1.5-j*1.92
  medium.sides([rimNode(t,1.51),rimNode(t+.16,1.51)],rail)
 fine.bar(c+axis*.51+up*1.34,c-axis*3.21+up*1.44,.13,brass)
def shelter(x,z,y,s):
 # Covered waiting area with a flared steel frame and illuminated timetable.
 p=np.array([x,y,z])
 base.box(p+Y*.44,4.8,1.19,9.88,cap)
 for j in [-1,1]:
  q=p+Z*3.82*j
  base.bar(q,q+Y*5.21,.185,iron)
  base.bar(q+Y*2.86,q+Y*4.32+X*2.7,.144,copper)
  base.bar(q+Y*2.86,q+Y*4.32-X*2.7,.144,copper)
 sailroof(base,p+Y*4.2,5.86,10.27,1.32,tile)
 base.box(p+Y*3.89+X*2.1*s,.14,.18,9.82,warm)
 q=p-X*s*1.22+Y*2.43
 medium.box(q,.49,3.91,4.61,rail)
 medium.box(q+X*s*.26,.16,2.94,4.26,glass)
 for j in range(4):
  fine.box(q+X*.352*s+Y*(1.05-j*.62),.067,.17,3.81-j*.24,warm)
 for d in [-1,1]:
  v=p+Z*3.02*d
  medium.box(v+Y*1.38,.81,.69,1.34,wood)
  fine.box(v+Y*1.64,.91,.08,1.56,trim)
# Three original foundations and the two outboard islands.
island(-1,3050.25,3129.75,61)
island(1,3050.25,3080.25,34)
island(1,3097.75,3127.25,42)
tramway()
hoist(574.,3112.)
arcade(485,3056.62,130.79,10.6,8.2,2)
observatory(485,3091,130.79,6.47)
lodge(485,130.79,3115,12,16,3,False)
arcade(573.6,3056.48,top(1,3056),9.6,7.81,1)
for side,zs in [(-1,[3058,3098]),(1,[3058,3108])]:
 for z in zs:wharf(side,z)
shelter(495.5,3081,130.79,1)
shelter(563.8,3074,top(1,3074),-1)
for side,zs in [(-1,[3053,3074,3088,3092,3113,3122]),(1,[3053,3066,3101,3124])]:
 for ix,z in enumerate(zs):
  centre=np.array([C+side*36.86,top(side,z),z])
  pineTree(centre,rng.uniform(3.3,5.85))
  if ix%2==0:pineTree(centre+Z*1.45-X*side*.78,rng.uniform(2.15,3.16))
p=satellite(448,129,3117,18,56)
beacon(p-X*4+Z*4,48)
lodge(455,129,3111,8,8,2,True)
p=satellite(610,129,3178,18,56)
observatory(615,3181,129,7.4)
arcade(602,3174,129,7.4,9.11,3)
for x,z in [(448,3117),(610,3178)]:
 for j in range(6):pineTree(np.array([x+11-j*4,129,z+10.9]),rng.uniform(4.3,8.45))
# Two-sided mooring lights, safe outside both branch lanes.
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
