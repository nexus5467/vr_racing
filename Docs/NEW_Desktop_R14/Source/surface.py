from pathlib import Path
import numpy as np,struct
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components
def norm(v):return np.sqrt(np.sum(v*v,axis=-1))
def unit(v):return v/np.maximum(1e-12,norm(v)[...,None])
def ramp(v,a=0,b=1):
 f=np.clip((v-a)/(b-a),0,1)
 return f*f*(3-2*f)
def mesh(data):
 n,m=struct.unpack_from('<ii',data)
 a=np.frombuffer(data,'<f4',n*7,8).reshape(n,7).astype(float)
 t=np.frombuffer(data,'<i4',m,8+n*28).reshape(-1,3).copy()
 return a,t,data[8+n*28+m*4:]
def pack(a,t):
 assert len(a)<=65535 and t.size<=400000 and np.isfinite(a).all() and t.min()>=0 and t.max()<len(a)
 return struct.pack('<ii',len(a),t.size)+a.astype('<f4').tobytes()+t.astype('<i4').tobytes()
def stats(a,t):
 v=a[:,:3];n=a[:,3:6];p=v[t]
 fn=np.cross(p[:,1]-p[:,0],p[:,2]-p[:,0])
 print(len(a),len(t),'collapsed',sum(norm(fn)<1.e-10),'inverted',sum((unit(fn)*n[t].mean(1)).sum(1)<0))
 e=np.unique(np.sort(np.stack([t,np.roll(t,-1,1)],-1).reshape(-1,2),axis=1),axis=0)
 _,l=connected_components(coo_matrix((np.ones(len(e)),e.T),shape=(len(a),len(a))),directed=False)
 for j in np.bincount(l).argsort()[::-1][:13]:
  p=v[l==j]
  print(j,len(p),np.round(p.min(0),3),np.round(p.max(0),3))
if __name__=='__main__':
 a,t,rest=mesh(Path('R13Kit.bytes').read_bytes())
 stats(a,t)
 v=a[:,:3];n=a[:,3:6];r=np.hypot(v[:,1]-.317,v[:,2]-1.3577)
 print('arch center, dist from wheel, x, normal')
 ids=np.flatnonzero((v[:,0]<-.77)&(v[:,1]>.61)&(abs(v[:,2]-1.357)<.008))
 print(np.c_[r[ids],v[ids,0],n[ids]][r[ids].argsort()].round(4)[:26])
