import csv,struct
from pathlib import Path
import numpy as np
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components
def get(i):
 data=Path('shape/%03d.dat'%i).read_bytes()
 n,s=struct.unpack_from('<ii',data);v=np.frombuffer(data,'<f4',count=3*n,offset=8).reshape(-1,3)
 j=8+12*n;fs=[]
 for k in range(s):
  m,=struct.unpack_from('<i',data,j);j+=4;fs.append(np.frombuffer(data,'<i4',count=m,offset=j).reshape(-1,3));j+=4*m
 return v,fs
def components(v,f):
 a,rev=np.unique(np.round(v,5),axis=0,return_inverse=True)
 q=rev.reshape(-1)[f];g=coo_matrix((np.ones(q.size),(q.flatten(),np.roll(q,1,1).flatten())),(len(a),len(a)))
 _,lab=connected_components(g,directed=False);p=lab[q[:,0]]
 for n in np.bincount(p).argsort()[::-1]:
  z=f[p==n]
  if not len(z):break
  yield v[np.unique(z)],z
def fmt(x):return ' '.join('%.4f'%t for t in x)
if __name__=='__main__':
 for ix in [0,2,4,5,6,7,9,11]:
  v,fs=get(ix)
  for i,f in enumerate(fs):
   if len(f)<3:continue
   for j,(pts,z) in enumerate(components(v,f)):
    c=(pts.min(0)+pts.max(0))/2;s=pts.max(0)-pts.min(0)
    if len(z)>9 and (j<2 or (.85<c[1]<1.28 and (abs(c[0])>.83 or abs(c[0])<.21)) or (abs(c[2])>2 and c[0]>.39 and j<13)):
     print(f'{ix:02}/{i:02}/{j:02} {len(z):5}   '+fmt(c)+'     '+fmt(s))
