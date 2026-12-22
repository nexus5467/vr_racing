"""Build a continuous optical cavity. All the dimensions are in the original 812 driving frame."""
import numpy as np, math
from scipy.interpolate import PchipInterpolator, CubicSpline
from inspect10 import get,components
from coach import Part,X,Y,Z,O
from math import pi,cos,sin
def unit(d):return d/np.maximum(1.e-10,np.linalg.norm(d,axis=-1,keepdims=True))
def curve(h,pts,r,slot,seg=7):
 rings=[];faces=[]
 for j,p in enumerate(pts):
  a=unit(pts[min(j+1,len(pts)-1)]-pts[max(0,j-1)])
  b=unit(np.cross(a,Y));z=np.cross(a,b)
  rings.extend([p+r*(b*cos(q)+z*sin(q)) for q in np.arange(seg)*math.tau/seg])
  if j:
   for k in range(seg):
    i=(j-1)*seg;u=(k+1)%seg;faces.append([i+k,i+u,i+u+seg,i+k+seg])
 faces.extend([list(range(seg-1,-1,-1)),list(range(len(rings)-seg,len(rings)))])
 h.group(rings,faces,slot,True)
def strip(part,a,b,slot):
 v=np.vstack((a,b));n=len(a);part.group(v,[(i,i+1,i+1+n,i+n) for i in range(n-1)],slot,True)
def lens_edges(v,f):
 triangles=v[f];data=[]
 # Intersect the actual glass with dense longitudinal sections. Keep the outer perimeter.
 for z in np.linspace(v[f][:,:,2].min()+.0003,v[f][:,:,2].max()-.0003,87):
  sec=[]
  for i in range(3):
   p,q=triangles[:,i],triangles[:,(i+1)%3]
   mask=(p[:,2]-z)*(q[:,2]-z)<0;p,q=p[mask],q[mask]
   sec.extend(p+(q-p)*((z-p[:,2])/(q[:,2]-p[:,2]))[:,None])
  if len(sec)<2:continue
  sec=np.unique(np.round(sec,6),axis=0)
  if sec[0,0]>0:sec=sec[::-1]
  a,b=sec[0],sec[-1]
  # Fit the upper envelope independently of any underside bevel.
  dy=sec[:,1]-a[1]-(b[1]-a[1])*(sec[:,0]-a[0])/(b[0]-a[0]+1.e-9)
  data.append([z,a[0],a[1],b[0],b[1],max(dy.max(),0)])
 arr=np.asarray(data)
 spl=PchipInterpolator(arr[:,0],arr[:,1:],axis=0)
 def point(t,u):
  z=arr[0,0]+np.array(t)*(arr[-1,0]-arr[0,0])
  x0,y0,x1,y1,bump=spl(z).T
  return np.stack([x0*(1-u)+x1*u,y0*(1-u)+y1*u+4*u*(1-u)*bump,z],axis=-1)
 return point
def make_lamps():
 g=Part();v,fs=get(4)
 for verts,tris in list(components(v,fs[15]))[:2]:
  s=1 if verts[:,0].mean()>0 else -1
  glass=lens_edges(v,tris)
  t=np.linspace(.009,.991,84)
  outer=glass(t,.012);inner=glass(t,.984)
  down=-.031*Y-.013*Z
  for edge in [outer,inner]:
   curve(g,edge-.001*Y,.00245,0)
   strip(g,edge-.001*Y,edge+down,0)
  # Lined intake behind the outer shell. Fit to the two bonnet/eyelid seam curves.
  left=np.array([[-.739,.772,1.702],[-.667,.756,1.756],[-.565,.727,1.845],[-.475,.669,1.956],[-.44,.61,2.075],[-.432,.543,2.20]])
  if s>0:
   left[:,0]=.014+.018*left[:,2]-left[:,0];left[:,2]-=.012
  tt=np.linspace(.117,.944,56);edge=glass(tt,.973)
  hood=CubicSpline(left[:,2],left,axis=0)(edge[:,2])
  hood[:,1]-=.019
  hood[:,0]-=.015*s
  lip=edge-np.array([s*.002,.005,.002])
  channel=.49*hood+.51*lip-[0,.028,.011]
  # Rolled black septum and a lower return, no view through to the other side.
  for i in range(5):
   def blend(u):return (1-u)**2*hood+2*u*(1-u)*channel+u*u*lip
   strip(g,blend(i/5),blend((i+1)/5),0 if i in [0,4] else 14)
  strip(g,hood,hood-[0,.091,.066],0)
  curve(g,lip,.0025,13)
  # Visible micro-louvres inside the duct.
  for j in range(6,43,3):
   v0=np.array([blend(u)[j] for u in np.linspace(.08,.85,5)])
   curve(g,v0+.0008*Y,.0014,13,5)
  # Follow the tempered lens at a fixed inset. Use line segments instead of billboards.
  for j in range(8):
   t0=.094+.032*j;u=np.linspace(t0,t0+.023,7)
   span=.084+.035*j/7
   strip(g,glass(u,.18)-Y*.0022,glass(u,.62)-Y*.0022,13)
   strip(g,glass(u,.204)-Y*.0017,glass(u,.417)-Y*.0017,9)
   strip(g,glass(u,.55)-Y*.0019,glass(u,.58)-Y*.0019,2)
  line=np.linspace(.081,.391,29)
  curve(g,glass(line,.119)-Y*.0028,.0029,1)
  curve(g,glass(line,.112)-Y*.0018,.0014,9)
  line=np.linspace(.15,.887,49)
  curve(g,glass(line,.886)-Y*.004,.0036,13)
  curve(g,glass(line,.888)-Y*.0028,.0014,2)
  # Recessed projector with concentric reflector, chamfered bezel and aspheric lens.
  c=np.array([.024+s*.730,.649,1.906-.007*s])
  a=unit(np.array([s*.163,.151,1.]));b=unit(np.cross(Y,a));h=unit(np.cross(a,b))
  g.lathe(c,a,b,[(-.047,.066),(-.015,.061),(-.002,.059),(.001,.055),(-.002,.051),(-.039,.040)],0,64)
  g.lathe(c,a,b,[(-.010,.050),(.0015,.052),(.004,.049),(.0035,.044),(-.012,.039)],1,60)
  g.tube(c+a*.0033,a,b,.0488,.00135,2,56)
  g.tube(c+a*.0044,a,b,.0448,.00125,1,60)
  g.tube(c+a*.0021,a,b,.0403,.0022,0,48)
  g.lathe(c,a,b,[(-.013,.026),(-.008,.034),(.002,.038),(.003,.035),(-.003,.030),(-.008,.025)],13,48)
  g.tube(c+.001*a,a,b,.0339,.001,2,48)
  for k in range(21):
   th=math.tau*k/21;d=b*cos(th)+h*sin(th)
   g.disc(c+.003*a+.046*d,a,b,.00124,.0015,0,6)
  # Actual crown, not a flat disk.
  profile=[(.0005,.032),(.004,.031),(.008,.027),(.011,.021),(.013,.013),(.014,.006),(.0145,.00012)]
  g.lathe(c,a,b,profile,8,60,False)
  g.disc(c-.004*a,a,b,.030,.005,8,48)
  for t0 in [.790,.826,.862,.897]:
   t=np.linspace(t0,t0+.015,6)
   strip(g,glass(t,.32)-Y*.0028,glass(t,.53)-Y*.0028,9)
 g.make('LensAssembly')
if __name__=='__main__':make_lamps()
