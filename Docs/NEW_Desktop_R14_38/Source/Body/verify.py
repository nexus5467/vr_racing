"""Independent NEW R14.38 checks. python -B verify.py PREVIOUS_RESOURCES PATCH_RESOURCES"""
from carve import Path,np,sys,read,pairs,HASH,sha256,length,angle,unit,face,dot,status,json,regions
from optic import parts,frame
src,patch=map(Path,sys.argv[1:3])
common=Path(sys.argv[3]) if len(sys.argv)>3 else src
report={}
def percentile(x,w=None,percent=.95):
 if w is None:return round(float(np.quantile(x,percent)),5)
 s=np.argsort(x);weights=np.cumsum(w[s])
 return round(float(np.interp(weights[-1]*percent,weights,x[s])),5)
for key,digest in HASH.items():
 raw=(src/(key+'.bytes')).read_bytes()
 assert sha256(raw).hexdigest()==digest
 a,F,_=read(raw)
 new=(patch/(key+'.bytes')).read_bytes()
 b,T,end=read(new)
 assert end==len(new) and a.shape==b.shape and np.array_equal(F,T)
 assert np.isfinite(b).all() and np.array_equal(a[:,6],b[:,6])
 assert len(np.unique(T))==len(b) and 65536<=len(b)<=110000 and 354552<=T.size<=622800
 q,rows,boundary,_=pairs(F)
 anchors=np.unique(boundary)
 assert np.array_equal(a[anchors],b[anchors])
 for threshold in (-.0008,.0008):
  assert np.array_equal(status(a)>threshold,status(b)>threshold)
 lab,z,pin=regions(a,F,common)
 assert np.array_equal(a[pin],b[pin])
 seam=(abs(a[:,0])>.589)&((abs(a[:,2]+1.01)<.035)|(abs(a[:,2]-.291)<.035))
 assert np.array_equal(a[seam],b[seam])
 dist=length(a[:,:3]-b[:,:3])*1000
 shift=angle(unit(a[:,3:6]),unit(b[:,3:6]))
 A=face(a[:,:3],F);B=face(b[:,:3],T)
 assert np.min(dot(B,b[T,3:6].mean(1)))>0 and np.max(abs(length(b[:,3:6])-1))<2e-5
 assert np.min(dot(unit(A),unit(B)))>.99499 and np.min(length(B)/length(A))>.9099
 section={'vertices':len(a),'triangles':len(T),'opening_anchors':len(anchors),'seam_region':int(seam.sum()),
 'bytes':len(new),'moved':int(sum(dist>0)),'max_mm':round(float(max(dist)),5),
 'P95_moved_mm':percentile(dist[dist>0]),'normals_changed_over_001deg':int(sum(shift>.01)),
 'P95_changed_normal_deg':percentile(shift[shift>.01]),'max_normal_change_deg':round(float(max(shift)),5),
 'max_face_change_deg':round(float(max(angle(unit(A),unit(B)))),5),'min_area_ratio':round(float(min(length(B)/length(A))),5),
 'sha256':sha256(new).hexdigest()}
 i,j=q[:,:2].T;left,right=(rows//3).T
 old=angle(unit(A[left]),unit(A[right]));fresh=angle(unit(B[left]),unit(B[right]))
 ta=angle(unit(a[i,3:6]),unit(a[j,3:6]));tb=angle(unit(b[i,3:6]),unit(b[j,3:6]))
 size=length(a[i,:3]-a[j,:3])
 weight=length(A[left])+length(A[right])
 x,y,d=((a[i,:3]+a[j,:3])*.5).T
 ok=(size>.001)&(old<18)
 for tag,mask in [('all_surfaces',np.ones(len(i),bool)),('tight_returns',z[i]==1),
                 ('hood_and_deck',z[i]==2),('flank',z[i]==3),('forequarter_bumpers',z[i]==4),
                 ('front',(d>1.8)&(y>.2)&(y<.64)),('rear',(d<-1.93)&(y>.32)&(y<.745))]:
  take=ok&mask
  def compare(values):return [percentile(g[take],weight[take]) for g in values]
  section[tag]={'paired_edges':int(take.sum()),'dihedral_P95_deg':compare([old,fresh]),'film_P95_deg':compare([ta,tb])}
 report[key]=section
high=(patch/'R177Ruby.bytes').read_bytes()
original=(src/'R177Ruby.bytes').read_bytes()
base=(common/'R152TailFit.bytes').read_bytes()
P,T,_=parts(high,True);Q,F,_=parts(original,True);v,f,_=parts(base,True)
assert np.array_equal(P[:len(v)],v) and Q.shape==P.shape and T.shape==F.shape
assert np.ptp(P[T,3],axis=1).max()==0 and np.all(length(face(P[:,:3],T))>0)
assert np.isfinite(P).all() and T.min()>=0 and T.max()<len(P) and len(np.unique(T))==len(P)
def assign(P):
 x=P[:,0]
 return np.select([x<-.662,x<0,x<.627],[1,0,2],3)
for pos,tri in [(P,T),(v,f)]:
 k=assign(pos);assert not np.ptp(k[tri],axis=1).any()
 for n in range(4):
  C,U,V,W=frame(v,n*1961)
  p=pos[k==n,:3]
  r=length((p-C)-dot(p-C,W)[:,None]*W)
  assert r.max()<.06612
  assert set(pos[k==n,3])==({4,5,6,7} if n%2 else {4,5,6,8})
  assert sum(k[tri[:,0]]==n)==len(tri)//4
report['R177Ruby']={'vertices':len(P),'triangles':len(T),'bytes':len(high),'modules':4,
 'triangles_by_family':{str(h):int(sum(P[T[:,0],3]==h)) for h in (4,5,6,7,8)},
 'sha256':sha256(high).hexdigest()}
print(json.dumps(report,indent=2))
