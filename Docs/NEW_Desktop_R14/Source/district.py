"""Append measured second-floor details and strata batches to the R13 kit."""
from outdoor import *
import json,sys
from scipy.spatial import cKDTree
from io import BytesIO
build,roots=json.loads(Path('sites.json').read_text())
roads=np.loadtxt('right.csv',delimiter=',')
city=cKDTree(roads[roads[:,0]==0][:,[1,3]])
ups=roads[roads[:,0]<=4]
routes=cKDTree(ups[:,1:4])
bins={}
def group(k,p):
 tile=135 if k==0 else 246
 key=(k,int(p[0]//tile),int(p[2]//tile))
 if key not in bins:bins[key]=[Mesh()]
 if len(bins[key][-1].vertices)>61200:bins[key].append(Mesh())
 return bins[key][-1]
for j,(o,n,panes,solid) in enumerate(build):
 p=np.array(o);n=np.array(n);r=np.cross(n,Y);g=group(0,p)
 hue=[22.42,2.56,20.41,12.57,5.12][j%5]
 for index,(level,face) in enumerate(panes):
  q=p+Y*level+n*(face+.04)
  def box(x,y,z,w,h,d,m):
   g.box(q+r*x+Y*y+n*z,w,h,d,m,(r,Y,-n))
  width=2.72 if j%3 else 2.35
  # A sill and drip edge, copper caps, shallow box windows on blank upper walls.
  box(0,.0,.06,width+.26,.141,.32,18.46)
  box(0,-.057,.207,width+.21,.063,.046,2.45)
  if solid:
   box(0,.727,.012,width,1.33,.14,2.22)
   for k in [-1,0,1]:
    box(k*width*.321,.719,.091,width*.302,1.205,.031,26.17+.21*((k+j+index)%4))
   box(0,1.426,.07,width+.14,.11,.27,hue)
   stats['window banks']+=1
  if (j+index)%3==1:
   for k in [-1,1]:
    box(k*(width*.5-.11),.531,.274,.065,.976,.079,2.45)
   for z in range(3):box(0,.35+.293*z,.282,width-.11,.044,.054,hue)
   stats['railings']+=1
  elif (j+index)%3==2:
   box(0,.207,.202,width*.66,.24,.29,hue)
   for k in (-.55,0,.55):
    g.lobe(q+n*.232+r*k+Y*rng.uniform(.345,.459),[.357,.183,.188],21,7,4)
   stats['window boxes']+=1
  else:
   for x in [-1,1]:
    for k in range(4):box(x*(width*.5+.06),.21+k*.18,.21,.201,.049,.249,2.62)
   stats['brackets']+=1
  stats['bays']+=1
# Fit low skirts of slate into the measured slope and vary the bedding direction.
for j,(o,n,h,stage) in enumerate(roots):
 p=np.array(o);normal=unit(np.array(n))
 across=unit(np.cross(Y,normal))
 if np.linalg.norm(across)<.9:continue
 down=unit(np.cross(across,normal))
 dist,idx=routes.query(p)
 if dist<max(22,ups[idx,4]*.5+3)+1.2*h:continue
 if normal[1]<.684 or j%4==1:
  g=group(4,p)
  for ix in range(2+(j%3==0)):
   center=p+across*h*(ix-1)*.29
   theta=np.arange(11)*math.tau/11
   alpha=rng.uniform(.54,.83)
   radius=rng.uniform(.86,1.17,11)*(.45-.079*ix)*h
   rim=(np.cos(theta[:,None])*across+np.sin(theta[:,None])*down*alpha)*radius[:,None]
   rings=[]
   for scale,rise in ((1,-.59),(.96,.018),(.89,.117),(.75,.154),(.736,.188),(.35,.23)):
    rings.append(center+rim*scale+normal*(rise+rng.normal(0,.014,11))[:,None]*h+down*rise*h*.27)
   g.rings(rings,24.5,cap=True)
   stats['rock outcrops']+=1
 else:
  g=group(1,p)
  for it in range(3):
   center=p+across*(it-1)*.25*h
   crown=rng.uniform(.22,.39)*h
   g.lobe(center+Y*crown*.12,[crown,crown*.67,crown*.83],21 if j%2 else 11,9,5)
   stats['scrub']+=1
  if j%3!=0:
   center=p-Y*h*.125
   lean=across*rng.uniform(-.21,.23)*h
   g.branch([center,center+Y*h*.75,center+Y*h*1.57+lean],[.058*h,.034*h,.014*h],10.36,7)
   for k in range(5):
    direction=math.cos(k*2.39)*across+math.sin(k*2.39)*np.cross(across,Y)
    loc=center+Y*h*(.80+.188*k)+lean*(k/4)+direction*(.34-.067*k)*h
    g.lobe(loc,[h*.29,h*.342,h*.29],7 if j%2 else 25,9,5)
   stats['ridge trees']+=1
source=Path(sys.argv[1]).read_bytes()
out=BytesIO()
n=0
for (kind,x,z),l in bins.items():
 for g in l:
  if g.vertices:
   g.save(out,kind)
   n+=1
   stats['triangles']+=len(g.triangles)
print(n,dict(stats))
Path(sys.argv[2]).write_bytes(source+out.getvalue())
