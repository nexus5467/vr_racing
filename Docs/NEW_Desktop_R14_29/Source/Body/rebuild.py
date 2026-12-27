"""NEW R14.29. Local C1 fairing and adaptive edge refinement for the 812.
Usage: python rebuild.py OLD_R10Kit.bytes [OUTPUT_R10Kit.bytes] [report.json]
Python 3.11+, NumPy and SciPy. Input is the R14.28 R10Kit.bytes file.
"""
import hashlib,json
import numpy as np,struct,sys
from pathlib import Path
import scipy.sparse as sp
from scipy.sparse.csgraph import connected_components
raw=Path(sys.argv[1]).read_bytes()
nv,ni=struct.unpack_from('<ii',raw)
d=np.frombuffer(raw,'<f4',count=nv*7,offset=8).reshape(nv,7).astype(float)
v,n,z=d[:,:3],d[:,3:6],d[:,6]
f=np.frombuffer(raw,'<i4',count=ni,offset=8+nv*28).reshape(-1,3)
def length(x):return np.sqrt((x*x).sum(-1))
def dot(x,y):return (x*y).sum(-1)
def unit(x):return x/np.maximum(length(x)[...,None],1e-12)
def ang(x,y):return np.rad2deg(np.arccos(np.clip(dot(x,y),-1,1)))
fn=unit(np.cross(v[f[:,1]]-v[f[:,0]],v[f[:,2]]-v[f[:,0]]))
a=np.stack([f,np.roll(f,-1,1),np.roll(f,1,1)],-1).reshape(-1,3)
edges,inv,count=np.unique(np.sort(a[:,:2],axis=1),axis=0,return_counts=True,return_inverse=True)
inv=inv.ravel()
links=np.argsort(inv)[np.cumsum(count)[count==2,None]-[2,1]]
i,j=edges[count==2].T
k,l=a[links,2].T
theta=ang(fn[links[:,0]//3],fn[links[:,1]//3])
span=length(v[i]-v[j])

all_labels=connected_components(sp.coo_matrix((np.ones(len(edges)),(edges[:,0],edges[:,1])),shape=(nv,nv)),directed=False)[1]
aX=np.abs(v[:,0]-.014);Y=v[:,1];Z=v[:,2];outward=n[:,0]*np.sign(v[:,0]-.014)
nose=(Z>1.775)&(Y>.177)&(Y<.66)&((n[:,2]>.04)|(outward>.25))
wing=(Z>.435)&(Z<1.96)&(Y>.343)&(Y<.868)&(aX>.765)&((n[:,1]>.1)|(outward>.14))
rocker=(Z>-.985)&(Z<.945)&(Y>.17)&(Y<.364)&(aX>.775)&((n[:,1]>.04)|(outward>.08))
sets=np.select([nose,wing,rocker],[1,2,3],0)
dtheta=ang(unit(n[i]),unit(n[j]))
locked=np.zeros(nv,bool)
locked[edges[count!=2].ravel()]=1
locked[edges[count==2][(theta>21)|(span<.00014)|(dtheta>25)].ravel()]=1
locked[z>.0001]=1
facing=dot(fn[:,None],n[f])
locked[f[facing<.795]]=1
minL=np.full(nv,np.inf); ln=length(v[edges[:,0]]-v[edges[:,1]])
for t in edges.T:np.minimum.at(minL,t,ln)
pinned=locked|(sets==0)|(minL<.0005)

from scipy.sparse.linalg import spsolve
old=hashlib.sha256(raw).hexdigest()
assert old=='035a4e2d5d3e50bcf2d68a443c6d4e577beb13c1003457feb5d58daa757ad96a'
# The pinned source is indexed by its welded-edge connected components.
# 11 is the main skin, 54/80 the nose mouldings, 8/200 the sills,
# 14/232,12/230 and 16/247 are the paired wing / outlet islands.
# Keep the bonnet, rolled apertures, tiny floating trim, split corners.
# and the closed door / sill cut line out of the displacement solve.
sets[~np.isin(all_labels,[11,54,80,8,200,14,232,12,230,16,247])]=0
low=Y-.223
doorFront=.304-Z-.075*np.clip(1-low*5,0,1)
doorBack=Z+1.01-.17*np.clip(1-low*2.25,0,1)
gate=np.minimum.reduce([abs(low),abs(doorFront),abs(doorBack)])
pinned|=(sets==0)|((gate<.03)&(Y<.45)&(Z<.45))
_,rev,num=np.unique(v,axis=0,return_inverse=True,return_counts=True)
pinned|=num[rev.ravel()]>1
# Freeze the unordered material seams and leave a narrow buffer near
# very sharp folds. No smoothing across opposing faces in close proximity.
keep=locked.copy()
keep[np.unique(f[z[f].max(1)>.0001])]=True
pinned|=keep
# Protect the changeover between jamb, sill and door leaf, even on
# large triangles spanning the shader cut.
for gap in (low,doorFront,doorBack,.291-Z):
    cut=(gap[f].min(1)<=.003)&(gap[f].max(1)>=-.003)&(Z[f].max(1)<.6)
    pinned[f[cut].ravel()]=True
# Keep the body near the headlamp housing and grille stationary.
from scipy.spatial import cKDTree
off=8+nv*28+ni*4
for t0 in range(1,10):
    nn0,ni0=struct.unpack_from('<ii',raw,off)
    if t0 in (7,8,9):
        w=np.frombuffer(raw,dtype='<f4',count=nn0*7,offset=off+8).reshape(-1,7)[:,:3]
        pinned|=np.isfinite(cKDTree(w).query(v,distance_upper_bound=.004)[0])
    off+=8+nn0*28+ni0*4
assert off==len(raw)
normal=unit(n)
cols=np.stack([i,j,k,l],axis=-1)
def flatten(p):
    d=p[j]-p[i]
    def foot(u):
        x=dot(p[u]-p[i],d)/np.maximum(1e-16,dot(d,d))
        return x,np.maximum(length(p[u]-p[i]-d*x[:,None]),1e-9)
    x,h=foot(k);y,g=foot(l)
    return np.stack([(x-1)/h+(y-1)/g,-x/h-y/g,1/h,1/g],-1),x,y,h,g
def ramp(s,a,b):
    t=np.clip((s-a)/(b-a),0,1)
    return t*t*(3-2*t)
coeff,x,y,h,g=flatten(v)
mxang=np.maximum.reduce([ang(normal[i],normal[k]),ang(normal[j],normal[k]),
                       ang(normal[i],normal[l]),ang(normal[j],normal[l]),dtheta])
# Small or extremely skew triangles contribute no stencil.
good=(np.minimum(h,g)>.0005)&(span>.001)&(theta<18)&(mxang<22)
good&=(abs(x)<3.25)&(abs(y)<3.25)&(~pinned[cols].all(1))
good&=~keep[cols].any(1)
quality=(1-ramp(theta,8,18))*(1-ramp(mxang,9,22))
metric=np.clip(np.sqrt(span[good]/(h[good]+g[good])),.46,1.6)
weight=np.minimum(.032,.91/length(coeff[good]))*metric*quality[good]
ii=cols[good].ravel()
jj=np.repeat(np.arange(good.sum()),4)
def stencil(c):return sp.coo_matrix(((weight[:,None]*c).ravel(),(jj,ii)),shape=(good.sum(),nv)).tocsr()
H=stencil(coeff[good])
# Solve only the surface-normal component of vertex displacement.
# Keep normal and surface corrections independent so light rolls over
# the new contour without imprinting the individual triangle normals.
local=unit(normal[cols[good]].sum(1))
P=stencil(coeff[good]*dot(normal[cols[good]],local[:,None]))
free=~pinned
D=P[:,free]
lap=dot(H@v,local)
delta=np.zeros(nv)
delta[free]=spsolve((D.T@D+sp.eye(free.sum())*.115).tocsc(),-D.T@lap)
# World units in metres. Protect thin fillets with an extra local bound.
limit=np.minimum(.00152,minL*.087)
limit[all_labels!=11]*=.79
delta=np.clip(delta,-limit,limit)
delta[abs(delta)<.000002]=0
B=H.T@H
dn=np.zeros_like(n)
dn[free]=spsolve((B[free][:,free]+sp.eye(free.sum())*.245).tocsc(),-(B@normal)[free])
nn=unit(normal+dn*np.minimum(1,.035/np.maximum(length(dn),1e-12))[:,None])
nn[pinned|(length(dn)<1.e-6)]=n[pinned|(length(dn)<1.e-6)]
def vectors(pts,tri):
    a,b,c=pts[tri].transpose(1,0,2)
    return np.cross(b-a,c-a)
def geo(pts,tri):return unit(vectors(pts,tri))
# Backtrack near constrained triangles. Triangles must keep their facing
# and at least 90 percent of their original directed area.
oldcross=vectors(v,f)
for trial in range(12):
    p=(v+normal*delta[:,None]).astype('<f4').astype(float)
    cross=vectors(p,f)
    nf=unit(cross)
    broken=(dot(nf,fn)<np.cos(np.deg2rad(5.0)))|(dot(cross,fn)<length(oldcross)*.9)|(dot(nf,nn[f].mean(1))<0)
    if not broken.any():break
    pins=np.unique(f[broken])
    delta[pins]*=.43
    if trial>=8:
        delta[pins]=0;nn[pins]=n[pins]
assert not broken.any()
# Refine only selected long chords. Score curved edges by the projected
# midpoint displacement of a cubic Hermite interpolant and crease angle.
e=p[j]-p[i]
v0=nn[i];v1=nn[j]
mid=(p[i]+p[j])*.5
lift=.125*(dot(e,v1)[:,None]*v1-dot(e,v0)[:,None]*v0)
navg=unit(v0+v1)
lift=dot(lift,navg)
lim=np.minimum(.00093,.035*np.minimum(h,g))
lift=np.clip(lift,-lim,lim)
pos=(mid+navg*lift[:,None]).astype('<f4').astype(float)
candidate=good&~pinned[k]&~pinned[l]&~pinned[i]&~pinned[j]&(sets[i]==sets[j])&(span>.016)&(abs(lift)>.000037)
candidate&=(np.minimum(h,g)>.0055)&(theta<11)&(dtheta<16)&(np.maximum(abs(x-.5),abs(y-.5))<.78)
risk=(abs(lift)*(.7+np.minimum(theta,5)*.085)*np.minimum(1,span/.05))
# One split per face. Both sides share the exact same midpoint.
used=np.zeros(len(f),bool)
chosen=[]
marks=[]
for group,quota in [(1,214),(2,219),(3,128)]:
    opts=np.flatnonzero(candidate&(sets[i]==group))
    use=0
    for u in opts[np.argsort(-risk[opts],kind='stable')]:
        faces=links[u]//3
        if used[faces].any():continue
        used[faces]=1;chosen.append(u);marks.append(group)
        use+=1
        if use>=quota:break
pick=np.asarray(chosen);marks=np.array(marks)
nnmid=navg[pick]
newxyz=np.vstack([p,pos[pick]])
newn=np.vstack([nn,nnmid]).astype('<f4').astype(float)
newc=np.r_[z,(z[i[pick]]+z[j[pick]])*.5]
parent=links[pick].ravel()//3
t=a[links[pick].ravel()]
newidx=nv+np.arange(len(pick)).repeat(2)
child1=np.column_stack([t[:,0],newidx,t[:,2]])
child2=np.column_stack([newidx,t[:,1],t[:,2]])
newf=f.copy()
newf[parent]=child1
newf=np.vstack([newf,child2]).astype('<i4')
oldparent=np.r_[np.arange(len(f)),parent]
# Normals at virtual edges are re-evaluated on the source normal field.
assert len(newxyz)<65535 and newf.size<=400000
assert newf.max()<len(newxyz)
assert np.array_equal(newxyz[:nv][pinned],v[pinned])
assert np.array_equal(newn[:nv][pinned],n[pinned])
assert np.array_equal(newc[:nv],z)
newfaces=geo(newxyz,newf)
assert (dot(newfaces,fn[oldparent])>.98).all()
assert (dot(newfaces,newn[newf].mean(1))>0).all()
def boundary(tri):
    ed,ct=np.unique(np.sort(np.vstack([tri[:,[0,1]],tri[:,[1,2]],tri[:,[2,0]]]),1),axis=0,return_counts=True)
    assert ct.max()==2
    return ed[ct==1]
assert np.array_equal(boundary(f),boundary(newf))
payload=struct.pack('<ii',len(newxyz),newf.size)+np.c_[newxyz,newn,newc].astype('<f4').tobytes()+newf.tobytes()
tail=raw[8+nv*28+ni*4:]
output=payload+tail
def quality_after(pts,ns):
    c,*_=flatten(pts)
    r=(c[:,:,None]*ns[cols]).sum(1)
    gradient=length(r-dot(r,ns[i])[:,None]*ns[i])
    normals=geo(pts,f)
    bends=ang(normals[links[:,0]//3],normals[links[:,1]//3])
    return gradient,bends
b0,t0=quality_after(v,unit(n));b1,t1=quality_after(p,unit(nn))
stats=dict(input=old,output=hashlib.sha256(output).hexdigest(),other_parts=hashlib.sha256(tail).hexdigest(),
    vertices=[nv,len(newxyz)],triangles=[len(f),len(newf)],bytes=[len(raw),len(output)],
    pinned_vertices=int(pinned.sum()),untouched_open_edges=int(sum(count==1)),new_boundaries=0,
    inverted_faces=0,min_directed_area_ratio=float(np.min(dot(cross,fn)/length(oldcross))))
dp=length(p-v)
for key,region in enumerate(['bumper','fender','sill'],1):
    vm=(sets==key)&(dp>0)
    mask=good&(sets[i]==key)&~pinned[cols].any(1)
    stats[region]=dict(moved_vertices=int(vm.sum()),new_vertices=int(sum(marks==key)),
        displacement_mm_p95_max=np.percentile(dp[vm]*1000,[95,100]).tolist(),
        comparable_stencils=int(mask.sum()),dihedral_p95_deg=[float(np.percentile(q[mask],95)) for q in [t0,t1]],
        normal_gradient_jump_p95_per_m=[float(np.percentile(q[mask],95)) for q in [b0,b1]])
print(json.dumps(stats,indent=2))
if len(sys.argv)>2:Path(sys.argv[2]).write_bytes(output)
if len(sys.argv)>3:Path(sys.argv[3]).write_text(json.dumps(stats,indent=2)+'\n',encoding='utf8')
