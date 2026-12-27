import numpy as np,struct,pathlib,sys
source=pathlib.Path(sys.argv[1])
wheel=(source/'R155RimData.bytes').read_bytes()
offsets=np.frombuffer(wheel,'<i4',25,4)
def decode(i):
 start=offsets[i]; vn,tn=struct.unpack_from('<II',wheel,start)
 verts=np.frombuffer(wheel,'(3,)<i2,(3,)i1,(4,)u1,u1,u1',count=vn,offset=start+8)
 tris=np.frombuffer(wheel,'<u2',tn,start+8+vn*15).reshape(-1,3)
 return verts,tris

# Rebuild each rotary sheet with fewer longitude samples. Preserve the
# factory cross-section, water cuts, face colour, tread width and centre bore.
import hashlib, csv, io
from scipy.spatial import cKDTree
import fast_simplification as fs
from scipy.sparse import csr_matrix
from scipy.sparse.csgraph import connected_components
dest=pathlib.Path(sys.argv[2])
write='--write' in sys.argv
report=[]
def save(name,dat):
 p=dest/('R174'+name+'.bytes')
 if write:p.write_bytes(dat)
 if p.read_bytes()!=dat:raise ValueError('byte mismatch '+p.name)
 print(p.name,len(dat),hashlib.sha256(dat).hexdigest())
def trim(i,l):
 v,t=decode(i*2); w=v.copy(); remap=np.arange(len(v))
 p=v['f0'].astype(float); radius=np.linalg.norm(p[:,1:],axis=1)
 attrs=np.c_[v['f3'],p[:,0],np.rint(radius*.1),v['f1'][:,0]]
 fields, groups, counts=np.unique(attrs,axis=0,return_inverse=True,return_counts=True)
 for ix in np.where(counts>=36)[0]:
  ids=np.flatnonzero(groups==ix)
  a=np.arctan2(p[ids,2],p[ids,1])
  n=len(np.unique(a))
  if n<36 or n%4:continue
  u=a/(2*np.pi)*n
  if np.abs(np.rint(u)-u).max()>.008:continue
  steps=min(n,44 if l==1 else (24 if fields[ix,0] in (3,4) else 20))
  if n==steps:continue
  angles=np.rint(u).astype(int)%n
  slots=(np.floor(angles*steps/n+.5).astype(int))%steps
  chosen,first=np.unique(slots,return_index=True)
  assert len(first)==steps
  select=ids[first]
  # No floating position drift where the radial material boundaries touch.
  r=round(float(np.mean(radius[ids])),1)
  nv=2*np.pi*chosen/steps
  sn=np.c_[np.cos(nv),np.sin(nv)]
  w['f0'][select,1:]=np.rint(r*sn).astype('<i2')
  radial=np.mean(np.sum(v['f1'][ids,1:]*p[ids,1:],axis=1)/radius[ids])
  w['f1'][select,1:]=np.rint(radial*sn).astype('i1')
  remap[ids]=select[slots]
 tr=remap[t]
 keep=np.all(tr!=np.roll(tr,1,axis=1),axis=1)
 tr=tr[keep]
 used, inv=np.unique(tr,return_inverse=True)
 out=w[used]
 tri=inv.reshape(-1,3)
 original=p[t[keep]]
 new=out['f0'][tri].astype(float)
 area=lambda x:np.cross(x[:,1]-x[:,0],x[:,2]-x[:,0])
 oldface,face=area(original),area(new)
 angle=(oldface*face).sum(axis=1)
 assert (angle<0).sum()==0, (i,l,'flips',int((angle<0).sum()))
 assert np.all(np.linalg.norm(face,axis=1)>0)
 assert np.all((face*out['f1'][tri].mean(axis=1)).sum(axis=1)>0)
 assert np.min(np.linalg.norm(out['f1'],axis=1))>125
 assert len(tri)<len(t)
 assert set(out['f3'])==set(v['f3'])
 delta=abs(radius.max()-np.linalg.norm(out['f0'][:,1:],axis=1).max())
 assert delta<2.1
 report.append(['Rim',i,l,len(v),len(out),len(t),len(tri),round(delta*.01,4)])
 return struct.pack('<II',len(out),tri.size)+out.tobytes()+tri.astype('<u2').tobytes()
entries=[trim(i,l) for l in [1,2] for i in range(12)]
offsets_data=np.cumsum([104]+[len(x) for x in entries]).astype('<u4')
save('Rims',b'R174'+offsets_data.tobytes()+b''.join(entries))

def hull(name,i):
 src=(source/(name+'.bytes')).read_bytes()
 n,t=struct.unpack_from('<II',src)
 at=8+28*n+4*t
 n,t=struct.unpack_from('<II',src,at)
 v=np.frombuffer(src,'<f4',n*7,at+8).reshape(-1,7)
 tri=np.frombuffer(src,'<i4',t,at+8+n*28).reshape(-1,3)
 assert np.all(v[tri,6]==v[tri[:,0:1],6])
 pieces=[];faces=[];count=0
 for tag in np.unique(v[:,6]):
  selected=tri[v[tri[:,0],6]==tag]
  if not len(selected):continue
  used,ind=np.unique(selected,return_inverse=True)
  a=v[used].copy(); b=ind.reshape(-1,3)
  # Simplify within one motion/material group. Keep the distinct wheel
  # channels and preserve even very small light or turn signal tags.
  if tag in (11,13,15,17):
   pieces.append(a);faces.append(b+count);count+=len(a)
   continue
  # Retain complete mirror pods, not isolated extreme vertices.
  if tag in (0,1,23):
   pos0,inv0=np.unique(a[:,:3],axis=0,return_inverse=True)
   A=inv0[b].ravel();B=np.roll(inv0[b],1,axis=1).ravel()
   graph=csr_matrix((np.ones(len(A)),(A,B)),shape=(len(pos0),len(pos0)))
   labels=connected_components(graph,directed=False)[1]
   outer=np.flatnonzero((abs(pos0[:,0])>.84)&(pos0[:,1]>.86)&(abs(pos0[:,2])<.91))
   groups=labels[inv0[b[:,0]]]
   pods=np.intersect1d(labels[outer],np.where(np.bincount(groups)<180)[0])
   keep=np.isin(groups,pods)
   if keep.any() and (~keep).any():
    protect,protected=np.unique(b[keep],return_inverse=True)
    pieces.append(a[protect]);faces.append(protected.reshape(-1,3)+count);count+=len(protect)
    live,lod=np.unique(b[~keep],return_inverse=True)
    a=a[live];b=lod.reshape(-1,3)
  target=max(24,int(len(b)*(.52 if tag in (0,3) else .19 if tag==23 else .39)))
  if len(b)>target+8:
   u,inv=np.unique(a[:,:3],axis=0,return_inverse=True)
   pos,f=fs.simplify(u.astype('f8'),inv[b].astype('i4'),target_count=target,agg=7)
   if len(f)>8:
    nearest=cKDTree(a[:,:3]).query(pos)[1]
    pos=np.clip(pos,a[:,:3].min(axis=0),a[:,:3].max(axis=0))
    a=a[nearest].copy();a[:,:3]=pos
    b=f
  pieces.append(a);faces.append(b+count);count+=len(a)
 result=np.concatenate(pieces).astype('<f4'); triangles=np.concatenate(faces).astype('<i4')
 assert np.isfinite(result).all() and triangles.max()<len(result)
 assert set(result[:,6])==set(v[:,6])
 assert len(triangles)<len(tri)
 distance=np.max(np.abs(np.array([v[:,:3].min(axis=0),v[:,:3].max(axis=0)])-np.array([result[:,:3].min(axis=0),result[:,:3].max(axis=0)])))
 assert distance<.012, (name,distance)
 pts=result[triangles,:3]
 face=np.cross(pts[:,1]-pts[:,0],pts[:,2]-pts[:,0])
 assert np.all(np.linalg.norm(face,axis=1)>1e-12)
 assert np.all(np.linalg.norm(result[:,3:6],axis=1)>.99)
 assert np.all(result[triangles,6]==result[triangles[:,0:1],6])
 for tag in (11,13,15,17):
  assert np.array_equal(result[result[:,6]==tag], v[v[:,6]==tag])
 report.append(['Opponent',i,2,len(v),len(result),len(tri),len(triangles),round(float(distance)*1000,4)])
 return struct.pack('<II',len(result),triangles.size)+result.tobytes()+triangles.tobytes()
for i,n in enumerate(['R162Pack','R163Fastback','R163Rally','R166PG86','R166S34']):
 save('Horizon'+str(i),hull(n,i))
out=io.StringIO(newline='')
w=csv.writer(out,lineterminator='\n')
w.writerow(['part','slot_or_set','level','in_vertices','out_vertices','in_tri','out_tri','radius_or_bounds_delta_mm'])
w.writerows(report)
print(out.getvalue())
csv_path=pathlib.Path(__file__).parent/'Geometry.csv'
if write:csv_path.write_bytes(out.getvalue().encode('utf-8'))
else:assert csv_path.read_text('utf-8-sig')==out.getvalue()
print('Verified 24 wheel records and five full vehicle records.')
