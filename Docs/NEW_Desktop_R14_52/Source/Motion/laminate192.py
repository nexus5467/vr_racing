"""Reprofile the existing 812 cut edge while preserving both windscreen faces."""
from form192 import *
src,out=map(Path,sys.argv[1:3])
assert src.resolve()!=out.resolve()
data=(src/'R175CrystalData.bytes').read_bytes()
assert sha256(data).hexdigest()=='b4cbe4cd0e90564e86596c4bc956606c9ffa7a19b65817cfe4f5cdbd54d97282'
_,_,o=read(data); v,t,end=read(data,o)
assert end==len(data) and v.shape==(722,7) and t.shape==(1216,3)
edge=v[442:].reshape(5,56,7)
ex=edge[0,:,:3]
index=cKDTree(v[:221,:3]).query(ex)[1]
assert np.array_equal(ex,v[index,:3])
inside=v[221+index,:3];n=unit(ex-inside)
mm=length(ex-inside)*1000
assert abs(mm-5.25).max()<.00015
# Trace the cut in the tangent plane using the mid-edge normal of the donor shell.
idx=cKDTree(edge[2,:,:3]).query(ex)[1]
assert len(np.unique(idx))==56
axis=edge[2,idx,3:6]; tangent=unit(axis-dot(axis,n)[:,None]*n)
rings=[(0.,0.,.65),(.35,.165,.33),(.79,.247,.08),(2.18,.271,.016),(2.245,.267,-.052),
       (2.625,.248,0.),(3.005,.267,.052),(3.07,.271,-.016),(4.46,.247,-.08),(4.90,.165,-.33),(5.25,0.,-.65)]
groups=[]
for z,d,h in rings:
 p=ex+(inside-ex)*(z/5.25)+tangent*(d/1000)
 norm=unit(tangent*np.sqrt(1-h*h)+n*h)
 groups.append(np.c_[p,norm,np.full(56,5+z/5.25)])
# Reuse the oriented outer edges and split strips in the through-thickness direction.
seg=t[768:824,:2]-442
assert np.array_equal(np.sort(seg[:,0]),np.arange(56))
tri=[t[:768]]
for j in range(len(groups)-1):
 a,b=(seg+442+56*j).T
 tri.extend((np.c_[a,b,b+56],np.c_[a,b+56,a+56]))
w=np.vstack([v[:442],*groups]).astype('f4').astype(float);ft=np.vstack(tri)
assert np.array_equal(w[:442],v[:442]) and np.array_equal(ft[:768],t[:768])
align=dot(unit(face(w[:,:3],ft)),unit(w[ft,3:6].mean(1)))
assert align.min()>0,align.min()
_,ids=np.unique(w[:,:3],axis=0,return_inverse=True)
assert not len(pairs(ids.ravel()[ft])[2])
assert np.max(np.abs(length(w[:,3:6])-1))<1e-5
b=data[:o]+pack(w,ft)
print(json.dumps(dict(vertices=len(w),faces=len(ft),before_faces=len(t),rings=rings,minimum_facing=float(align.min()),minimum_mm=mm.min(),maximum_mm=mm.max(),sha256=sha256(b).hexdigest())))
(out/'R175CrystalData.bytes').write_bytes(b)
