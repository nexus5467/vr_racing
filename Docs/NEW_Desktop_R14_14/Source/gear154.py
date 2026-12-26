"""NEW R14.14 • Rally 06 running gear in metres. Python 3 + NumPy.
Run python gear154.py R154Gear.bytes. One indexed wheel and one fixed chassis assembly.
"""
import sys,struct,math
import numpy as np
from math import pi,sin,cos
def unit(v): return np.asarray(v)/np.linalg.norm(v)
def vec(x,y,z):return np.array([x,y,z],float)
X,Y,Z=np.eye(3)
# sRGB, specular response, surface code (tyre, disc, mud rubber)
ivory=(220,221,214,108,0);machined=(169,179,184,215,0);black=(31,36,45,84,0)
steel=(95,100,108,178,0);dark=(58,63,71,102,0);rubber=(41,43,47,13,1)
ring=(118,122,126,148,2);orange=(255,90,17,47,0);ink=(29,52,100,68,0)
mud=(42,47,59,9,3);trim=(50,55,63,33,0);deep=(17,21,25,4,0)
class Part:
 def __init__(self):self.v=[];self.t=[];self.cache={}
 def point(self,p,n,c,ao):
  item=struct.pack('<3f3b4B2B',*p,*np.rint(unit(n)*127).astype(int),*c,int(255*ao+.5))
  if item not in self.cache:self.cache[item]=len(self.v);self.v.append(item)
  return self.cache[item]
 def face(self,ps,norm,c,ao=1):
  if np.ndim(norm)==1:norm=[norm]*len(ps)
  if np.ndim(ao)==0:ao=[ao]*len(ps)
  ids=[self.point(p,n,c,l) for p,n,l in zip(ps,norm,ao)]
  for i in range(2,len(ids)):
   a,b,e=ps[0],ps[i-1],ps[i]
   d=np.cross(b-a,e-a)
   if np.linalg.norm(d)<1e-10:continue
   tri=[ids[0],ids[i-1],ids[i]]
   self.t.append(tri if d@sum(norm)>0 else tri[::-1])
 def write(self,f):
  print(len(self.v),'vertices',len(self.t),'triangles')
  f.write(struct.pack('<ii',len(self.v),len(self.t)*3)+b''.join(self.v)+np.array(self.t,dtype='<u2').tobytes())
def turn(p):return Y*cos(p)+Z*sin(p)
def sweep(path,n=72,origin=vec(0,0,0)):
 # stations = axial position, radius, normal angle from +X, AO, finish of next span
 for a,b in zip(path,path[1:]):
  def row(s,j):
   u=turn(j*2*pi/n)
   return origin+X*s[0]+u*s[1],cos(s[2]*pi/180)*X+sin(s[2]*pi/180)*u
  for k in range(n):
   p0,n0=row(a,k);p1,n1=row(a,k+1);p2,n2=row(b,k+1);p3,n3=row(b,k)
   gear.face([p0,p1,p2,p3],[n0,n1,n2,n3],a[4],[a[3],a[3],b[3],b[3]])
gear=Part()
sweep([(-.103,.222,180,.47,black),(-.113,.231,161,.52,rubber),(-.122,.277,163,.74,rubber),(-.115,.309,139,.85,rubber),(-.099,.322,111,.9,rubber),(-.079,.325,90,.95,rubber),
 (.079,.325,90,.95,rubber),(.104,.322,72,.98,rubber),(.117,.313,42,1,rubber),(.123,.296,10,1,rubber),(.124,.276,0,.98,rubber),(.119,.252,-17,.85,rubber),
 (.111,.239,-38,.58,black),(.112,.232,-38,.56,black)],80)
sweep([(-.109,.209,-135,.4,dark),(.075,.209,-90,.46,dark),(.102,.212,-80,.66,ivory),(.109,.212,-85,.76,ivory),(.118,.218,-37,.99,ivory),(.119,.223,0,1,ivory),(.117,.229,24,.91,black),(.114,.231,0,.8,ivory),(.116,.235,0,.97,ivory),(.114,.241,48,1,machined),(.107,.243,86,.9,dark),(-.109,.241,180,.4,dark),(-.109,.209,180,.3,dark)])
sweep([(.018,0,180,.24,black),(.018,.177,153,.34,black),(.038,.18,77,.59,steel),(.042,.176,20,.72,ring),(.042,.104,0,.55,steel),(.043,.094,0,.5,dark),(.067,.081,35,.5,black),(.068,0,0,.43,black)],56)
# Pressed centre, cap, registration ring and five hex nuts in recessed collars
sweep([(.056,0,180,.45,dark),(.056,.08,140,.51,dark),(.083,.088,69,.72,ivory),(.09,.075,18,.87,ivory),(.091,.04,0,.97,steel),(.096,.035,22,.8,black),(.099,.028,0,.9,orange),(.101,.024,10,.98,ink),(.103,0,0,.83,ink)],40)
for i in range(5):
 o=turn((i+.5)*pi*.4)*.056
 sweep([(.09,.015,42,.74,steel),(.092,.013,4,.65,deep),(.0921,.009,0,.47,deep)],12,o)
 sweep([(.092,.0095,80,.49,machined),(.104,.0095,58,.84,machined),(.106,.007,9,1,steel),(.106,0,0,.86,steel)],6,o)
# Twelve tapered spokes, radiused shoulders, offset pockets behind the hub.
for j in range(12):
 theta=2*pi*j/12
 u=turn(theta);v=turn(theta+pi/2)
 rows=[]
 for h,r,w,g,tilt in [(.089,.066,.020,.72,-.2),(.093,.095,.0155,.9,-.19),(.109,.17,.014,1,-.12),(.112,.196,.016,.99,.1),(.107,.215,.022,.86,.31)]:
  pts=[(0,-w+.004,-.1),(-.004,-w,-.96),(-.024,-w+.002,-1.72),(-.028,-w+.006,-2.84),(-.028,w-.006,2.84),(-.024,w-.002,1.72),(-.004,w,.96),(0,w-.004,.1)]
  rows.append([(X*(h+x)+u*r+v*y,unit(cos(t)*(X+u*tilt)+v*sin(t)),g*(1 if x>=-.004 else .58)) for x,y,t in pts])
 for a,b in zip(rows,rows[1:]):
  for m in range(8):
   k=(m+1)%8
   ps,ns,vs=zip(a[m],a[k],b[k],b[m])
   gear.face(ps,ns,ivory,vs)
def plaque(o,u,v,n,w,h,c):
 gear.face([o-u*w-v*h,o+u*w-v*h,o+u*w+v*h,o-u*w+v*h],n,c)
for j in range(3):plaque(.1038*X+(j-1)*.008*Z,Z,Y+.27*Z,X,.0022,.011,ivory if j!=2 else orange)
for j in range(3):
 phi=pi/4+(j-1)*.067
 plaque(.1196*X+.221*turn(phi),turn(phi+pi/2),turn(phi),X,.005,.0034,orange if j==2 else ink)
wheel=gear;gear=Part()
def block(o,x,y,z,col):
 for u,v,n in [(x,y,z),(y,z,x),(z,x,y)]:
  for sign in [-1,1]:plaque(o+sign*n,u,v,sign*n,1,1,col)
# Four flexible flaps with chamfered corners, anodised fasteners, reinforced top and reflective tabs.
for side in [-1,1]:
 S=X*side
 for front in [False,True]:
  z=1.32 if front else -1.28
  base=S*.786+Z*(z-.365)
  last=None
  for y,w,rake in [(.333,.112,0),(.245,.123,.004),(.164,.127,.015),(.075,.128,.036),(.053,.111,.043)]:
   row=[base+Y*y+S*(h*w)-Z*(rake+.006*h*h) for h in [-1,-.5,0,.5,1]]
   if last:
    for k in range(4):
     plane=[last[k],last[k+1],row[k+1],row[k]]
     normal=unit(np.cross(plane[1]-plane[0],plane[3]-plane[0]))
     if normal@Z>0:normal*=-1
     gear.face(plane,normal,mud)
     gear.face([q+Z*.006 for q in plane],-normal,mud,.72)
    for k,d in [(0,-1),(-1,1)]:gear.face([last[k],last[k]+Z*.006,row[k]+Z*.006,row[k]],S*d,trim)
   last=row
  for k in range(4):gear.face([last[k],last[k+1],last[k+1]+Z*.006,last[k]+Z*.006],-Y,black)
  block(base+Y*.284-Z*.007,S*.119,Y*.022,Z*.007,black)
  for d in (-1,0,1):block(base+Y*.284+S*d*.091-Z*.016,S*.006,Y*.006,Z*.004,machined)
  for d in (-1,1):
   for j in range(3):
    plaque(base+S*(.048+j*.024)+Y*.108+Z*(-.031+.006*d),S,Y+Z*.236+S*.29,Z*d,.007,.025,orange if j==2 else ivory)
  # Slim rolled polymer wheel arch. Local profile follows the donor body rather than a circular decal.
  widths=([858,866,873,885,890,897,902,903,903,905,906,906,906,904,903,898,891,886,880] if front else
          [885,890,895,902,906,909,910,912,912,912,911,910,906,903,901,896,880,873,866])
  last=None
  for k in range(55):
   t=k*pi/54;D=Z*cos(t)+Y*sin(t)
   x=np.interp(k/3,range(19),widths)*.001
   center=Y*.325+Z*z+S*x
   row=[(center+D*r+S*h,unit(cos(phi)*S+sin(phi)*D)) for r,h,phi in [(.355,-.014,-1.6),(.355,.009,-1.15),(.359,.016,-.24),(.375,.014,.38),(.381,.007,1),(.384,-.013,1.55)]]
   if last:
    for m in range(len(row)-1):
     ps,ns=zip(last[m],row[m],row[m+1],last[m+1])
     gear.face(ps,ns,trim if m in (1,2,3) else black)
   last=row
  for k in range(7):
   t=(k+.5)*pi/7;D=Z*cos(t)+Y*sin(t)
   p=Y*.325+Z*z+S*(np.interp(t*18/pi,range(19),widths)*.001+.016)
   plaque(p+D*.366,Y*cos(t)-Z*sin(t),D,S,.0031,.0031,steel)
with open(sys.argv[1],'wb') as f:
 f.write(b'GR14')
 wheel.write(f);gear.write(f)
