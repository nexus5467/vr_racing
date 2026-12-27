"""R14.36. Rebuild stand-space PG86, S34 and GMS detail from measured Probe151 frames."""
import numpy as np,struct,sys,hashlib,math
from pathlib import Path

def meshes(path):
 with path.open('rb') as f:
  while True:
   b=f.read(4)
   if not b:return
   key=f.read(int.from_bytes(b,'little')).decode()
   n,m=struct.unpack('<2I',f.read(8))
   v=np.fromfile(f,'<f4',3*n).reshape(n,3).astype(float)
   t=np.fromfile(f,'<i4',m).reshape(-1,3)
   yield key,(v,t)
def cast(p,t,u,v,axis=2,high=True):
 tri=p[t].astype(float)
 j,k=[i for i in range(3) if i!=axis]
 A,B,D=tri.transpose(1,0,2)
 M=np.stack(((B-A)[:,[j,k]],(D-A)[:,[j,k]]),axis=2)
 keep=abs(np.linalg.det(M))>1e-12
 M=np.linalg.inv(M[keep]);A=A[keep];B=B[keep];D=D[keep]
 w=np.einsum('nij,knj->kni',M,np.c_[u,v][:,None,:]-A[None,:][:,:,[j,k]])
 ok=(w.min(axis=2)>=-1.e-5)&(w.sum(axis=2)<=1+1.e-5)
 X=A[:,axis]+w[:,:,0]*(B-A)[:,axis]+w[:,:,1]*(D-A)[:,axis]
 X[~ok]=-np.inf if high else np.inf
 return X.max(1) if high else X.min(1)
def parts(d,keys):
 p=[];t=[];k=0
 for key in keys:
  a,b=d[key]; p.extend(a);t.extend(b+k);k+=len(a)
 return np.array(p),np.array(t)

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
def polishLine(path,r,tag):
 pipe(path,r,tag)
def bolt(x,y,z,r=.005):
 pipe([(x,y,z-.007),(x,y,z+.0018)],r,2,6)
def stations(src,vecs):
 x=np.asarray(vecs)
 z=cast(*src,x[:,0],x[:,1])
 assert np.isfinite(z).all()
 return np.c_[x,z]

def pg86(d):
 bumper=d['PG86_Bumper_F_2']
 # Recessed grille pressed behind the bumper lip, plus vertical supports.
 z=lambda x,y:2.068-.064*abs(x)
 roundRect(0,.592,.622,.078,.012,z,.0045,0)
 for h in [.568,.585,.602,.619]:
  pipe([(x,h,z(x,h)) for x in np.linspace(-.309,.309,9)],.0031,3)
 for x in np.linspace(-.275,.275,9):
  pipe([(x,h,z(x,h)-.0038) for h in [.547,.639]],.0034,0)
 # A tapered lower lip with a fine brushed return.
 for h,r,j in [(.364,.0083,0),(.369,.0023,3)]:
  v=stations(bumper,[(x,h) for x in np.linspace(-.571,.571,35)])
  v[:,2]+=r*.63
  pipe(v,r,j)
 for s in [-1,1]:
  # Two original lower lamps. Keep the end of the outer lens swept back.
  z=lambda x,y:2.0714-.083*(abs(x)-.4506)
  roundRect(s*.504,.593,.113,.087,.008,z,.0031,0)
  for x in np.linspace(.461,.546,6):
   pipe([(s*x,h,z(x,h)+.001) for h in [.555,.631]],.00093,4,5)
  z=lambda x,y:2.0617-.075*(abs(x)-.5734)-1.27*max(0,abs(x)-.627)
  for x in [.57,.626,.675]:
   pipe([(s*x,h,z(x,h)) for h in [.551,.636]],.0027,0)
  for h in [.552,.6347]:
   pipe([(s*x,h,z(x,h)) for x in [.57,.626,.675]],.0032,0)
  for h in [.568,.582,.605,.619]:
   pipe([(s*x,h,z(x,h)+.0007) for x in [.574,.626,.674]],.00084,1,5)
  for x in [.582,.615]:
   bolt(s*x,.562,z(x,0),.0025)
 # Follow the measured outer fender above the static wheel envelope.
 for isfront in (True,False):
  src=parts(d,['PG86_Wing_R','PG86_Bumper_F_2'] if isfront else ['PG86_Body','PG86_Bumper_B_1'])
  centre=1.2605 if isfront else -1.137
  angles=np.radians(np.linspace(26 if isfront else 17,167 if isfront else 155,34))
  h=.415+.379*np.sin(angles);z=centre+.379*np.cos(angles)
  x=cast(*src,h,z,axis=0)
  ids=np.where(x>.744)[0]
  runs=np.split(ids,np.flatnonzero(np.diff(ids)>1)+1)
  for run in runs:
   if len(run)<6:continue
   X=x[run]; X=np.r_[X[0],(X[:-2]+2*X[1:-1]+X[2:])*.25,X[-1]]
   for s in [-1,1]:
    pipe(np.c_[s*(X+.0016),h[run],z[run]],.0052,0,7)
    pipe(np.c_[s*(X+.0059),h[run]+.0021*np.sin(angles[run]),z[run]+.0021*np.cos(angles[run])],.0014,3,5)
 print('PG rolled edges',len(faces))
def lids():
 # Hall only. Preserve the game pop-up lamps and their animation.
 for side in [-1,1]:
  a=np.array([.3528,.7605,1.9854]);b=np.array([.6211,.7605,1.9677])
  c=np.array([.6216,.8381,1.8162]);d=np.array([.3531,.8392,1.8219])
  sign=np.array([side,1,1]);up=np.array([0,.0016,.0013])
  pipe([(v+up)*sign for v in (a,b,c,d)],.00285,0,7,True)
  pipe([v*sign for v in ([.353,.706,2.0046],[.621,.706,1.987])],.0031,3,7)
  for t in [.16,.34,.66,.84]:
   u=(1-t)*a+t*b
   v=(1-t)*d+t*c
   path=[(u+(v-u)*k+up)*sign for k in [.88,.969]]
   pipe(path,.0016,3,5)
def s34(d):
 # Duct and intercooler tubes recessed inside the upper and lower apertures.
 z=lambda x,y:2.225-.049*abs(x)
 for h in np.linspace(.432,.554,10):
  pipe([(x,h,z(x,h)) for x in np.linspace(-.279,.279,7)],.0037,2)
 for x in np.linspace(-.25,.25,6):
  pipe([(x,h,z(x,h)+.0028) for h in [.421,.565]],.0026,0)
 for s in [-1,1]:
  pipe([(s*.287,h,z(.287,h)) for h in [.420,.571]],.0093,3)
  src=d['G34_Body_Glass_Headlight_F_R_']
  P,T=src
  # Actual free perimeter of the curved, single-skin cover.
  edges=np.sort(np.vstack([T[:,[0,1]],T[:,[1,2]],T[:,[2,0]]]),axis=1)
  unique,count=np.unique(edges,axis=0,return_counts=True)
  adjacency={}
  for i,j in unique[count==1]:
   adjacency.setdefault(i,[]).append(j);adjacency.setdefault(j,[]).append(i)
  path=[min(adjacency)]
  while len(path)<len(adjacency):
   choices=[n for n in adjacency[path[-1]] if n not in path]
   if not choices:break
   path.append(choices[0])
  pts=P[path].copy();pts[:,0]*=s;pts[:,2]+=.0013
  if len(path)>10:pipe(pts,.0043,0,7,True)
  # Thin divisions follow the existing twin projectors without blocking them.
  for h in [.721,.729,.737]:
   path=stations(src,[(x,h) for x in np.linspace(.702,.75,7)])
   path[:,0]*=s;path[:,2]+=.001
   pipe(path,.0015,1,5)
  # Round rear optics already emit; the new halo is just a dark retaining ring.
  z=lambda x,y:-2.1557+.30*(abs(x)-.676)+.076*(y-.97)
  circle(s*.676,.970,.095,.096,z,.0052,0,32,8)
  circle(s*.676,.970,.091,.092,lambda x,y:z(x,y)-.0042,.0015,3,32,5)
  # Lower splitter fixings sit on the bumper itself.
  for a in [.127,.264,.4,.51,.603]:
   x=s*a
   z0=cast(*d['G34_Bumper_F_2'],[x],[.322])[0]
   bolt(x,.322,z0+.0008,.0045)

def gms(d):
 # Deep upright vanes set behind the chrome grille.
 for x in np.linspace(-.357,.357,21):
  z=2.155-.075*abs(x)
  pipe([(x,.788,z),(x,1.11,z)],.006,0,6)
 for h in np.linspace(.796,1.08,9):
  pipe([(x,h,2.151-.075*abs(x)) for x in np.linspace(-.365,.365,7)],.0029,3)
 for side in [-1,1]:
  z=lambda x,y:2.1474-.164*(abs(x)-.5169)
  for h in [.877,.036+1]:
   roundRect(side*.5819,h,.134,.113,.014,z,.006,0,8)
   roundRect(side*.5819,h,.128,.107,.012,lambda x,y:z(x,y)+.006,.0023,2)
   for x in np.linspace(.539,.628,5):
    pipe([(side*x,y,z(x,y)+.0011) for y in [h-.045,h+.045]],.0012,1,5)
  # Bumper-mounted recovery eyes, clevis pin and shoulders.
  x=side*.438
  for dX in [-.028,.028]:
   bolt(x+dX,.626,2.222,.013)
   pipe([(x+dX,.610,2.201),(x+dX,.631,2.255)],.016,3,8)
  pipe([(x-.051,.632,2.25),(x+.051,.632,2.25)],.010,2,10)
  path=[(x+.035*np.cos(a),.585+.042*np.sin(a),2.256+.012*np.cos(2*a)) for a in np.arange(22)*2*np.pi/22]
  pipe(path,.009,5,8,True)
  for z in [-1.91,-1.76,-1.585,-.55,-.384]:
   face=cast(*d['GMS_4x4_Body'],[1.131],[z],axis=0)[0]
   if face>.69:
    pipe([(side*(face-.009),1.131,z),(side*(face+.0025),1.131,z)],.009,2,6)

record=[]
for slot,fit in [(9,pg86),(10,s34),(11,gms)]:
 d=dict(meshes(Path(sys.argv[1])/(str(slot)+'.dat')))
 points=[];normals=[];materials=[];faces=[]
 fit(d)
 nv,nt=len(points),len(faces)
 if slot==9:lids()
 print('slot',slot,'race',nv,nt,'hall',len(points),len(faces))
 v=np.zeros(len(points),dtype=[('p','<f4',3),('n','i1',3),('tag','u1')])
 v['p']=points;v['n']=np.rint(np.array(normals)*127);v['tag']=materials
 F=np.array(faces)
 assert F.max()<65535 and np.isfinite(v['p']).all() and F[:nt].max()<nv
 A,B,D=v['p'][F].transpose(1,0,2)
 assert np.all((np.cross(B-A,D-A)*v['n'][F].astype(float).sum(1)).sum(1)>0)
 record.append(struct.pack('<IIII',len(v),F.size,nv,3*nt)+v.tobytes()+F.astype('<u2').tobytes())
path=Path(sys.argv[2])
blob=b'R176'+np.cumsum([20]+list(map(len,record))).astype('<u4').tobytes()+b''.join(record)
if '--write' in sys.argv:path.write_bytes(blob)
assert path.read_bytes()==blob
print('R176CoachData',len(blob),hashlib.sha256(blob).hexdigest())
