"""Build the 12 exhibition headlamp inserts from the measured apertures."""
from pathlib import Path
import numpy as np, sys, zlib, struct
root=Path(__file__).resolve().parent
source=np.load(root/'apertures.npz',allow_pickle=False)
def get(i):
 prefix=f'head{i}_'
 for key in source.files:
  if key.startswith(prefix):yield source[key]

def unit(x):
 return np.asarray(x)/np.linalg.norm(x)
def basis(i,k):
 n=unit([[.45,1,.65],[0,0,1],[.5,.5,1],[.37,1,.38],[.26,1,1],[.55,1,.65],[.18,1,.48],[.37,1,.38],[.18,1,.48],[.46,0,1],[.56,.5,1],[.16,0,1]][i])
 if i==5 and k<2:n=np.array([0,0,1])
 if i==4 and k==1:n=unit([.32,.33,1])
 u=unit([n[2],0,-n[0]]) if i in [2,5,9,10] else unit(np.cross([0,1,-1] if i in [0,3,4,6,7,8] else [0,1,0],n))
 return np.array([u,np.cross(n,u),n]).T
def lamp(i,k,tri,verts,faces):
 B=basis(i,k)
 t=tri@B
 mid=(t.min((0,1))+t.max((0,1)))*.5
 t-=mid
 s=len(verts)
 def add(x,y,z,kind,uv=None):
  p=np.broadcast_arrays(x,y,z)
  a=np.stack(p,axis=-1).reshape(-1,3)
  u=np.zeros((len(a),2)) if uv is None else np.array(uv).reshape(-1,2)
  n=len(verts)
  verts.extend(np.c_[a,u,np.full(len(a),kind)])
  return np.arange(n,n+len(a)).reshape(p[0].shape)
 def band(l,m):
  faces.extend(np.stack([l[:-1],l[1:],m[:-1]],1))
  faces.extend(np.stack([l[1:],m[1:],m[:-1]],1))
 def eye(x,y,r,l=4,N=28):
  a=2*np.pi*np.arange(N)/N
  uv=np.stack([np.cos(a),np.sin(a)],1)
  def ring(sc,h,c):
   u=uv*sc
   b=add(x+r*u[:,0],y+r*u[:,1],h,c,uv*min(1,sc/.53))
   return np.r_[b,b[0]]
  for c,prof in [(6,[(1,-8),(.97,-2),(.91,1)]),(1,[(.91,1),(.84,2),(.8,.8)]),(l,[(.8,.8),(.73,.8)]),(2,[(.73,.8),(.64,-3),(.51,-6)]),(6,[(.51,-6),(.5,.5)]),(1,[(.5,.5),(.465,.8)]),(3,[(.465,.8),(.41,2.2),(.29,3.9),(.15,4.9),(.0,5.3)])]:
   b=None
   for sc,h in prof:
    f=ring(sc,h,c)
    if b is not None:band(b,f)
    b=f
 def rail(path,w,c=4):
  a=np.array(path,float)
  d=np.r_[0,np.cumsum(np.linalg.norm(np.diff(a,axis=0),axis=1))]
  p=np.arange(0,d[-1],12)
  a=np.stack([np.interp(np.r_[p,d[-1]],d,v) for v in a.T],1)
  m=np.gradient(a,axis=0)[:,::-1]*[-1,1]
  m*=w/np.linalg.norm(m,axis=1,keepdims=True)
  for l,prof in [(1,[(-.8,-4),(-.5,1),(.5,1),(.8,-4)]),(c,[(-.49,1.1),(0,2.4),(.49,1.1)])]:
   b=None
   for x,z in prof:
    f=add(*(a+x*m).T,z,l)
    if b is not None:band(b,f)
    b=f
 if i==0:
  eye(60,-20,45)
  axial=len(verts)-s
  for j in range(7):rail([(72+10*j,82+22*j),(109+9*j,87+22*j)],8,5 if j>4 else 4)
  rail([(-153,-248),(-95,-190),(-48,-107),(-7,-36),(6,-14)],8)
 elif i==1:eye(0,0,62,7 if k else 4,36)
 elif i==2:
  rail([(-455,58),(-285,27),(-88,1),(90,-15),(161,-20),(245,-13),(355,8),(438,40)],7)
  for j in range(4):eye(44+66*j,-38-3*j,18+j,4,20)
  rail([(300,-31),(354,-12),(415,22)],9,5)
 elif i in [3,7]:
  eye(-56,-122,47 if i==3 else 42)
  eye(1,-45,32,4 if i==3 else 7,24)
  rail([(-30,-154),(40,-57),(68,25),(93,118)],9)
  for j in range(4):rail([(33+14*j,30+27*j),(56+10*j,40+27*j)],7,5 if j>1 else 4)
 elif i==4:
  if k:eye(0,0,32,7,20)
  else:
   eye(-9,-18,74,4,36)
   rail([(-33,73),(6,104),(38,102),(63,72)],10,5)
 elif i==5:
  if k<2:eye(0,0,60,7,24)
  else:
   eye(-132,-56,38)
   eye(-26,-57,43)
   rail([(-235,-79),(-115,-109),(0,-104),(110,-78),(187,-20)],8)
   for j in range(5):rail([(83+26*j,-50+9*j),(112+25*j,-12+12*j)],9,5 if j>2 else 4)
 elif i in [6,8]:
  if i==6:eye(0,-24,78,4,36)
  else:
   eye(-8,-53,66)
   eye(7,64,43,7)
  rail([(-58,-117),(-17,-153),(23,-148),(55,-101)],9)
  rail([(-41,122),(-14,145),(20,143),(44,117)],10,5)
 elif i==9:
  eye(-33,0,25,7,20)
  for j in range(4):rail([(4+14*j,-30),(4+14*j,30)],8,7)
 elif i==10:
  eye(-147,-10,44,7)
  eye(-21,-1,51)
  rail([(-207,-53),(-51,-58),(113,-59)],8)
  for j in range(4):rail([(101+22*j,-35),(124+22*j,36)],12,5)
 elif i==11:
  eye(67,80,51,7)
  eye(67,-80,51)
  for j in range(5):rail([(-124+16*j,-65),(-124+16*j,-39)],10,7)
 # Ray intersection in each cover's tangent chart.
 v=np.array(verts[s:])
 xy=v[:,:2]
 h=np.full(len(v),-np.inf)
 for a,b,c in t:
  A=np.column_stack([b-a,c-a])
  if abs(np.linalg.det(A[:2]))<1.e-4:continue
  u=(xy-a[:2])@np.linalg.inv(A[:2]).T
  j=(u.min(1)>=-.0001)&(u.sum(1)<=1.0001)
  h[j]=np.maximum(h[j],a[2]+u[j]@A[2])
 fail=~np.isfinite(h)
 if fail.any():
  raise ValueError(f"Car {i}, cover {k}: {fail.sum()} samples outside original outline")
 if i==0:local=v[:axial,:3].copy()-[60,-20,0]
 v[:,2]+=h+(2 if i in (5,6,8) else 0.0)
 v[:,:3]=(v[:,:3]+mid)@B.T
 if i==0:
  # Match the existing 812 billet surround instead of shearing the lens with the fairing.
  normal=unit([.17,.14,1])
  axis=unit(np.cross([0,1,0],normal))
  v[:axial,:3]=local@np.array([axis,np.cross(normal,axis),normal])+[747,701,1933]
 verts[s:]=list(v)
 if i!=0:
  a=np.unique(t.reshape(-1,3),axis=0,return_inverse=True)
  p,ix=a
  p[:,2]-=2 if i in (5,6,8) else 9 if i!=10 else 22
  faces.extend(ix.reshape(-1,3)+len(verts))
  verts.extend(np.c_[(p+mid)@B.T,np.zeros((len(p),3))])

def markers(i,v,f):
 if i not in (1,6,8):return
 pts=np.array([[660,505,2250],[690,507,2242],[720,509,2232],[750,511,2222],[780,512,2212]] if i==1 else
 [[465,420,2310],[494,421,2298],[523,422,2285],[552,424,2271],[580,425,2257],[608,426,2242],[635,426,2226],[663,427,2210],[690,427,2192]])
 for j,(a,b) in enumerate(zip(pts,pts[1:])):
  h=4 if i==1 else 6
  for w,z,c in [(h+1,1,1),(h,2,5 if j>=len(pts)-2 else 7 if i==1 else 4)]:
   s=len(v)
   for point in (a*.96+b*.04,b*.96+a*.04):
    for y in (-w,0,w):
     v.append([*(point+[z*.38,y,z+int(y==0)]),0,0,c])
   f.extend(np.array([[0,3,1],[1,3,4],[1,4,2],[2,4,5]])+s)
def bake(check=False):
 data=struct.pack('<i',12)
 for i in range(12):
  v=[];f=[]
  covers=list(get(i))
  assert len(covers)==[1,2,1,1,2,3,1,1,1,1,1,1][i]
  for k,t in enumerate(covers):lamp(i,k,t,v,f)
  markers(i,v,f)
  p=np.array(v);t=np.array(f)
  p[:,:3]=np.round(p[:,:3]*10)
  p[:,3:5]=np.round(p[:,3:5]*127)
  p,ix=np.unique(p,axis=0,return_inverse=True)
  t=ix[t]
  t=t[(np.diff(np.sort(t),axis=1)>0).all(1)]
  t=np.vstack([t,t[:,::-1]+len(p)])
  left=p*[-1,1,1,1,1,1]
  if i==0: # The 812 is parked with a small yaw and lateral offset.
   left[:,:3]=np.round(left[:,:3]@np.array([[.999841,.000054,-.017826],[-.000053,1,.000033],[.017826,-.000032,.999841]])+[8.167,1,-.051])
  p=np.vstack([p,left])
  print(i,len(p),len(t))
  assert len(p)<65535 and np.abs(p[:,:3]).max()<32767
  assert t.min()>=0 and t.max()<len(p) and np.all(np.ptp(p[t,5],1)==0)
  a,b,c=p[t,:3].transpose(1,0,2)
  assert np.all(np.any(np.cross(b-a,c-a)!=0,1))
  data+=struct.pack('<ii',len(p),t.size)+b''.join(struct.pack('<hhhbbB',*row) for row in p.astype(int))+t.astype('<u2').tobytes()
 out=Path('R152FrontOptics.bytes')
 if check:
  assert zlib.decompress(out.read_bytes(),wbits=-15)==data
  print('All 12 optical assemblies verified.')
 else:
  out.write_bytes(zlib.compress(data,9,wbits=-15))
if __name__=='__main__':bake('--check' in sys.argv)
