"""Night observatory and approach signs, relative to the Road_0001 arrival bay."""
from pathlib import Path
import numpy as np,sys,hashlib,struct
from math import sin,cos,pi
X,Y,Z=np.eye(3)
V=[];T=[]
def face(a,b,c,d,k):
 n=np.cross(b-a,c-a);n=n/np.linalg.norm(n)
 j=len(V)
 for p in (a,b,c,d):V.append([*p,*n,k+.25])
 T.extend([[j,j+1,j+2],[j,j+2,j+3]])
def box(x,y,z,w,h,d,k,axes=(X,Y,Z)):
 o=np.array([x,y,z]);u,v,t=np.asarray(axes)*np.array([w,h,d])[:,None]*.5
 for a,b,c in ((u,v,t),(v,t,u),(t,u,v)):
  for s in [-1,1]:
   q=o+c*s;face(q-a-b*s,q+a-b*s,q+a+b*s,q-a+b*s,k)
def beam(a,b,w,h,k):
 a,b=map(np.array,(a,b));p=(a+b)*.5;t=np.asarray(b-a,float);d=np.linalg.norm(t);t/=d
 u=np.cross(Y if abs(t[1])<.99 else Z,t);u/=np.linalg.norm(u)
 box(*p,w,h,d,k,(u,np.cross(t,u),t))
def ring(x,y,z,r,width,height,k,count=48):
 for j in range(count):
  a=j*2*pi/count;b=(j+1)*2*pi/count
  beam([x+r*cos(a),y,z+r*sin(a)],[x+r*cos(b),y,z+r*sin(b)],width,height,k)
def label(s,x,y,z,h,k,scale=1):
 # Seven segments, plus slash and P. Each segment is a single lit facet.
 patterns={'0':'abcdef','1':'bc','2':'abdeg','3':'abcdg','4':'bcfg','5':'acdfg','6':'acdefg','7':'abc','8':'abcdefg','9':'abcdfg','P':'abefg','L':'def','E':'adefg','A':'abcefg','C':'adef','S':'acdfg','U':'bcdef'}
 for i,ch in enumerate(s):
  for j,(u,v,w,l) in enumerate([(0,.46,.41,.075),(.244,.23,.075,.405),(.244,-.23,.075,.405),(0,-.46,.41,.075),(-.244,-.23,.075,.405),(-.244,.23,.075,.405),(0,0,.41,.075)]):
   if 'abcdefg'[j] not in patterns[ch]:continue
   q=np.array([x+h*scale*(u+(i-(len(s)-1)/2)*.72),y+h*v,z]);a=X*h*w*scale*.5;b=Y*h*l*.5
   face(q-a-b,q-a+b,q+a+b,q+a-b,k)
def halo(x,y,z,r,k):
 o=np.array([x,y,z])
 for j in range(28):
  a=j*2*pi/28;b=(j+1)*2*pi/28
  beam(o+r*(X*cos(a)+Y*sin(a)),o+r*(X*cos(b)+Y*sin(b)),.092,.095,k)
# Cantilevered terminal roof. Support legs and glass gallery sit behind
# the existing safety rails. Nothing solid is added to the playable deck.
for side in (-1,1):
 for z in [-10,0,10]:
  x=side*29.55
  box(x,1.9,z,2.5,8,2.3,1)
  box(x,3.4,z,2.57,.3,2.38,3)
  beam([x,4,z],[side*24.9,8.05,z],1.02,.97,0)
  beam([x,2,z],[side*18.7,7.7,z],.48,.44,5)
  beam([x,3.2,z-.56],[side*20,7.74,z-.56],.105,.105,4)
 for z in np.arange(-8,11,3):
  box(29*side,3.7,z,.27,7.8,2.88,2)
  box(28.78*side,2.04,z,.1,.086,2.88,6)
 for z in [-12,-5,2,9,16]:
  beam([side*30,7.65,z],[side*8,9.5,z],.69,.6,1)
  beam([side*27,7.45,z-.33],[side*8,9.03,z-.33],.15,.13,4)
  beam([side*8,9.5,z],[0,10.4,z],.69,.6,1)
  for x in [5.7,10,15,20]:
   box(side*x,7.31,z+.5,1.75,.26,.78,5)
   box(side*x,7.18,z+.5,1.59,.07,.69,4)
   box(side*x,8.34,z+.5,.10,1.85,.10,1)
 # Metal-edged folded roof strips leave a band of open sky down the middle.
 for j in range(6):
  a=5+j*4.45;b=a+4.5
  ya=10.4-.085*a;yb=10.4-.085*b
  beam([side*a,ya,1.5],[side*b,yb,1.5],31,.42,0 if j%2 else 1)
  beam([side*a,ya,-14.09],[side*b,yb,-14.09],.14,.21,3)
  box(side*a,ya-.3,1.5,.13,.17,31,5)
  box(side*a,ya-.36,-13.94,.12,.91,.12,4)
 for x in [4.68,5.1]:
  box(side*x,9.84,1.5,.19,.36,31.4,3 if x<5 else 0)
 for j in range(7):
  p=side*(8+j*2.42)
  box(p,5.2,21,2.30,11,1,2)
  box(p,6.2,20.33,.19,12,.28,5)
  box(p,8.1,20.36,2.35,.19,.2,4)
  for y in [2,2.4,3,6.1]:
   box(p,y,20.2,2.35,.10,.11,1)
  box(p,11.45,20.95,2.36,1.5,1.39,1)
 for j in range(10):
  x=side*(8.7+j*.91)
  box(x,6.38,19.9,.28,3.81-abs(j-5)*.43,.46,6 if j in (4,5) else 5)
# View gallery, central obsidian scoreboard and metal fanlighting.
box(0,6.6,21,15,14.7,1.4,0)
box(0,5.2,20,14.2,6.7,.6,1)
for y in (2.02,8.4):box(0,y,19.65,14.2,.096,.12,3)
for x in (-6.99,6.99):box(x,5.2,19.65,.10,6.37,.12,6)
label('P',-1.7,5.2,19.6,3.66,4)
# Rank digit is selected by the shader from a bank of overlapping segments.
for rank in range(1,5):label(str(rank),1.58,5.2,19.61-rank*.003,3.66,10+rank)
for s in (-1,1):
 for j in range(3):
  x=s*(3.66+.86*j)
  beam([x,4.1,19.47],[x+s*.57,6.3,19.47],.23,.21,3 if j==0 else 5)
box(0,11.4,20.25,15,5.27,.32,1)
halo(0,11.23,19.97,1.94,5)
for i in range(12):
 a=i*pi/6;t=X*sin(a)+Y*cos(a)
 beam(np.array([0,11.23,19.8])+t*1.47,np.array([0,11.23,19.8])+t*1.74,.092,.09,4 if i%3==0 else 5)
for t in [(-.65,.77),(1.1,.65)]:beam([0,11.23,19.74],[t[0],11.23+t[1],19.74],.127,.148,6)
# Park sign at the mouth of the hangar and illuminated coffer rings.
for x in (-3.58,3.58):box(x,8.63,-13.3,.105,3.8,.105,5)
box(0,7.1,-13.3,8.6,3.6,.57,0)
box(0,7.1,-13.61,8.25,3.32,.084,1)
label('P',0,7.1,-13.69,2.56,7)
for side in (-1,1):
 for dx in [1.64,2.48,3.32]:
  for y in [-1,1]:beam([side*dx,7.1+y*.73,-13.71],[side*(dx-.64),7.1,-13.71],.16,.175,7)
for r,y,k in [(4.86,8.47,1),(4.75,8.3,4),(3.84,8.5,0),(3.7,8.39,6)]:
 ring(0,y,0,r,.22,.21,k)
for i in (-1,1):
 for j in (-1,1):beam([i*3.37,8.53,j*3.37],[i*5.18,9.76,j*3.37],.105,.105,5)
# Thin anti-slip finish on top of the asphalt, no collider or raised platform.
box(0,.021,0,14,.014,13,8)
for r,k in [(5.71,5),(5.57,7),(4.49,5)]:
 ring(0,.037,0,r,.098,.009,k,64)
for s in (-1,1):
 for t in (-1,1):
  box(s*2.39,.048,t*2.85,.135,.012,2.32,7)
  box(s*1.75,.048,t*3.98,1.4,.012,.125,7)
 for x in [8.3,9.15,18.4,19.25]:
  box(s*x,.034,0,.112,.012,18.9,5)
 for j in range(8):
  box(s*6.37,.048,-5.26+j*1.53,.38,.015,.88,6 if j%2==0 else 4)
# Deceleration markers and optical narrowing within the existing shoulders.
for z,speed in [(-486,'120'),(-337,'100'),(-230,'80'),(-149,'60'),(-88,'40'),(-45,'20')]:
 for sign in (-1,1):
  x=sign*11.65
  box(x,2.1,z,.39,6.7,.45,1)
  box(x,5.1,z,4.43,2.66,.33,0)
  box(x,5.1,z-.2,4.23,2.43,.1,1)
  box(x,6.32,z-.25,4.29,.128,.15,6)
  label(speed,x,5.1,z-.29,1.69,4)
  for i in range(3):
   box(sign*8.25,.022,z+i*1.64,2.92,.012,.41,6)
for z in np.arange(-510,-59,11):
 for s in (-1,1):
  box(10.85*s,1.72,z,.31,.54,.4,1)
  box(10.85*s,1.86,z,.32,.14,.415,3)
for z in [-205,-161,-121,-91,-68,-53,-41,-31,-23,-16,-10]:
 for s in (-1,1):
  beam([s*2.51,.035,z-1.61],[s*.13,.035,z+.2],.31,.012,7)
for z in np.arange(-79,-8,3):
 for s in [-1,1]:
  box(2.68*s,.026,z,.147,.013,1.81,3)
v=np.array(V,dtype='<f4');t=np.array(T,dtype='<i4')
assert len(v)<65535 and t.max()<len(v) and np.isfinite(v).all()
assert np.linalg.norm(np.cross(v[t[:,1],:3]-v[t[:,0],:3],v[t[:,2],:3]-v[t[:,0],:3]),axis=1).min()>1e-7
# No overlap with a 20 m wide and 3.6 m high driving envelope on approach.
a=v[t,:3];assert not ((a[:,:,2].min(1)<18)&(a[:,:,1].max(1)>.09)&(a[:,:,1].min(1)<3.6)&(a[:,:,0].max(1)>-10)&(a[:,:,0].min(1)<10)).any()
out=struct.pack('<ii',len(v),t.size)+v.tobytes()+t.tobytes()
Path(sys.argv[1]).write_bytes(out)
print(len(v),'vertices',len(t),'triangles',len(out),'bytes',hashlib.sha256(out).hexdigest())
print('bounds',v[:,:3].min(0),v[:,:3].max(0))
