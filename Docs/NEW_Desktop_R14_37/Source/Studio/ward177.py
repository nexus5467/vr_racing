from pathlib import Path
import sys,numpy as np,struct
from scipy.spatial import cKDTree
road=np.loadtxt(sys.argv[2],delimiter=',')
road=road[road[:,0]==0]
tree=cKDTree(road[:,[1,3]])
ward=[]
with open(sys.argv[1],'rb') as b:
 while True:
  x=b.read(12)
  if not x:break
  tag,n,m=struct.unpack('<iii',x)
  a=np.fromfile(b,dtype='<f4',count=n*7).reshape(n,7)
  b.seek(4*m,1)
  if tag!=5:continue
  ids=np.nonzero(np.floor(a[:,6])==26)[0][::4]
  for j in ids:
   p=(a[j,:3]+a[j+2,:3])*.5
   nx,_,nz=a[j,3:6];side=np.array([-nz,0,nx])
   w=abs((a[j,:3]-a[j+2,:3])@side)
   h=abs(a[j,1]-a[j+2,1])
   ward.append([*p,nx,nz,w,h])
w=np.array(ward)
d,i=tree.query(w[:,[0,2]])
print('count',len(w),'min margin',min(d-.5*road[i,4]))
print(np.round(w[:12],3))
print('spacing',np.percentile(np.linalg.norm(np.diff(w[:,:3],axis=0),axis=1),[1,30,50,80,90]))

door=w[w[:,6]<1.86]
normal=door[:,3:5];side=np.stack([-normal[:,1],normal[:,0]],axis=1)
origin=door[:,[0,2]]+side*(door[:,5:6]*.36)
pts=np.vstack([origin+normal*t+side*lr for t in [0,.43,.814,1.25] for lr in [-.064,.064]])
d,i=tree.query(pts)
print('door blades',len(door),'mount height minimum',min(door[:,1]+door[:,6]*.5+.064+1.37-.726),'edge margin min m',min(d-.5*road[i,4]))
assert min(d-.5*road[i,4])>1.3
