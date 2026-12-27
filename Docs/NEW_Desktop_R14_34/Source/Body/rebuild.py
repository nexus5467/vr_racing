"""NEW R14.34 adaptive 812 panels. Run python -B rebuild.py RESOURCES OUTDIR.
SciPy and NumPy only. Original R10Kit geometry stays intact.
"""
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
def zones(raw):
    v,f,o=read(raw);parts=[]
    for idx in range(1,10):
        w,g,o=read(raw,o);parts.append(w[:,:3])
    assert o==len(raw)
    p,N,m=v[:,:3],v[:,3:6],v[:,6];n=len(v)
    lab=connected_components(coo_matrix((np.ones(f.size),(f.ravel(),np.roll(f,1,1).ravel())),shape=(n,n)),directed=False)[1]
    quad,rows,edges,_=pairs(f)
    tri=rows//3
    i,j,k,l=quad.T
    xyz,inv,sizes=np.unique(p,axis=0,return_inverse=True,return_counts=True)
    pinned=sizes[inv.ravel()]!=1
    fn=unit(face(p,f))
    fold=angle(fn[tri[:,0]],fn[tri[:,1]])
    pinned[quad[(fold>20)|(angle(N[i],N[j])>26),:2].ravel()]=1
    pinned[edges.ravel()]=1
    pinned[f[(m[f].max(1)>0)|(dot(fn[:,None],N[f]).min(1)<.77)].ravel()]=1
    dist=cKDTree(np.concatenate(parts[6:9])).query(p)[0]
    pinned|=dist<.0033
    x,y,z=p.T;side=np.abs(x-.014)
    ny=N[:,1];flank=N[:,0]*np.sign(x-.014)
    rho=np.hypot(z-1.356,y-.304)
    front=(lab==11)&(z>1.74)&(y>.217)&(y<.655)&((N[:,2]>.11)|(flank>.34))
    upper=(lab==64)&(ny>.21)&(z>.540)
    wing=np.isin(lab,[11,14,232,16,247])&(side>.742)&(y>.344)&(z>.493)&(z<2.02)&((flank>.14)|(ny>.16))
    arch=wing&(rho<.481)&(y>.345)&(side>.856)
    # A protected ribbon sits over the seam between the lens and painted cover.
    zone=np.select([arch,upper,front,wing],[1,2,3,4],0)
    # The two recessed circular inserts use independent welded components.
    # Keep an unaltered 26 mm radius around both sockets and their returns.
    left=np.linalg.norm(p-[-.641,.492,2.136],axis=1)
    right=np.linalg.norm(p-[.694,.492,2.124],axis=1)
    near=(np.minimum(left,right)<.026)
    pinned[f[near[f].any(1)].ravel()]=1
    pinned|=zone==0
    return v,f,zone,pinned
def flip(v,f,z,pin):
    # Prefer a shorter transverse edge on convex patches whose old diagonal
    # runs across a pair of skinny triangles. Keep the original winding.
    q,links,_,code=pairs(f)
    pair=links//3
    eligible=(~pin[q]).all(1)&(z[q]==z[q[:,0],None]).all(1)
    q=q[eligible];pair=pair[eligible]
    i,j,k,l=q.T
    p,N=v[:,:3],unit(v[:,3:6])
    T=unit(face(p,f))
    x,y=pair.T
    left=np.c_[k,i,l];right=np.c_[l,j,k]
    U,V=unit(face(p,left)),unit(face(p,right))
    qa=shape(p,f)
    prev=np.minimum(qa[x],qa[y])
    nxt=np.minimum(shape(p,left),shape(p,right))
    bend=angle(T[x],T[y])
    twist=angle(U,V)
    proposal=np.minimum(k,l).astype('i8')*200000+np.maximum(k,l)
    good=(nxt>prev+.092)&(nxt>.27)&(bend<8.5)&(twist<bend*1.12+.55)
    good&=(angle(U,T[x])<6.4)&(angle(V,T[y])<6.4)&(angle(N[k],N[l])<16)
    good&=(dot(U,N[left].mean(1))>.83)&(dot(V,N[right].mean(1))>.83)
    good&=~np.isin(proposal,code)
    # Bound displacement at the old diagonal even on nonplanar quads.
    sag=np.abs(dot(p[l]-p[i],T[x]))
    good&=(sag<.00092)&(length(p[k]-p[l])<length(p[i]-p[j])*1.05)
    grade=np.where(good,nxt-prev+.02*(bend-twist),-1.)
    best=np.full(len(f),-1.)
    for part in pair.T:np.maximum.at(best,part,grade)
    candidates=np.flatnonzero(good&(grade==best[x])&(grade==best[y]))
    busy=set();keep=[];keys=set()
    for h in candidates:
        if x[h] in busy or y[h] in busy or proposal[h] in keys:continue
        keep.append(h);busy.update(pair[h]);keys.add(proposal[h])
    ids=np.asarray(keep,dtype=int)
    out=f.copy();out[x[ids]]=left[ids];out[y[ids]]=right[ids]
    return out,len(ids)
def refine(v,f,z,pin,quota):
    q,rows,_,_=pairs(f)
    p,N=v[:,:3],unit(v[:,3:6]);n=len(p)
    a,b,c,d=q.T;tri=rows//3
    valid=(~pin[a])&(~pin[b])&(z[a]==z[b])&(v[q,6].max(1)==0)
    q=q[valid];rows=rows[valid];tri=tri[valid];a,b,c,d=q.T
    e=p[b]-p[a];span=length(e)
    A=face(p,f);fn=unit(A);film=angle(N[a],N[b]);bend=angle(fn[tri[:,0]],fn[tri[:,1]])
    altitude=length(A[tri]).min(1)/span
    # New vertices move along a blend of angle-weighted geometric normals
    # and the original film normals. Keep midpoints on convex patches close
    # to a Hermite estimate, with a narrower envelope at the wheel lip.
    guide=np.zeros_like(N)
    for k in range(3):
        i,j,l=np.roll(f,-k,1).T
        angleWeight=np.arctan2(length(A),dot(p[j]-p[i],p[l]-p[i]))
        np.add.at(guide,i,fn*angleWeight[:,None])
    U=unit(unit(guide)*.76+N*.24)
    direction=unit(U[a]+U[b])
    offset=.125*dot(e,U[b]-U[a])
    limit=np.minimum(np.where(z[a]==1,.00059,.0012),.043*altitude)
    offset=np.clip(offset,-limit,limit)
    stride=np.select([z[a]==1,z[a]==2,z[a]==3],[.0035,.009,.0059],default=.0061)
    valid=(span>stride)&(bend<16)&(film<24)&(altitude>.00065)&(angle(U[a],U[b])<28)
    valid&=(abs(dot(e,direction))<span*.215)
    # Long, specular edges and high-curvature arcs take priority over flat
    # facets. Avoid further splitting a short edge of a very skinny face.
    other=np.minimum.reduce([length(p[a]-p[c]),length(p[b]-p[c]),length(p[a]-p[d]),length(p[b]-p[d])])
    valid&=(span>other*.48)
    priority=span*(1+.30*bend+.18*film)+abs(offset)*185
    select=[]
    for group,amount in enumerate(quota,1):
        candidates=np.flatnonzero(valid&(z[a]==group))
        select.extend(candidates[np.argsort(-priority[candidates],kind='stable')[:amount]])
    select=np.asarray(select,dtype=int)
    ids=rows[select]
    flag=np.full(f.size,-1,dtype=np.int32)
    flag[ids.ravel()]=len(v)+np.arange(len(ids)).repeat(2)
    mid=flag.reshape(f.shape)
    seg=f[:,[0,1,2]]
    mask=(mid>=0)@[1,2,4]
    children=[];source=[]
    for pattern in range(8):
        idx=np.flatnonzero(mask==pattern)
        if not idx.size:continue
        rot=[0,0,1,0,2,2,1,0][pattern]
        I,J,K=np.roll(seg[idx],-rot,1).T;P,Q,R=np.roll(mid[idx],-rot,1).T
        if pattern==0:batches=[seg[idx]]
        elif pattern==7:batches=[np.c_[I,P,R],np.c_[P,J,Q],np.c_[R,Q,K],np.c_[P,Q,R]]
        elif pattern in (1,2,4):batches=[np.c_[I,P,K],np.c_[P,J,K]]
        else:batches=[np.c_[I,P,K],np.c_[P,J,Q],np.c_[P,Q,K]]
        children.extend(batches);source.extend([idx]*len(batches))
    out=np.concatenate(children);parent=np.concatenate(source)
    reserved=len(v)
    a=a[select];b=b[select];at=.5*(p[a]+p[b]);delta=direction[select]*offset[select,None]
    midN=unit(N[a]+N[b])
    pos=np.vstack([p,at+delta]);newN=np.vstack([N,midN])
    for _ in range(18):
        triN=unit(face(pos,out))
        bad=(dot(triN,fn[parent])<.988)|(dot(triN,newN[out].mean(1))<=0)
        if not bad.any():break
        subset=np.unique(out[bad]);subset=subset[subset>=reserved]-reserved
        delta[subset]*=.48;pos[reserved+subset]=at[subset]+delta[subset]
    assert not bad.any()
    add=np.c_[pos[reserved:],midN,np.zeros(len(at))]
    expanded=np.vstack([v,add]);regions=np.r_[z,z[a]];fixed=np.r_[pin,np.zeros(len(at),bool)]
    return expanded,out,regions,fixed,at
def fair(v,f,z,pin,driver=False):
    # Fit an intrinsic bending penalty over hinges in the final topology.
    # The gradient of any affine function on the unfolded pair is preserved.
    p,n=v[:,:3],unit(v[:,3:6])
    free=~pin
    A=face(p,f);fn=unit(A)
    quads,rows,_,_=pairs(f)
    take=free[quads].any(1)
    q=quads[take];tri=rows[take]//3
    i,j,k,l=q.T
    dx=p[j]-p[i];lengths=length(dx)
    def base(u):
        r=dot(p[u]-p[i],dx)/lengths**2
        return r,length(p[u]-p[i]-r[:,None]*dx)
    x,h=base(k);y,g=base(l)
    coeff=np.c_[(x-1)/h+(y-1)/g,-x/h-y/g,1/h,1/g]
    theta=angle(fn[tri[:,0]],fn[tri[:,1]])
    turn=np.maximum.reduce([angle(n[i],n[j]),angle(n[i],n[k]),angle(n[i],n[l]),angle(n[j],n[k]),angle(n[j],n[l])])
    wt=smooth(theta,20,9)*smooth(turn,23,11)*smooth(np.maximum(abs(x-.5),abs(y-.5)),3.4,1.34)
    wt*=smooth(np.minimum(h,g),.00033,.0016)*smooth(lengths,.0005,.002)
    act=wt>0;corners=q[act]
    weight=np.minimum(.043,1/length(coeff))*np.sqrt(np.clip(lengths/(h+g),.4,3.4))*wt
    c=(coeff*weight[:,None])[act]
    def matrix(ids,data):
        return coo_matrix((data.ravel(),(np.arange(len(ids)).repeat(ids.shape[1]),ids.ravel())),shape=(len(ids),len(p))).tocsr()
    H=matrix(corners,c)
    base_normal=unit(n[corners].sum(1))
    flux=dot(H@p,base_normal)
    P=matrix(corners,c*dot(n[corners],base_normal[:,None]))[:,free]
    # Preserve thickness and intentional radii on the narrow arch return.
    reg=np.select([z==1,z==2,z==3],[.092,.026,.048],default=.034)
    dist=np.zeros(len(p))
    dist[free]=spsolve((P.T@P+diags(reg[free])).tocsc(),-P.T@flux)
    minL=np.full(len(p),1.)
    for endpoint in (i,j):np.minimum.at(minL,endpoint,lengths)
    cap=np.minimum(minL*.087,np.select([z==1,z==2,z==3],[.00064,.00109,.00092],default=.00126))
    dist=np.clip(dist,-cap,cap);dist[np.abs(dist)<1.e-6]=0
    # Use a denoised vertex-normal guide and a robust gradient term on the
    # paint film. Avoid point-by-point facet normals on curved surfaces.
    quality=length(H@n)
    value=np.where(z[corners[:,0]]==1,.0009,.0042)
    G=diags((1+(quality/value)**2)**(-.42))@H
    visual=free.copy()
    protected=(z[corners]==1).any(1)&(quality>.012)
    visual[corners[protected]]=False
    B=G[:,visual]
    sm=np.select([z==1,z==2,z==3],[.012,.006,.0045],default=.004)
    guide=np.zeros_like(n)
    for k0 in range(3):
        ia,ib,ic=np.roll(f,-k0,axis=1).T
        turn=np.arctan2(length(A),dot(p[ib]-p[ia],p[ic]-p[ia]))
        np.add.at(guide,ia,fn*(turn*smooth(dot(fn,n[ia]),.76,.97))[:,None])
    delta=unit(guide)-n
    gain=np.select([z==1,z==2,z==3],[.019,.192,.18],default=.22)
    delta*= (gain*smooth(length(delta),.54,.24))[:,None]
    dn=np.zeros_like(n)
    dn[visual]=spsolve((B.T@B+diags(sm[visual])).tocsc(),-B.T@(G@n)+(delta*sm[:,None])[visual])
    dn*=np.minimum(1,.061/np.maximum(length(dn),1e-12))[:,None]
    N=unit(n+dn);N[~visual]=v[~visual,3:6]
    for it in range(48):
        pos=(p+n*dist[:,None]).astype('<f4').astype(float)
        D=face(pos,f);facing=dot(unit(D),fn)
        bad=(facing<.995)|(dot(fn,D)<.91*length(A))|(dot(D,N[f].mean(1))<=0)
        if not bad.any():break
        at=np.unique(f[bad])
        ring=np.flatnonzero(np.isin(f,at).any(1))
        dist[np.unique(f[ring])]*=.71
        dist[at]*=.62
        if it>25:
            dist[at]=0;N[at]=v[at,3:6]
    assert not bad.any()
    updated=np.c_[pos,N,v[:,6]].astype('<f4').astype(float)
    assert np.array_equal(updated[pin],v[pin])
    return updated
BUDGETS={'R174Driver':[1150,3100,1250,2200],'R174Studio':[5800,6900,5600,6500]}
def build(raw,key):
    if sha256(raw).hexdigest()!=BASE:raise ValueError("Requires R14.33 kit")
    v,f,z,pin=zones(raw)
    if key=='R174Driver':
        # Spend the smaller driving tier on areas visible from inside and
        # along the upper shoulder. Omit the low splitter and lower apron.
        pin|=((v[:,1]<.508)&(z==3))|((v[:,1]<.465)&(z==1))|((v[:,1]<.436)&(z==4))
    edits=[]
    for _ in range(2):
        f,n=flip(v,f,z,pin);edits.append(n)
    w,t,r,locked,at=refine(v,f,z,pin,BUDGETS[key])
    for _ in range(2):
        t,n=flip(w,t,r,locked);edits.append(n)
    out=fair(w,t,r,locked)
    ref=np.vstack([v[:,:3],at])
    return out,t,r,locked,ref,edits
if __name__=='__main__':
    res,dest=map(Path,sys.argv[1:3])
    if res.resolve()==dest.resolve():raise ValueError('Separate output directory required')
    raw=(res/'R10Kit.bytes').read_bytes()
    dest.mkdir(exist_ok=True,parents=True)
    for key in BUDGETS:
        v,f,z,pin,p,flips=build(raw,key)
        b=pack(v,f)
        print(key,len(v),len(f),flips,len(b),sha256(b).hexdigest(),flush=True)
        (dest/(key+'.bytes')).write_bytes(b)
