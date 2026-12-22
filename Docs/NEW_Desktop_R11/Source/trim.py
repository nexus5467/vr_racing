from fascia import *
from skin import skin
import math
skin()
def hit(tree,origin,d):
 p=tree.ray_cast(Vector(origin),Vector(d))[0]
 return np.array(p) if p else None
g=Part()
def sweep(points,size,m,ear,n=7):
 rings=[];faces=[]
 for i,p in enumerate(points):
  tangent=points[min(i+1,len(points)-1)]-points[max(0,i-1)]
  tangent/=np.linalg.norm(tangent);a=np.cross(ear,tangent);a/=np.linalg.norm(a);b=np.cross(a,tangent)
  rings.extend([p+size*(a*math.cos(t)+b*math.sin(t)) for t in np.arange(n)*math.tau/n])
  if i>0:
   for j in range(n):
    k=(i-1)*n;r=(j+1)%n;faces.append([k+j,k+r,k+r+n,k+j+n])
 faces.extend([list(range(n-1,-1,-1)),list(range(len(rings)-n,len(rings)))])
 g.group(rings,faces,m,True)
for r,thick,mat in [(-.166,.0035,13),(-.158,.0016,1),(-.127,.0028,0)]:
 path=[]
 for x in np.linspace(-.565,.586,115):
  z=r-.219*(x-.011)**2-.006*x
  p=hit(frame,[x,1.145,z],Y)
  if p is not None:path.append(p-Y*.00087)
 sweep(path,thick,mat,Z)
# Stitched instrument cover, follow the original deck rather than a flat chord.
for i,z in enumerate([.153,.160,.17,.268,.277]):
 path=[]
 for x in np.linspace(-.152,.621,181):
  p=hit(dash,[x,.95,z+.088*x*x],-Y)
  if p is not None and p[1]>.824:path.append(p+Y*.0006)
 if i in [0,3]:
  sweep(path,.002 if i==0 else .0013,13 if i==0 else 0,Y)
 else:
  for j in range(0,len(path)-2,2):
   if np.linalg.norm(path[j+1]-path[j])<.007:sweep(path[j:j+2],.00076,5 if i==1 else 12,Y,4)
for side in [-1,1]:
 path=[]
 for y in np.linspace(.924,1.158,59):
  x=side*(.618+(.114-(y-.924)*.555))+.01
  p=hit(frame,[x,y,-.366],Z)
  if p is not None and p[2]<.4:path.append(p-Z*.0017)
 for i in range(1,len(path)):
  if np.linalg.norm(path[i]-path[i-1])<.019:sweep(path[i-1:i+1],.0015,13,X,6)
g.make('CoachTrim')
# Sidewall with a radiused bead and four longitudinal channels.
ty=Part()
profile=[(-.126,.261),(-.137,.274),(-.14,.316),(-.133,.337),(-.114,.352),(-.096,.356)]
for c in [-.078,-.029,.029,.078]:
 u=.36-.005*(c/.12)**2
 profile.extend([(c-.009,u),(c-.005,u-.002),(c-.004,u-.009),(c+.004,u-.009),(c+.005,u-.002),(c+.009,u)])
profile.extend([(.096,.356),(.113,.353),(.126,.348),(.136,.334),(.14,.309),(.138,.29),(.137,.28),(.131,.271),(.122,.266),(-.079,.258)])
ty.lathe(O,X,Y,profile,14,84)
for radius in [.293,.297,.327,.329]:
 ty.tube((.14 if radius<.307 else .138)*X,X,Y,radius,.0013,14,80)
for i in range(66):
 q=math.tau*i/66
 for side in [-1,1]:
  p=[]
  for x,r in [(.081,.3575),(.112,.353),(.128,.347),(.136,.334),(.138,.331)]:
   a=q-(x-.10)*.88
   for dt in [0,.009]:p.append(X*side*x+r*(Y*math.cos(a+dt)+Z*math.sin(a+dt)))
  ty.group(p,[(i,i+1,i+3,i+2) for i in range(0,8,2)],0,True)
ty.make("Tyre",np.array([.83,.36,1.36]))
# The old insert is grouped with the loudspeakers. Preserve the housing and three buttons.
v,fs=get(21)
p,z=list(components(v,fs[2]))[4]
assert p.min(0)[1]>1.06 and p.max(0)[1]<1.12
ids,idx=np.unique(z,return_inverse=True)
q=v[ids]-[.0001,.00012,.00069]
part=Part();part.group(q,idx.reshape(-1,3).tolist(),0)
part.make("RearPane")
from curvature import wells
wells()
from headlight import make_lamps
from nose import nose
make_lamps()
nose()
bpy.ops.wm.save_as_mainfile(filepath=str(Path('R11_Fit.blend').resolve()),compress=True)
