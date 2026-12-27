"""Offline 812-independent instrument surround geometry in chassis coordinates.
Run dash177.py DEST, append --write to create the packed mesh bank."""
import numpy as np,struct,sys,hashlib
from pathlib import Path
def norm(a):
 a=np.asarray(a,float)
 s=np.linalg.norm(a,axis=-1,keepdims=True)
 assert s.min(initial=1)>1e-10
 return a/s
def append(p,n,t,kind):
 p=np.asarray(p,float);n=norm(n);t=np.asarray(t,int)
 a,b,c=p[t].transpose(1,0,2)
 f=np.cross(b-a,c-a)
 dot=(f*n[t].sum(1)).sum(1)
 keep=abs(dot)>1e-10
 t[dot<0]=t[dot<0,::-1]
 assert keep.all(),(kind,len(p),sum(~keep))
 old=len(points)
 points.extend(p); normals.extend(n); materials.extend([kind]*len(p))
 faces.extend(t+old)
def pipe(path,r,kind,sides=6,closed=False):
 # Parallel transport keeps the curved cross-section coherent through corners.
 p=np.array(path,float)
 a=np.diff(p,axis=0)
 if closed:a=np.r_[a,[p[0]-p[-1]]]
 a=norm(a)
 tangents=norm(a+np.roll(a,1,axis=0)) if closed else np.vstack((a[0],norm(a[:-1]+a[1:]),a[-1]))
 axis=np.eye(3)[np.argmin(np.abs(tangents[0]))]
 sections=[]
 phase=np.arange(sides)*2*np.pi/sides
 for k,d in enumerate(tangents):
  axis=norm(axis-np.dot(axis,d)*d)
  perp=np.cross(d,axis)
  sections.append(np.outer(np.cos(phase),axis)+np.outer(np.sin(phase),perp))
 n=np.array(sections)
 v=p[:,None,:]+r*n
 t=[]
 for k in range(len(p) if closed else len(p)-1):
  h=k*sides;j=((k+1)%len(p))*sides
  for i in range(sides):
   f=(i+1)%sides
   t.extend([[h+i,h+f,j+i],[h+f,j+f,j+i]])
 if not closed:
  # Seal open ends with separate hard cap normals.
  for idx in [0,-1]:
   append(v[idx],[tangents[idx]*(1 if idx else -1)]*sides,
          [[0,q,q+1] for q in range(1,sides-1)],kind)
 append(v.reshape(-1,3),n.reshape(-1,3),t,kind)
def circle(x,y,rx,ry,z,r,tag,count=24,sides=6):
 path=[]
 for a in np.arange(count)*2*np.pi/count:
  X=x+rx*np.cos(a);Y=y+ry*np.sin(a)
  path.append([X,Y,z(X,Y)])
 pipe(path,r,tag,sides,True)
def roundRect(x,y,w,h,corner,z,r,kind,sides=6):
 path=[]
 for j,(a,b) in enumerate([(1,1),(-1,1),(-1,-1),(1,-1)]):
  for ang in np.linspace(j*np.pi*.5,(j+1)*np.pi*.5,4):
   X=x+a*(w/2-corner)+corner*np.cos(ang);Y=y+b*(h/2-corner)+corner*np.sin(ang)
   path.append((X,Y,z(X,Y)))
 pipe(path,r,kind,sides,True)

def rect(x,y,z,w,h,d,tag=.0,c=.001):
 c=min(c,w*.37,h*.37)
 path=[]
 for j,(a,b) in enumerate([(1,1),(-1,1),(-1,-1),(1,-1)]):
  for ang in np.linspace(j*np.pi/2,(j+1)*np.pi/2,4):
   path.append((a*(w/2-c)+c*np.cos(ang),b*(h/2-c)+c*np.sin(ang)))
 pts=np.array(path)
 m=len(pts); edge=norm(np.roll(pts,-1,0)-np.roll(pts,1,0))
 front=z-.5*d;depth=min(.003,d*.32)
 slope=np.c_[edge[:,1],-edge[:,0],np.zeros(m)]
 c0=np.array([x,y])
 inset=1-np.minimum(.08,depth*2/np.array([w,h]))
 v=np.vstack([np.c_[pts*inset+c0,[front]*m],np.c_[pts+c0,[front+depth]*m],np.c_[pts+c0,[z+.5*d]*m]])
 normal=np.vstack([slope*(.23,.23,0)+(0,0,-1),slope+(0,0,-.25),slope])
 t=[]
 for i in range(m):
  j=(i+1)%m
  for base in [0,m]:t+=[[base+i,base+i+m,base+j+m],[base+i,base+j+m,base+j]]
 append(v,normal,t,tag)
 for c0,h0 in ((0,-1),(2*m,1)):
  panel=v[c0:c0+m]
  append(panel,[(0,0,h0)]*m,[[0,i,i+1] for i in range(1,m-1)],tag)
def band(x,y,z,w,h,roll,r,tag):
 roundRect(x,y,w,h,roll,lambda x,y:z,r,tag,6)
def dial(x,y,z,r,tag=1,sides=44):
 circle(x,y,r,r,lambda x,y:z,.0022,tag,sides,6)
def screw(x,y,z,r=.0042):
 pipe([(x,y,z+.007),(x,y,z)],r,1,8)
 rect(x,y,z-.0004,r*1.25,r*.25,.00088,0,r*.06)
def slash(x,y,z,r,al,tag):
 t=np.deg2rad(al); d=np.array([np.cos(t),np.sin(t),0])
 p=np.array([x,y,z])+r*d
 pipe([p,p+.0036*d],.00075,tag,5)
def blank(x,y,z,r):
 pipe([(x,y,z+.027),(x,y,z)],r,6,36)
def dash(slot,hall):
 if slot==9:
  if hall:
   rect(.057,.905,.522,.316,.132,.096,0,.017)
   rect(.032,.900,.475,.234,.105,.016,2,.009)
   blank(-.020,.910,.447,.043)
   rect(.071,.918,.462,.061,.058,.020,6,.009)
   for x in [-.073,.138]:
    for y in [.935,.865]:screw(x,y,.460)
   # The game already provides these three toggles in R11Heritage.
   # The cold gallery panel needs its own shafts between the nuts and knobs.
   for j in range(3):
    x=.112+.022*j
    pipe([(x,.876,.465),(x,.890,.448)],.003,1,9)
   return
  # Copper bezel around the live slip meter. Do not obscure the 71.8 mm display.
  dial(-.020,.910,.4473,.0404,3)
  dial(-.020,.910,.454,.045,0)
  for a in range(-33,218,18):slash(-.020,.910,.445,.038,a,4 if a>166 else 1)
  band(.071,.918,.4512,.055,.053,.006,.00195,2)
  band(.033,.900,.467,.235,.106,.009,.00205,3)
  # One recessed bridge connects all three switches to the backing plate.
  rect(.134,.889,.473,.065,.037,.018,2,.004)
  for j in range(3):
   x=.112+.022*j
   pipe([(x,.876,.471),(x,.878,.461)],.0071,0,12)
   pipe([(x,.889,.449),(x,.892,.446)],.0049,3,10)
   rect(x,.902,.466,.011,.0035,.002,8+j,.0008)
  rect(.041,.964,.502,.265,.013,.084,0,.004)
  pipe([(-.084,.965,.459),(.163,.965,.459)],.0017,3)
 elif slot==10:
  if hall:
   rect(.099,.947,.556,.202,.104,.118,7,.021)
   rect(.092,.951,.498,.167,.077,.022,6,.012)
   for k in range(3):rect(.023+k*.044,.883,.490,.028,.017,.022,5 if not k else 2,.004)
   return
  # Hooded lap screen with twelve recessed shift lamps and three membrane keys.
  band(.092,.951,.4865,.157,.072,.009,.00245,1)
  rect(.092,.997,.501,.192,.019,.072,7,.005)
  rect(.092,.999,.466,.163,.013,.006,0,.004)
  for j in range(12):
   rect(.02325+.0125*j,.999,.462,.009,.0058,.003,8+j,.0015)
  # Wrap a deep key tray into the bottom of the upper housing. Each
  # key penetrates the tray face by 10 mm and retains its raised legend.
  rect(.067,.886,.512,.139,.042,.044,0,.007)
  rect(.067,.865,.507,.133,.007,.039,2,.002)
  for k in range(3):
   x=.023+.044*k
   band(x,.883,.479,.025,.014,.004,.0013,5 if not k else 2)
   for j in range(k+1):
    rect(x+(j-k*.5)*.004,.883,.478,.0017,.006,.0018,0 if not k else 1,.00045)
  for x in [.003,.180]:screw(x,.955,.494,.005)
  pipe([(-.002,.985,.504),(-.002,.952,.501),(.001,.903,.502)],.002,5)
  rect(.092,.902,.499,.134,.009,.01,2,.002)
 elif slot==11:
  if hall:
   rect(.008,1.081,.653,.330,.163,.090,7,.024)
   rect(.011,1.084,.606,.270,.118,.018,0,.017)
   blank(-.026,1.088,.573,.053)
   rect(.072,1.086,.592,.067,.085,.020,6,.011)
   return
  # Grade dial with a brass bezel, reference studs and a recessed gear surround.
  dial(-.026,1.088,.574,.0495,3)
  for a in range(35,150,15):slash(-.026,1.088,.5715,.047,a,1)
  band(.072,1.092,.5818,.056,.059,.008,.0025,2)
  # Guard anchored through the two existing dashboard uprights.
  for x in [-.129,.151]:
   pipe([(x,1.022,.619),(x,1.022,.572),(x,1.037,.558),(x,1.118,.558),(x,1.134,.574),(x,1.134,.619)],.0075,1,8)
   pipe([(x,1.043,.558),(x,1.113,.558)],.010,0,12)
   for y in np.linspace(1.048,1.108,7):
    pipe([(x,y-.0015,.558),(x,y+.0015,.558)],.0105,7,10)
  rect(.012,1.154,.610,.229,.013,.069,7,.005)
  for j in range(3):
   rect(.057+j*.014,1.051,.582,.010,.0049,.004,8+j,.001)
records=[]
for slot in (9,10,11):
 points=[];normals=[];materials=[];faces=[]
 dash(slot,False)
 nv,nt=len(points),len(faces)
 dash(slot,True)
 print('slot',slot,'driver',nv,nt,'display',len(points),len(faces))
 v=np.zeros(len(points),dtype=[('p','<f4',3),('n','i1',3),('tag','u1')])
 v['p']=points;v['n']=np.rint(np.array(normals)*127);v['tag']=materials
 F=np.array(faces)
 assert F.max()<65535 and np.isfinite(v['p']).all() and F[:nt].max()<nv
 A,B,D=v['p'][F].transpose(1,0,2)
 assert np.all((np.cross(B-A,D-A)*v['n'][F].astype(float).sum(1)).sum(1)>0)
 records.append(struct.pack('<IIII',len(v),F.size,nv,3*nt)+v.tobytes()+F.astype('<u2').tobytes())
path=Path(sys.argv[1])
blob=b'R177'+np.cumsum([20]+list(map(len,records))).astype('<u4').tobytes()+b''.join(records)
if '--write' in sys.argv:path.write_bytes(blob)
assert path.read_bytes()==blob
print('R177Dial',len(blob),hashlib.sha256(blob).hexdigest())
