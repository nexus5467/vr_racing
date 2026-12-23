"""R14.3. Driver-facing soft panels and tailored dash caps in millimetres."""
from forms import *
from scipy.interpolate import PchipInterpolator
active={0,1,3,4,6,7,9,10,12,13,15,17}
def roll(g,i,c,w,h,d,mat,r,b,n=2,sweep=0):
 # Keep the original registration plane for rigid clips and switchgear.
 if i not in active:
  g.slab(c,w,h,d,mat,r,b,n,sweep)
  return
 a=g.at(c)
 edge=min(b*1.44,r*.79,d*.39,min(w,h)*.19)
 # Composite section. Quarter-round leather return into a lightly crowned face.
 rings=[]
 # Equal section counts even on very thin padded sections.
 def loop(delta,z,scale=1):
  m=(3 if h<95 and w<350 else max(4,n))+1
  q=ring2(w-2*delta,h-2*delta,max(.5,r-delta),m-1)*scale
  p=np.vstack([np.linspace(v,u,1 if (k+1)%m else (4 if w<350 else 7) if k//m%2==0 else 3,endpoint=False) for k,(v,u) in enumerate(zip(q,np.roll(q,-1,0)))])
  sx=(p[:,0]/(.5*w))**2;sy=(p[:,1]/(.5*h))**2
  return np.c_[p,z+sweep*sx-min(edge*.27,1.88)*(1-sx)*(1-sy)]
 for scale in ([.55] if h<95 and w<350 else [.32,.76]):
  rings.append(loop(edge,0,scale))
 for ang in np.linspace(0,pi/2,5):
  rings.append(loop(edge*(1-sin(ang)),edge*(1-cos(ang))))
 rings.extend([loop(0,d-edge*.54),loop(edge*.45,d)])
 a.loft(rings,mat)
def folded(g,i,x,y,z,width):
 if i not in active:return
 # Topstitch just inside the rolled leather edge. The lower row follows the
 # same curve, with a narrow shadow channel providing separation.
 line=curve([[x-width*.5,y+.7,z+1.1],[x-width*.42,y,z-.5],[x+width*.42,y,z-.5],[x+width*.5,y+.7,z+1.1]],23)
 g.sweep(line,1.34,Rim,7,Y)
 g.sweep(line-Y*2.57,.78,Stitch,6,Y)
# Measured centre, crest, front lip, half span and nose depth on each original dash.
hood={
 0:(-383,957,43,183,112), 1:(-360,1037,240,165,125), 3:(-370,945,500,174,135),
 4:(-360,832,588,165,125), 6:(-310,1012,423,165,143),7:(-360,1032,420,165,128),
 9:(-360,937,289,165,133),10:(-360,832,588,165,125),12:(-360,937,289,165,133),
 13:(330,979,481,177,103),15:(402,1040,470,179,110),17:(-413,1140,568,199,121)}
def eyebrow(t,i):
 if i not in hood:return
 x,y,z,w,d=hood[i]; g=t.at((x,y,z))
 if i<13 and i not in (0,3):
  path=[(6,-26),(7,-21),(10,-16),(16,-11),(29,-5),(47,.1),(71,2.4),(98,2.6),(d,1.1),(d+14,-8)]
  def fall(a):return 1.8*a*a+6.2*a**6+35*a**14
  def lean(a):return 31*a**6
 elif i==0:
  path=[(51,-13),(51.5,-6),(54,0),(61,4.1),(74,5.3),(88,4.4),(107,2),(130,-5),(139,-15)]
  def fall(a):return 7.6*(1-np.exp(-a*a*44))+3*a*a+23*a**6+12*a**14
  def lean(a):return 12*a**4
 elif i==3:
  path=[(38,-32),(39,-26),(45,-20),(57,-15),(78,-9),(102,-4),(131,-3),(152,-4),(164,-13)]
  def fall(a):return -3*a+5*a**8
  def lean(a):return 10*a**4
 elif i==15:
  path=[(5,-11),(7,-4),(11,1),(17,3),(27,4),(42,1),(68,-7),(95,-17),(115,-26),(125,-38)]
  def fall(a):return 16*a*a+14*a**4+17*a**10-5.8*np.exp(-a*a*11)
  def lean(a):return 12*a*a
 elif i==13:
  path=[(31,-11),(32,-5),(36,0),(42,2),(49,1.6),(61,-2),(72,-6),(92,-13),(112,-21),(122,-32)]
  def fall(a):return .8*a*a+2*a**8+30*a**20
  def lean(a):return 12*a*a
 else:
  path=[(40,-13),(41,-5),(44,0),(49,2),(57,2.5),(77,1),(98,-.6),(123,-2),(146,-6),(151,-17)]
  def fall(a):return -.8*a+5*a**12
  def lean(a):return 3*a*a
 # Trace the measured top with a tangent-continuous curve. Only the underside
 # turns into the factory plastic. Both ends are rolled down inside the shell.
 center=np.array(path)
 u=np.r_[0,np.cumsum(np.linalg.norm(np.diff(center,axis=0),axis=1))]
 samples=PchipInterpolator(u,center)(np.linspace(0,u[-1],25))
 def surface(a,pts):
  l=lean(a); drop=fall(a)
  return np.array([[a*w,Y-drop,Z+l] for Z,Y in pts])
 sections=[]
 for a in np.linspace(-1,1,41):
  upper=surface(a,samples)
  lower=upper[::-1].copy()
  lower[:,1]-=15 if i==15 else 9.5
  sections.append(np.vstack([upper,lower]))
 g.loft(sections,Hide if i in (1,3,6,9,17) else Velvet)
 for k,r,mat in [(2,1.15,Rim),(5,.82,Stitch)]:
  cord=np.array([pts[k] for pts in sections])[2:-2]
  outward=norm(np.array([pts[k+1]-pts[k-1] for pts in sections])[2:-2]@np.array([[0.,0.,0.],[0.,0.,-1.],[0.,1.,0.]]))
  g.sweep(cord+outward*.28,r,mat,6,Y)
