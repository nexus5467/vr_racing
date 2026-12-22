"""R12 driving frame. Dimensions in mm, +Z forward, +Y up. Closed lofts and swept sections."""
import math,numpy as np,struct,json
from math import pi,sin,cos
from pathlib import Path
X,Y,Z=np.eye(3); O=X*0
# Coating slots used by R12CabinFinish.
Hide,Rim,Accent,Metal,Edge,Black,Trim,Stitch,Carbon,Lamp,Red,Blue,Wood,Boot,White,Dot,Mesh,Glass,Gold,Velvet=range(20)
labels="Leather Grip Dyer Titanium Satin Shadow Insert Thread Composite Backlight Vermilion Azure Walnut Bellows Porcelain Nappa Speaker Lens Bronze Suede".split()
def norm(q):return q/np.maximum(1e-10,np.linalg.norm(q,axis=-1,keepdims=True))
def ax(a=X,b=Y,c=Z):return np.stack([a,b,c],axis=1)
I=ax()
def rx(a):return ax(X,Y*cos(a)+Z*sin(a),Z*cos(a)-Y*sin(a))
def ry(a):return ax(X*cos(a)-Z*sin(a),Y,X*sin(a)+Z*cos(a))
def rz(a):return ax(X*cos(a)+Y*sin(a),Y*cos(a)-X*sin(a),Z)
def frame(w,hint=Y):
 w=norm(w);hint=Z if abs(np.dot(w,hint))>.96 else hint
 a=norm(np.cross(hint,w));return ax(a,np.cross(w,a),w)
def ring2(w,h,r,n=3):
 r=min(max(r,.03),min(w,h)*.499)
 t=np.concatenate([np.linspace(i*pi/2,(i+1)*pi/2,n+1) for i in range(4)])
 dirs=np.c_[np.cos(t),np.sin(t)]
 centers=np.repeat([[1,1],[-1,1],[-1,-1],[1,-1]],n+1,axis=0)*[w*.5-r,h*.5-r]
 return centers+dirs*r
def circle(r,n):
 t=np.arange(n)*(2*pi/n)
 return np.c_[np.cos(t),np.sin(t)]*r
def curve(ctrl,count=13):
 p=np.array(ctrl,float);s=np.linspace(0,1,count)[:,None,None];a=p[None,:,:]
 for _ in range(len(p)-1):a=a[:,:-1]*(1-s)+a[:,1:]*s
 return a[:,0]
class Batch:
 def __init__(self):
  self.v=[];self.f=[];self.mt=[];self.n=0
 def save(self,p,f,m):
  self.v.append(p);self.f.append(f+self.n);self.mt.append(np.full(len(p),m,dtype=np.int32));self.n+=len(p)
 def finish(self):
  if not self.v:return None
  v=np.vstack(self.v);f=np.vstack(self.f);m=np.concatenate(self.mt)
  a,b,c=v[f].transpose(1,0,2)
  face=np.cross(b-a,c-a)
  assert np.isfinite(v).all() and np.min(np.linalg.norm(face,axis=1))>1e-7
  ns=np.zeros_like(v)
  for j in range(3):np.add.at(ns,f[:,j],face)
  ns=norm(ns)
  assert np.linalg.norm(ns,axis=1).min()>.99 and len(v)<65535 and abs(v).max()<3260
  return v,f,ns,m
class Tool:
 def __init__(self,b=None,t=O,R=I):
  self.b=b or Batch();self.t=np.array(t);self.R=R
 def at(self,t=O,R=I):return Tool(self.b,self.t+self.R@t,self.R@R)
 def mounted(self,a):
  m=np.array(a);return self.at(m[:,3],m[:,:3])
 def loft(self,rings,m,loop=False):
  v=np.array(rings);h,n,_=v.shape
  rows=np.arange(n*h).reshape(h,n)
  a=rows if loop else rows[:-1];b=np.roll(a,-1,1);d=(a+n)%(n*h);c=(b+n)%(n*h)
  f=np.vstack([np.stack([a,b,c],axis=-1).reshape(-1,3),np.stack([a,c,d],axis=-1).reshape(-1,3)])
  if not loop:
   j=np.arange(n);v=np.vstack([v.reshape(-1,3),v[0].mean(0),v[-1].mean(0)])
   base=np.stack([j,(j+1)%n,j*0+n*h],1)
   top=base+(h-1)*n;top[:,2]=n*h+1
   f=np.vstack([f,base[:,::-1],top])
  v=v.reshape(-1,3)@self.R.T+self.t
  self.b.save(v,f if np.linalg.det(self.R)>0 else f[:,::-1],m)
 def slab(self,c,w,h,d,m,r=3,b=1,n=2,sweep=0):
  # Reference point is the centre of the exposed face. The rear edge stays inside the support.
  b=min(r*.83,b,d*.39,min(w,h)*.18);p=ring2(w,h,r,n);q=ring2(w-2*b,h-2*b,r-b,n)
  t=np.stack([q,p,p,p*.98]);z=np.tile(np.array([0,b,d-.5*b,d])[:,None],(1,len(p)))
  z+=sweep*(t[:,:,0]/(.5*w))**2
  self.loft(np.concatenate([t,z[:,:,None]],axis=2)+np.asarray(c),m)
 def turn(self,c,profile,m,n=20,loop=False):
  p=circle(1,n);self.loft([np.c_[p*r,np.full(n,z)]+c for r,z in profile],m,loop)
 def button(self,c,r,d,m,n=18):
  b=min(r*.2,d*.22,1.5);self.turn(c,[(r-b,0),(r,b),(r,d)],m,n)
 def rim(self,c,w,h,r,d,t,m,n=3):
  t=min(t,r*.85,w*.24,h*.24)
  p=ring2(w,h,r,n);q=ring2(w-t*2,h-t*2,r-t,n)
  self.loft([np.c_[v,np.full(len(v),z)]+c for v,z in [(.34*p+.66*q,0),(.85*p+.15*q,0),(p,d*.28),(p,d),(q,d),(q,d*.21)]],m,True)
 def washer(self,c,r,d,t,m,n=24):
  b=min(t*.32,d*.42)
  self.turn(c,[(r-t+b,0),(r-b,0),(r,b),(r,d),(r-t,d),(r-t,b)],m,n,True)
 def bar(self,a,b,r,m,n=8):
  v=np.subtract(b,a);self.at(a,frame(v)).button(O,r,np.linalg.norm(v),m,n)
 def sweep(self,pts,r,m,n=8,hint=Y,flat=1):
  pts=np.array(pts,float)
  ds=norm(np.gradient(pts,axis=0));u=norm(np.cross(hint,ds))
  if np.linalg.norm(u,axis=1).min()<.9:u=norm(np.cross(X,ds))
  uv=circle(1,n);a=np.stack((u,np.cross(ds,u)*flat),axis=2)
  out=pts[:,None,:]+(uv@a.transpose(0,2,1))*np.asarray(r).reshape(-1,1,1)
  self.loft(out,m)
 def seam(self,pts,r=.77):
  # A single thin cord. The stitch breaks are filtered in the material.
  self.sweep(pts,r,Stitch,5)
def bolt(g,p,r=3):
 t=g.at(p);t.button(O,r,2,Metal,8);t.button(-Z*.33,r*.55,1,Black,6)
def key(g,x,y,z,w=21,h=14,color=White,face=Rim,k=0):
 p=g.at((x,y,z));p.slab(O,w,h,7,face,min(h*.24,3),.95)
 if k%4==0:p.slab(-Z*.3,w*.35,1,1,color,.4,.1,1)
 elif k%4==1:p.washer(-Z*.32,h*.205,.71,.88,color,12)
 elif k%4==2:
  for a in [-1,1]:p.at((a*1.8,0,-.32),rz(-a*.63)).slab(O,5,1,.72,color,.3,.1,1)
 else:
  for d in [0,pi/2]:p.at(-Z*.31,rz(d)).slab(O,h*.42,1,.7,color,.3,.08,1)
def knob(g,p,r,mt=Metal,mark=Lamp):
 t=g.at(p)
 t.button(Z*5,r*1.28,10,Black,22);t.washer(Z*4,r*1.18,4,r*.12,mt,24)
 t.turn(O,[(r*.85,-4),(r*.99,-3),(r,4),(r*.87,7)],Edge,24)
 t.button(-Z*5,r*.84,4,Rim,24)
 t.at((0,r*.67,-5.4)).slab(O,1.45,r*.39,1,mark,.5,.15,1)
def slats(g,p,w,h,round_=False,mt=Metal,tone=Edge):
 t=g.at(p);r=h*.49 if round_ else min(h*.27,9)
 t.slab(-Z*.6,w,h,14,Black,r,1,4)
 t.rim(-Z*7,w+3,h+3,r+1,10,min(3,h*.103),mt,5 if round_ else 3)
 if round_:
  t.washer(-Z*6,h*.423,7,2.8,Edge,28)
  for i in range(9):
   s=t.at(O,rz(i*2*pi/9));s.at((0,h*.257,-4.1),rz(.28)).slab(O,2.4,h*.307,6,tone,.95,.45,1)
  t.button(-Z*7.5,h*.132,9,Metal,16);t.button(-Z*8,h*.087,1,Black,14)
 else:
  count=max(2,int(h/10))
  for a in range(count):
   t.at((0,(a-(count-1)*.5)*(h-10)/count,-5),rx(.18)).slab(O,w-10,2.3,5,tone,1,.4,1)
  t.slab((0,0,-8),min(32,w*.28),6,8,Metal,2,.7)
  t.slab((0,0,-8.6),min(21,w*.18),1.65,1,Black,.64,.24,1)
