from pathlib import Path
import numpy as np,sys,json
from scipy.spatial import ConvexHull,cKDTree
from scipy.spatial.transform import Rotation
h=np.load('Contact.npz')['support']
roads=[]
for p in ['right','routeL']:
 t=np.loadtxt(p+'.csv',delimiter=',');roads.extend(t[t[:,0]==5,1:4])
tree=cKDTree(roads)
for p in sys.argv[1:]:
 r=np.loadtxt(p+'_water.csv',delimiter=',',skiprows=1,ndmin=2)
 r=r[r[:,3]>=1]
 q=r[:,None,10:13]+np.einsum('qjk,lk->qlj',Rotation.from_quat(r[:,13:17]).as_matrix(),h)
 margin=tree.query(q.reshape(-1,3))[0].reshape(len(q),-1).min(1)
 surf=2-q[:,:,1].max(1)
 d={'count':len(r),'visibility_samples':int((r[:,4:6].max(1)>180).sum()),'min_distance_to_road_m':round(margin.min(),2),'min_distance_to_surface_m':round(surf.min(),2),'active':np.unique(r[:,3]).tolist(),'calls':int(max(r[:,6]))}
 print(p,d,r[margin.argmin(),1],r[surf.argmin(),1])
 for m in range(500,5200,500):
  v=r[(r[:,1]>=m-250)&(r[:,1]<m+250)]
  if len(v):print(m,len(v),sum(v[:,4:6].max(1)>180),v[:,4:6].max(0),v[v[:,4:6].max(1).argmax(),1])
 for k in [0,1,2]:
  i=(r[:,4+k]>180 if k!=2 else r[:,4:6].max(1)>180)
  d[['escort','main','any'][k]]=[[int(j[0]),int(j[-1])] for j in np.split(r[i,1],np.where(np.diff(r[i,0])>1.5)[0]+1) if len(j)]
 print(d['any'])
 Path(p+'_water.json').write_text(json.dumps(d,indent=2))
