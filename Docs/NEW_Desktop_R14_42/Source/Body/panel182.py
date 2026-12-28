"""NEW R14.42. Python 3 + NumPy/SciPy. python -B panel182.py R1441_RESOURCES OUT_FOLDER [COMMON_RESOURCES]"""
from pathlib import Path
from hashlib import sha256
import json,struct,sys
import numpy as np
from scipy.sparse import coo_matrix,diags
from scipy.sparse.linalg import spsolve
from scipy.sparse.csgraph import connected_components
from scipy.spatial import cKDTree
BASE="7414298f383d9cbf2a7eadbccb01487eb33f6f47ca7d2be480557bae6bc93e83"
def read(raw,offset=0):
    nv,ni=struct.unpack_from('<ii',raw,offset)
    v=np.frombuffer(raw,'<f4',nv*7,offset+8).reshape(nv,7).astype(float)
    f=np.frombuffer(raw,'<i4',ni,offset+8+28*nv).reshape(-1,3).copy()
    return v,f,offset+8+28*nv+4*ni
def pack(v,f):
    return struct.pack('<ii',len(v),f.size)+v.astype('<f4').tobytes()+f.astype('<i4').tobytes()
def dot(a,b):return np.einsum('...j,...j->...',a,b)
def length(a):return np.sqrt(dot(a,a))
def unit(a):return a/np.maximum(length(a)[...,None],1e-15)
def angle(a,b):return np.rad2deg(np.arccos(dot(a,b).clip(-1,1)))
def smooth(s,lo,hi):
    t=((s-lo)/(hi-lo)).clip(0,1)
    return t*t*(3-2*t)
def face(p,t):
    a,b,c=p[t].transpose(1,0,2)
    return np.cross(b-a,c-a)
def shape(p,t):
    a,b,c=p[t].transpose(1,0,2)
    ab=b-a;bc=c-b;ca=a-c
    return np.sqrt(12)*length(np.cross(ab,-ca))/(dot(ab,ab)+dot(bc,bc)+dot(ca,ca))
def pairs(f):
    corners=np.stack([f,np.roll(f,-1,1),np.roll(f,1,1)],-1).reshape(-1,3)
    key=np.minimum(*corners[:,:2].T).astype('i8')*200000+np.maximum(*corners[:,:2].T)
    order=np.argsort(key,kind='stable')
    code,pos,count=np.unique(key[order],return_index=True,return_counts=True)
    assert count.max()==2
    rows=order[pos[count==2,None]+[0,1]]
    base=corners[rows[:,0]];opposite=corners[rows[:,1]]
    assert np.array_equal(base[:,:2],opposite[:,[1,0]])
    quad=np.c_[base,opposite[:,2]]
    return quad,rows,corners[order[pos[count==1]],:2],code
def regions(v,f,res):
 p,N,m=v[:,:3],v[:,3:6],v[:,6]
 lab=connected_components(coo_matrix((np.ones(f.size),(f.ravel(),np.roll(f,1,1).ravel())),shape=(len(v),len(v))),directed=False)[1]
 q,rows,boundary,_=pairs(f)
 fn=unit(face(p,f));i,j=q[:,:2].T
 x,y,z=p.T
 turn=angle(fn[rows[:,0]//3],fn[rows[:,1]//3])
 outward=np.sign(x)*N[:,0]
 # 1. tight radii and mirror shells  2. hood and deck
 # 3. flanks and rear shoulder   4. forequarter and bumper corners
 zones=np.select([
  np.isin(lab,[0,219,13,14,211,224,31,196,46,72,50]),
  np.isin(lab,[56,65,80,110])&(N[:,1]>.17),
  np.isin(lab,[2,5,8,141,192,202])&(abs(x)>.55)&(outward>-.19),
  np.isin(lab,[11,33])&((outward>.04)|(N[:,1]>.1)|(abs(N[:,2])>.29))
 ],[1,2,3,4],0)
 _,inv,cnt=np.unique(p,axis=0,return_inverse=True,return_counts=True)
 pin=cnt[inv.ravel()]!=1
 pin[boundary.ravel()]=True
 pin[q[(turn>19)|(angle(N[i],N[j])>21),:2].ravel()]=True
 pin[f[(m[f].max(1)>0)|(dot(fn[:,None],N[f]).min(1)<.825)].ravel()]=True
 pin|=(zones==0)|(y<.203)|((abs(x)>.56)&(outward<-.24))
 # Preserve the full door reveal including its fades and split thresholds.
 pin|=(abs(x)>.589)&((abs(z+1.01)<.035)|(abs(z-.291)<.035))
 pin|=abs(status(v))<.006
 pin|=(abs(x)<.407)&(y>.546)&(z<-2.075)
 points=[p[zones==0],p[boundary.ravel()]]
 b=(res/'R10Kit.bytes').read_bytes();o=0
 assert sha256(b).hexdigest()==BASE
 for j in range(10):
  w,_,o=read(b,o)
  if j in (1,7,8,9):points.append(w[:,:3])
 points.append(read((res/'R155AeroData.bytes').read_bytes())[0][:,:3])
 pin|=cKDTree(np.vstack(points)).query(p)[0]<.005
 return lab,zones,pin
def status(v):
 x,y,z=v[:,:3].T
 h=np.clip((y-.844)/.206,0,1)
 s=np.clip((y-.864)/.088,0,1)
 g=np.minimum(.304-z-h*.067-.075*np.clip(1-(y-.223)*5,0,1),.291-z-.122*s*s*(3-2*s))
 back=z+1.01-.17*np.clip(1-(y-.223)*2.25,0,1)-.048*h
 return np.minimum.reduce([-x-.639,y-.223,1.015-y,g,back])


HASH={'R174Studio':'531e729beb2eddc31c5b176dceb6955c341276987a4998c3b86112fc1663cc86',
      'R174Driver':'91d439b92cd3f500437c197a0361faddd7ab47647f28c97893a643200f1bfdef'}
names=('door','quarter','rocker','rear_apron')
def cut_intervals(v,t):
    # Conservative range of the two-sided R148 clip field over each face.
    # In particular, the curved trailing edge is not an affine plane.
    lo=v[t,:3].min(1);hi=v[t,:3].max(1)
    x,y,z=lo.T;X,Y,Z=hi.T
    def rise(y):return np.clip((y-.844)/.206,0,1)
    def lead(y):return .075*np.clip(1-(y-.223)*5,0,1)
    def end(y):return .17*np.clip(1-(y-.223)*2.25,0,1)
    low=np.minimum.reduce([-X-.639,y-.223,1.015-Y,.304-Z-.067*rise(Y)-lead(y),
      .291-Z-.122*smooth(Y,.864,.952),z+1.01-end(y)-.048*rise(Y)])
    high=np.minimum.reduce([-x-.639,Y-.223,1.015-y,.304-z-.067*rise(y)-lead(Y),
      .291-z-.122*smooth(y,.864,.952),Z+1.01-end(Y)-.048*rise(y)])
    mirror=(x<-.82)&(Y>.871)&(y<1.037)&(Z>-.083)&(z<.263)
    return low,high,mirror
def shells(v,t,res):
    lab,_,pin=regions(v,t,res)
    p,n=v[:,:3],unit(v[:,3:6]);x,y,z=p.T
    side=abs(x-.014);outside=n[:,0]*np.sign(x-.014)
    aft=np.hypot(y-.326,z+1.353)
    door=np.isin(lab,[8,192])&(side>.767)&(y>.382)&(outside>.13)
    shoulder=np.isin(lab,[2,5,141,202])&(side>.563)&(aft>.647)&(y>.351)&((outside>.04)|(n[:,1]>.15))
    rocker=np.isin(lab,[8,192,14,224,13,211,2,141])&(side>.767)&(y<=.382)&(z>-.934)&(z<.546)&(outside>.09)
    apron=(lab==33)&(z<-1.905)&((n[:,2]<-.12)|(outside>.16))
    zones=np.select([door,shoulder,rocker,apron],[1,2,3,4],0)
    pin|=(zones==0)|(v[:,6]!=0)
    # Lock mirror mounts and both sides of each possible moving cut.
    a,b,mirror=cut_intervals(v,t)
    pin[t[((a<.007)&(b>-.007))|mirror]]=True
    # Also lock the identical cosmetic reveal on the fixed passenger side.
    other=v.copy();other[:,0]*=-1
    a,b,mirror=cut_intervals(other,t)
    pin[t[((a<.007)&(b>-.007))|mirror]]=True
    # Keep the entire forward sweep of the front lip clear. The outside
    # corner of the moving skin can return towards the fender at full yaw.
    pin[t[((z[t]>.149)&(z[t]<.426)).any(1)]]=True
    # Pin the two handles, barrel, lock return and rear park sensors.
    keep=((y>.689)&(y<.839)&(abs(z+.808)<.159)&(side>.814))
    for cx,cy,cz in [(-.667,.588,-2.166),(.642,.588,-2.176),
                      (-.432,.621,-2.265),(.406,.621,-2.272)]:
        keep|=length(p-[cx,cy,cz])<.027
    # Protect the upper lip of each rear cooling exit and diffuser joint.
    keep|=(z<-2.17)&(abs(y-.514)<.016)&(abs(abs(x)-.562)<.122)
    keep|=(abs(z+2.018)<.070)&(abs(y-.479)<.052)&(abs(abs(x)-.841)<.057)
    pin[t[keep[t].any(1)]]=True
    pin|=z<p[:,2].min()+.001
    # Leave the entire R14.41 front quarter and arch correction untouched.
    pin|=(np.isin(lab,[2,5,141,202])&(aft<.647))|(z>.545)
    quad,rows,_,_=pairs(t);base=unit(face(p,t))
    bend=angle(base[rows[:,0]//3],base[rows[:,1]//3])
    pin[quad[bend>12]]=True
    return zones,pin

def diagonals(v,f,z,pin):
    # Change diagonals only on convex, single-material, two-face disks.
    # Match curvature using *both* the faceted surface and paint normals.
    q,rows,_,codes=pairs(f)
    ids=(~pin[q]).all(1)&(z[q]==z[q[:,0],None]).all(1)
    q=q[ids]; left,right=(rows[ids]//3).T
    a,b,c,d=q.T
    new_edge=np.minimum(c,d).astype('i8')*200000+np.maximum(c,d)
    p,n=v[:,:3],unit(v[:,3:6])
    T=unit(face(p,f));w=shape(p,f)
    U=np.c_[c,a,d];V=np.c_[d,b,c]
    s=unit(face(p,U));t=unit(face(p,V))
    # Both proposed triangles must remain front-facing relative to both
    # original triangles and have substantial area in the local plane.
    turn=np.minimum.reduce([dot(T[left],s),dot(T[left],t),dot(T[right],s),dot(T[right],t)])
    match=np.minimum(dot(s,n[U].mean(1)),dot(t,n[V].mean(1)))
    fold=angle(T[left],T[right]); bend=angle(s,t)
    A=length(face(p,f))
    amount=length(face(p,U))/(A[left]+A[right])
    prior=np.minimum(w[left],w[right])
    after=np.minimum(shape(p,U),shape(p,V))
    delta=after-prior
    # A very skew diagonal crossing a highlight is detrimental even if
    # the area of the two faces is large. A shorter normal-space edge
    # tracks the natural contour instead of stepping across it.
    u=angle(n[a],n[b]);r=angle(n[c],n[d])
    eligible=(turn>.9955)&(match>.968)&(fold<9)&(amount>.13)&(amount<.87)
    eligible&=(r<=u+.15)&(r<11)&(after>.295)&(delta>-.007)
    eligible&=(bend<fold+.23)&((delta>.046)|((fold-bend>.30)&(r<u-.50)))
    eligible&=~np.isin(new_edge,codes)
    # No two disks can modify the same triangle. Keep their original
    # external edges including vertex order, material coordinates and IDs.
    merit=delta+.056*(fold-bend)+.014*(u-r)
    priority=np.flatnonzero(eligible)
    used=np.zeros(len(f),bool); taken=set(); sel=[]
    for j in priority[np.argsort(-merit[priority],kind='stable')]:
        if used[left[j]] or used[right[j]] or new_edge[j] in taken:continue
        used[left[j]]=used[right[j]]=True
        taken.add(new_edge[j]);sel.append(j)
    keep=np.array(sel,dtype=int)
    F=f.copy()
    F[left[keep]]=U[keep];F[right[keep]]=V[keep]
    return F

def relax(v,f,z,pin):
    p,n=v[:,:3],unit(v[:,3:6])
    T=unit(face(p,f));free=~pin
    q,rows,_,_=pairs(f)
    ids=free[q].any(1)
    a,b,c,d=q[ids].T;tri=rows[ids]//3
    x=p[b]-p[a];span=length(x)
    fold=angle(T[tri[:,0]],T[tri[:,1]])
    turn=angle(n[a],n[b])
    def triangle(k):
        scale=dot(p[k]-p[a],x)/(span*span)
        return scale,length(p[k]-p[a]-x*scale[:,None])
    u,h=triangle(c);w,g=triangle(d)
    grad=np.c_[(u-1)/h+(w-1)/g,-u/h-w/g,1/h,1/g]
    weight=smooth(fold,17,11)*smooth(turn,18,10)
    weight*=smooth(np.minimum.reduce([h,g,span]),.00025,.0014)
    weight*=smooth(np.maximum(abs(u-.5),abs(w-.5)),2.72,1.15)
    # Constant offsets and locally affine fields do not bend a face pair.
    # Keep the curvature implied by measured endpoint normals rather than
    # minimising absolute bending and flattening the styled radius.
    ids2=weight>.00001
    quad=q[ids][ids2]
    def sparse(cols,data):
        m=len(cols)
        return coo_matrix((data.ravel(),(np.arange(m).repeat(cols.shape[1]),cols.ravel())),shape=(m,len(p))).tocsr()
    coeff=unit(grad[ids2])*weight[ids2,None]*np.sqrt(np.clip(span[ids2]/(h[ids2]+g[ids2]),.33,2.95))[:,None]
    coeff*=(1.+.62*smooth(fold[ids2],2.,5.))[:,None]
    H=sparse(quad,coeff)
    axis=unit(n[quad].sum(1))
    offset=p[quad]-p[quad[:,:2]].mean(1)[:,None]
    target=-.038*np.sum(coeff*dot(offset,n[quad]-axis[:,None]),axis=1)
    residual=dot(H@p,axis)-target
    # Also constrain both tangents of a chord to meet at its midplane.
    # Outlier facets, intentional seams and overhangs have low confidence.
    side=unit(n[a]+n[b])
    bias=dot(x,side)
    edgeWeight=.018*weight*smooth(abs(bias)/span,.17,.035)
    M=sparse(quad,coeff*dot(n[quad],axis[:,None]))[:,free]
    E=sparse(np.c_[a,b],np.c_[-dot(n[a],side),dot(n[b],side)]*edgeWeight[:,None])[:,free]
    k=np.select([z==1,z==2,z==3,z==4],[.033,.033,.024,.023],default=.10)
    disp=np.zeros(len(v))
    disp[free]=spsolve((M.T@M+E.T@E+diags(k[free])).tocsc(),-M.T@residual-E.T@(bias*edgeWeight))
    L=np.full(len(v),1.)
    for part in (a,b):np.minimum.at(L,part,span)
    cap=np.minimum(.056*L,np.select([z==1,z==2,z==3,z==4],[.00060,.00074,.00048,.00061],default=0))
    disp=np.clip(disp,-cap,cap);disp[abs(disp)<.000001]=0.
    # Secondary solve in radians. A high-curvature neighbour can send a
    # corrective displacement through thin triangles into a visible flank.
    # Reweight the upper part of the fold distribution over a few passes,
    # allowing styled creases outside the 10-degree blend to keep their edge.
    pinweight=diags(k[free]);LHS=(M.T@M+E.T@E+pinweight).tocsc()
    rhs=-M.T@residual-E.T@(bias*edgeWeight)
    Graw=grad[ids2]
    residual2=dot(sparse(quad,Graw)@p,axis)
    A2=sparse(quad,Graw*dot(n[quad],axis[:,None]))[:,free]
    w2=.006*weight[ids2]*smooth(fold[ids2],11.,7.)
    w2*=np.clip(np.sqrt(span[ids2]*(g[ids2]+h[ids2]))/.020,.35,2.8)
    # Rocker highlights run parallel to the sill, where oblique triangles
    # expose long folds in reflection. Give these more curvature weight.
    w2*=np.where((z[quad[:,:2]]==3).all(1),2.35,1.)
    for _ in range(5):
        theta=abs(residual2+A2@disp[free])
        act=w2*smooth(theta,.030,.068)
        B2=diags(act)@A2
        # Enforce per-vertex bounds during the solve. A final-only clamp
        # can leave neighbouring unconstrained displacements unmatched.
        K=(LHS+B2.T@B2).tocsr()
        Y=rhs-B2.T@(residual2*act)
        x=disp[free];clip=cap[free]
        speed=.90/np.asarray(abs(K).sum(axis=1)).ravel()
        for step in range(64):
            x=np.clip(x+speed*(Y-K@x),-clip,clip)
        disp[free]=.56*disp[free]+.44*x
    disp[abs(disp)<.000001]=0.
    # Blend the highlight field on the final diagonal layout. Preserve the
    # high-frequency edges separately and freeze all unmodified components.
    smoothness=smooth(length(H@n),.063,.008)
    G=diags(smoothness)@H;B=G[:,free]
    # Penalise abrupt runs of normal change, especially across elongated
    # triangles, limiting the impact on intentional character lines.
    W=np.sqrt(.0028*weight*smooth(turn,14.,8.)*(1+1.5*smooth(turn,2.1,5.)))
    R=sparse(np.c_[a,b],np.c_[-W,W])
    P=R[:,free]
    dn=spsolve((B.T@B+P.T@P+diags(k[free]*.17)).tocsc(),-B.T@(G@n)-P.T@(R@n))
    change=dn*np.minimum(.44,.012/np.maximum(length(dn),1.e-12))[:,None]
    result=v.copy()
    result[free,3:6]=unit(n[free]+change).astype('<f4')
    A=face(p,f)
    for _ in range(40):
        result[:,:3]=(p+n*disp[:,None]).astype('<f4')
        after=face(result[:,:3],f)
        bad=(dot(unit(after),T)<.9975)|(dot(after,T)<.92*length(A))|(dot(after,result[f,3:6].mean(1))<=0)
        if not bad.any():break
        ids=np.unique(f[bad]);disp[ids]*=.44
        if _>14:disp[ids]=0;result[ids,3:6]=v[ids,3:6]
    assert not bad.any()
    return result
def stats(old,v,t,f,z,pin):
    report={}
    mask=(t!=f).any(1)
    delta=length(v[:,:3]-old[:,:3])*1000
    r=angle(unit(v[:,3:6]),unit(old[:,3:6]))
    Q,I,shell,_=pairs(t);Q1,J,edge,_=pairs(f)
    assert np.array_equal(shell,edge)
    assert np.array_equal(old[pin],v[pin]) and not mask[pin[t].any(1)].any()
    assert np.array_equal(old[:,6],v[:,6]) and np.max(abs(length(v[:,3:6])-1))<2e-5
    assert len(np.unique(f))==len(v) and np.isfinite(v).all()
    m=face(old[:,:3],t);n=face(v[:,:3],f)
    assert dot(unit(m),unit(n)).min()>.981
    assert dot(n,v[f,3:6].mean(1)).min()>0
    aa=shape(old[:,:3],t);bb=shape(v[:,:3],f)
    assert (status(old)==status(v))[abs(status(old))<.006].all()
    assert np.array_equal(status(old)>-.0008,status(v)>-.0008)
    assert np.array_equal(status(old)>.0008,status(v)>.0008)
    report.update(vertices=len(v),faces=len(f),joint_anchors=len(np.unique(shell)),max_face_turn_deg=float(angle(unit(m),unit(n)).max()))
    for k,name in enumerate(names,1):
        a=z==k
        b=(z[t[:,0]]==k)&mask
        assert np.any(b)
        report[name]={'edge_swaps':int(b.sum()//2),'vertices_moved':int((a&(delta>0.)).sum()),
                      'median_mm':float(np.median(delta[a&(delta>0)])),'max_mm':float(delta[a].max()),
                      'normal_count_001':int((a&(r>.01)).sum()),
                      'quality_p10_swapped':[float(np.percentile(s[b],10)) for s in (aa,bb)]}
    return report
def make(key,src,common):
    raw=(src/(key+'.bytes')).read_bytes()
    assert sha256(raw).hexdigest()==HASH[key]
    v,t,o=read(raw);assert o==len(raw)
    z,pin=shells(v,t,common)
    f=diagonals(v,t,z,pin)
    out=relax(v,f,z,pin)
    info=stats(v,out,t,f,z,pin)
    blob=pack(out,f)
    assert len(blob)==len(raw) and np.array_equal(read(blob)[0],out)
    info['sha256']=sha256(blob).hexdigest()
    return blob,info
if __name__=='__main__':
    src,dest=map(Path,sys.argv[1:3]);assert src.resolve()!=dest.resolve()
    common=Path(sys.argv[3]) if len(sys.argv)>3 else src
    report={}
    for key in HASH:
        data,report[key]=make(key,src,common)
        (dest/(key+'.bytes')).write_bytes(data)
    print(json.dumps(report,indent=2))
