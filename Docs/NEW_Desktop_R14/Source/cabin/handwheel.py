"""Steering-axis geometry in millimetres. No input or steering ratio changes."""
from forms import *
from scipy.interpolate import CubicSpline
styles={0,1,3,4,6,7,9,10,12,13,15,17}
def line(i):
 # Centerline of each grip. Preserve the sight line over low instrument panels.
 if i==0:
  return np.array(json.loads(Path('812profile.json').read_text()))
 if i in (1,9,13):
  t=np.linspace(0,2*pi,201)
  return np.c_[np.sin(t),np.cos(t),t*0]*{1:179,9:169,13:163}[i]+[0,0,{1:-25,9:-14,13:0}[i]]
 if i in (3,4,10):
  h={3:143,4:119,10:107}[i];w=172 if i==3 else 174
  pts=[(0,h),(88,h-2),(134,h-13),(161,h-42),(w,18),(w,-27),(155,-93),(113,-118),(0,-120)]
 elif i==17:
  pts=[(0,164),(85,141),(142,89),(162,14),(159,-55),(127,-109),(73,-151),(0,-156)]
 else:
  w={6:175,7:174,15:155,12:170}[i]
  height=156 if i==15 else w
  pts=[(0,height),(.493*w,.86*height),(.87*w,.53*height),(w,12),(.982*w,-41),(.83*w,-92),(.52*w,-128),(0,-130)] if i==15 else [(0,height),(.485*w,.876*height),(.87*w,.52*height),(w,10),(.954*w,-58),(.806*w,-103),(.50*w,-143),(0,-149 if i!=12 else -139)]
 pts=np.array(pts+[(-x,y) for x,y in pts[-2::-1]])
 return np.c_[pts,np.zeros(len(pts))]
def wheel(g,i):
 if i not in styles:return
 classic=i in (1,9)
 race=i in (4,7,10,12,13,15)
 obs=i in (13,15,17)
 p=line(i);p[-1]=p[0]
 t=np.r_[0,np.cumsum(np.linalg.norm(np.diff(p,axis=0),axis=1))]
 cs=CubicSpline(t,p,axis=0,bc_type='periodic')
 angles=np.arange(224)*t[-1]/224
 centers=cs(angles);axis=norm(cs(angles,1));outward=norm(np.cross(Z,axis))
 back=norm(np.cross(axis,outward))
 x,y,_=centers.T
 fade=lambda x:np.clip(x,0,1)**2*(3-2*np.clip(x,0,1))
 side=fade((abs(x)-92)/54)
 bump=np.exp(-((y-45)/28)**2)*side
 if i==0:
  width=21.45-.86*side;depth=21.55+1.88*side
 else:
  width=(16.7 if classic else 18.5 if i in (3,13,17) else 19.8)+side*1.65
  depth=width+1.17
 def section(a):
  c=np.cos(a);s=np.sin(a)
  support=7.1*bump*np.clip(-c,0,1)**2
  return centers+outward*(width*c-support)[:,None]+back*(s*depth)[:,None]
 rings=np.stack([section(k*2*pi/28) for k in range(28)],axis=1)
 g.loft(rings,Rim,True)
 # Piped join and two offset needles on the inner curvature.
 for sign in (1,-1):
  choose=np.flatnonzero((x*sign>109)&(y<109)&(y>-103))
  if len(choose)<6:continue
  stripe=[section(a) for a in (3.80,4.05)]
  for a in (3.81,4.04):
   g.sweep(section(a)[choose],.81,Stitch if not classic else Gold,5,hint=Z)
  pts=section(3.925)
  for j in choose[1:-1:2]:
   g.bar(stripe[0][j-1],pts[j]+outward[j]*-.36,.60,Accent,5)
   g.bar(pts[j]+outward[j]*-.36,stripe[1][j-1],.60,Accent,5)
  # Section breaks sit just above and below the leather grips.
  for j in [choose[0],choose[-1]]:
   for offset,mat in [(-1.14,Black),(1.11,Metal if classic else Edge)]:
    shape=rings[j]-centers[j]
    g.loft([centers[j]+shape*r+axis[j]*(offset+a) for a,r in [(-.85,.965),(-.67,1.039),(.64,1.039),(.83,.965)]],mat,True)
 if i==0:
  # Leave the existing switch banks, shift bar, engraved legends and arms intact.
  g.washer((0,-4,-24.8),34.8,3.4,1.3,Metal,56)
  return
 if race:
  for j,mat in [(-2,Black),(2,Black),(0,Accent)]:
   rng=np.arange(-1,2) if j==0 else np.array([j-1,j]) if j>0 else np.array([j,j+1])
   seq=rng%len(centers);shape=rings[seq]-centers[seq,None]
   g.loft([centers[r]+shape[k]*1.045 for k,r in enumerate(seq)]+[centers[r]+shape[k]*.96 for k,r in reversed(list(enumerate(seq)))],mat,True)
 # Hub and lower arms. The high-end cars reuse their existing digital switch pods.
 z=-7 if i==1 else -10 if i==9 else 0
 g.button((0,0,z),46,84,Black,32)
 for side in [-1,1]:
  h=g.at(O,ax(X*side,Y,Z))
  h.at((98,-6,z-8),rz(-.071 if not classic else -.019)).slab(O,137,36 if classic else 45,19,Edge if classic else Carbon,12,3,4)
  if not classic:
   h.at((118,-27,z-10),rz(-.42)).slab(O,85,15,15,Edge,7,2,3)
  if i in (3,4,10,15,17):
   h.at((36,-78 if i!=17 else -92,z-6),rz(.156*side**2)).slab(O,19,114 if i!=17 else 127,18,Edge,8,3)
  else:
   h.at((11,-99,z-7),rz(.041)).slab(O,15 if i==13 else 24,133 if classic else 121,18,Metal if i==13 else Edge,7,2)
 if i==1:
  g.washer((0,0,-28),52,10,4,Gold,40)
 if obs:
  if i!=17:
   g.button((0,0,-26),54,37,Edge,40)
   g.washer((0,0,-29),47,9,7,Black,40)
   g.button((0,0,-32),35,11,Carbon,36)
   g.washer((0,0,-33),35,6,2,Metal,36)
   for j in range(6):bolt(g,(43*cos(j*pi/3),43*sin(j*pi/3),-32),3.9)
   for j in (-1,0,1):g.at((j*9,0,-34),rz(-.35)).slab(O,5,19-3*abs(j),4,Accent,2,.6)
  else:
   g.slab((0,-7,-33),168,101,63,Hide,31,8,5)
   g.rim((0,-5,-34),141,77,26,7,3,Edge)
   g.slab((0,0,-36),71,24,6,Metal,7,1.3)
   for j in (-1,0,1):g.slab((j*15,0,-37),9,14,4,Black,3,1)
  for side in [-1,1]:
   u=g.at((side*103,-5,-18))
   if i==13:
    u.slab(O,91,25,16,Metal,9,3)
    for j in [-1,0,1]:
     u.washer((j*21,0,-1),8,4,1.3,Edge,14);u.button((j*21,0,-.83),7,6,Black,16)
   elif i==15:
    u.slab(O,55,61,26,Carbon,13,3)
    for x,y,mat in [(-10,12,Accent),(10,12,Blue),(-10,-10,Edge),(10,-10,Red)]:
     u.washer((x,y,-4),9,9,2,Metal,16);u.button((x,y,-6),6.4,11,mat,16)
   else:
    u.slab(O,48,40,23,Edge,12,3)
    for j in [-1,1]:u.slab((j*10,0,-4),18,26,9,Rim,4,1.5)
