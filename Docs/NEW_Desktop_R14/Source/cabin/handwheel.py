"""All distances are millimetres in the unscaled steering shaft frame."""
from forms import *
from scipy.interpolate import CubicSpline
# Round wheels use the shaft itself as the origin, including during steering.
round_radii={1:179.,6:174.,7:173.,9:169.,12:170.,13:163.,17:162.}
flat_bottom={0:(168.,152.,40.,118.),15:(156.,133.,34.,119.)}
sport_profiles={3:(172.,143.,126.,3.48),4:(174.,119.,120.,3.48),10:(174.,110.,120.,3.73)}
thickness={0:42.,1:33.4,3:37.,4:38.,6:37.,7:38.8,9:34.,10:38.,12:39.,13:37.4,15:38.,17:37.6}
styles=set(thickness)
offsets={}
stations=256
sides=32

def contour(i):
 a=np.arange(stations)*2*pi/stations
 if i in round_radii:
  normal=np.c_[np.sin(a),np.cos(a),a*0]
  return normal*round_radii[i]+[0,0,{1:-25,9:-14}.get(i,0)],normal
 theta=np.linspace(0,2*pi,4097)
 if i in flat_bottom:
  # Circular side/top. Match value, first and second derivative both at
  # the flat segment and at the circular shoulder using a quintic splice.
  r,low,stop,join=flat_bottom[i]
  x=r*np.sin(theta); y=r*np.cos(theta)
  h=np.sqrt(r*r-join*join)
  length=join-stop
  u=np.clip((np.abs(x)-stop)/length,0,1)
  dist=low-h
  slope=join/h*length
  curvature=r*r/h**3*length*length
  A=10*dist-4*slope+.5*curvature
  B=-15*dist+7*slope-curvature
  C=6*dist-3*slope+.5*curvature
  y=np.where((y<0)&(abs(x)<join),-low+u**3*(A+u*(B+C*u)),y)
 else:
  # A Lamé curve has no corner between the sides and the top rail.
  w,high,low,degree=sport_profiles[i]
  a=np.sin(theta);b=np.cos(theta)
  s=(abs(a)**degree+abs(b)**degree)**(-1/degree)
  x=w*a*s;y=(high-low)*.5+(high+low)*.5*b*s
 pts=np.c_[x,y,x*0];pts[-1]=pts[0]
 arc=np.r_[0,np.cumsum(np.linalg.norm(np.diff(pts,axis=0),axis=1))]
 curve=CubicSpline(arc,pts,bc_type='periodic')
 samples=arc[-1]*np.arange(stations)/stations
 return curve(samples),norm(np.cross(Z,curve(samples,1)))

def wheel(g,i):
 if i not in styles:return
 classic=i in (1,9)
 race=i in (4,7,10,12,13,15)
 obs=i in (13,15,17)
 centers,outward=contour(i)
 axis=np.cross(outward,Z)
 x,y,_=centers.T
 # Each station uses exactly the same circular section, with no palm swell.
 def section(a):
  return centers+thickness[i]*.5*(np.cos(a)*outward+np.sin(a)*Z)
 rings=np.stack([section(k*2*pi/sides) for k in range(sides)],axis=1)
 offsets[i]=g.b.n
 g.loft(rings,Rim,True)
 # Piped join and two offset needles on the inner curvature.
 for sign in (1,-1):
  choose=np.flatnonzero((x*sign>109)&(y<109)&(y>-103))
  if len(choose)<6:continue
  stripe=[section(a) for a in (3.80,4.05)]
  for a in (3.81,4.04):
   g.sweep(section(a)[choose],.65,Stitch if not classic else Gold,5,hint=Z)
  pts=section(3.925)
  for j in choose[1:-1:2]:
   g.bar(stripe[0][j-1],pts[j]+outward[j]*-.25,.51,Accent,5)
   g.bar(pts[j]+outward[j]*-.36,stripe[1][j-1],.51,Accent,5)
  # Section breaks sit just above and below the leather grips.
  for j in [choose[0],choose[-1]]:
   for offset,mat in [(-1.14,Black),(1.11,Metal if classic else Edge)]:
    shape=rings[j]-centers[j]
    g.loft([centers[j]+shape*r+axis[j]*(offset+a) for a,r in [(-.85,.971),(-.67,1.008),(.64,1.008),(.83,.971)]],mat,True)
 if i==0:
  # Leave the existing switch banks, shift bar, engraved legends and arms intact.
  g.washer((0,-4,-24.8),34.8,3.4,1.3,Metal,56)
  return
 if race:
  for j,mat in [(-2,Black),(2,Black),(0,Accent)]:
   rng=np.arange(-1,2) if j==0 else np.array([j-1,j]) if j>0 else np.array([j,j+1])
   seq=rng%len(centers);shape=rings[seq]-centers[seq,None]
   g.loft([centers[r]+shape[k]*1.009 for k,r in enumerate(seq)]+[centers[r]+shape[k]*.96 for k,r in reversed(list(enumerate(seq)))],mat,True)
 # Hub and lower arms. The high-end cars reuse their existing digital switch pods.
 z=-9 if i==1 else -10 if i==9 else 0
 g.button((0,0,z),46,84,Black,32)
 for side in [-1,1]:
  h=g.at(O,ax(X*side,Y,Z))
  h.at((98,-6,z-8),rz(-.071 if not classic else -.019)).slab(O,137,36 if classic else 45,19,Edge if classic else Carbon,12,3,4)
  if not classic:
   h.at((118,-27,z-10),rz(-.42)).slab(O,85,15,15,Edge,7,2,3)
  end=round_radii.get(i,0)
  if i in (1,6,7,9,12,13):
   # Hidden tongues anchor the lower spoke and bridge the recessed vintage rims.
   plane={1:-25,9:-14}.get(i,0)
   h.at((10,-end+24,plane-5),rz(.036)).slab(O,15,49,13,Edge,6,2)
   if classic:
    h.at((159,-7,plane-3),rz(-.04)).slab(O,35,23,23,Edge,7,2)
  if i in (3,4,10,15,17):
   length={3:103,4:98,10:98,15:110,17:136}[i]
   h.at((36,-24-length*.5,z-6),rz(.156)).slab(O,19,length,18,Edge,8,3)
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
