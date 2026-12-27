"""NEW R14.33. Offline tangent-consistent panels for R10Kit's 812.
Usage: python contours.py RESOURCE_FOLDER [--write OUTPUT | --restore OUTPUT]
Only an explicit new destination is written. The shader channels, triangle
order, 16-bit vertex limit, apertures and nine secondary meshes are invariant.
"""
from pathlib import Path
import numpy as np
from scipy.sparse import coo_matrix,diags,vstack
from scipy.sparse.csgraph import connected_components
from scipy.sparse.linalg import spsolve
from scipy.spatial import cKDTree
from hashlib import sha256
import gzip
import struct,sys
BASE="a3d3591f9a4c05ad94195c57a4aeff86472a4b1ed4806809bc1e1342e6acbd46"
def parse(raw):
    parts=[];o=0
    for k in range(10):
        nv,ni=struct.unpack_from("<ii",raw,o)
        assert 2<nv<65536 and 2<ni<=400000 and ni%3==0
        a=np.frombuffer(raw,"<f4",nv*7,o+8).reshape(nv,7).astype(float)
        t=np.frombuffer(raw,"<i4",ni,o+8+nv*28).reshape(-1,3)
        assert np.isfinite(a).all() and t.min()>=0 and t.max()<nv
        parts.append((a,t));o+=8+28*nv+4*ni
    assert len(raw)==o
    return parts
def length(v):return np.linalg.norm(v,axis=-1)
def normals(v):return v/np.maximum(length(v)[...,None],1.e-15)
def dot(a,b):return np.einsum("...j,...j->...",a,b)
def angles(a,b):return np.rad2deg(np.arccos(np.clip(dot(a,b),-1.,1.)))
def cross(p,t):
    a,b,c=p[t].transpose(1,0,2)
    return np.cross(b-a,c-a)
def smooth(t,a,b):
    u=((t-a)/(b-a)).clip(0,1)
    return u*u*(3-2*u)
def patch(raw):
    assert sha256(raw).hexdigest()==BASE
    source=parse(raw)
    v,t=source[0]
    p,N,u=v[:,:3],normals(v[:,3:6]),v[:,6]
    n=len(v)
    corner=np.stack([t,np.roll(t,-1,1),np.roll(t,1,1)],-1).reshape(-1,3)
    edges,inv,cnt=np.unique(np.sort(corner[:,:2],axis=1),axis=0,return_counts=True,return_inverse=True)
    assert cnt.max()==2
    a,b=edges.T
    lab=connected_components(coo_matrix((np.ones(len(a)),(a,b)),shape=(n,n)),directed=False)[1]
    links=np.argsort(inv.ravel())[np.cumsum(cnt)[cnt==2,None]-[2,1]]
    q=np.c_[edges[cnt==2],corner[links,2]]
    i,j,k,l=q.T;tri=links//3
    area=cross(p,t);fn=normals(area)
    dihedral=angles(fn[tri[:,0]],fn[tri[:,1]])
    turn=angles(N[i],N[j])
    d=p[j]-p[i];span=length(d)
    shortest=np.full(n,np.inf)
    for idx in (a,b):np.minimum.at(shortest,idx,length(p[a]-p[b]))
    _,inv,groups=np.unique(p,axis=0,return_inverse=True,return_counts=True)
    lock=groups[inv.ravel()]!=1
    lock[edges[cnt!=2].ravel()]=1
    lock[q[(dihedral>22)|(turn>24),:2].ravel()]=1
    lock[t[u[t].max(1)>0].ravel()]=1
    lock[t[dot(fn[:,None],N[t]).min(1)<.84].ravel()]=1
    lock|=shortest<.00021
    # Pick the visible return instead of moving the cassette or its reveals.
    lampDist=cKDTree(source[8][0][:,:3]).query(p)[0]
    linerDist=cKDTree(source[7][0][:,:3]).query(p)[0]
    x,y,z=p.T;X=abs(x-.014)
    flank=np.sign(x-.014)*N[:,0]
    rho=np.hypot(z-1.356,y-.304)
    hood=(lab==64)&(N[:,1]>.18)&(z>.563)
    side=np.isin(lab,[11,14,232,16,247])&(X>.742)&(y>.343)&(z>.500)&(z<2.017)&((flank>.18)|(N[:,1]>.21))
    arch=side&(rho<.468)&(y>.358)&(X>.854)
    lamp=(lampDist<.100)&((lab==11)|hood|np.isin(lab,[79,159,74,163]))&(z>1.55)&(y>.494)
    # The two thin painted tongues inside the lamp overlap the cassette
    # at its lower return. Keep both intact including their original normals.
    lock|=np.isin(lab,[79,159])
    zone=np.select([lamp,arch,hood,side],[1,2,3,4],default=0)
    lock|=(lampDist<.0026)|(linerDist<.0028)|(zone==0)
    free=~lock
    # A crease-aware transverse derivative of a linear field on two
    # adjacent triangles unfolded into a shared plane. Nonuniform meshes
    # need projected edge feet rather than an unweighted vertex average.
    def offset(id):
        u=dot(p[id]-p[i],d)/span**2
        return u,length(p[id]-p[i]-d*u[:,None])
    r,h=offset(k);s,g=offset(l)
    stencil=np.c_[(r-1)/h+(s-1)/g,-r/h-s/g,1/h,1/g]
    spread=np.maximum.reduce([turn,angles(N[i],N[k]),angles(N[i],N[l]),angles(N[j],N[k]),angles(N[j],N[l])])
    weight=smooth(spread,24,11)*smooth(dihedral,20,9)*smooth(np.maximum(abs(r-.5),abs(s-.5)),3.6,1.25)
    weight*=smooth(np.minimum(h,g),.00017,.0012)*smooth(span,.00035,.0020)
    active=(weight>0)&free[q].any(1)
    def matrix(pts,coeff):
        rows=np.arange(len(pts)).repeat(pts.shape[1])
        return coo_matrix((coeff.ravel(),(rows,pts.ravel())),shape=(len(pts),n)).tocsr()
    metric=np.minimum(.044,1/length(stencil))*np.sqrt(np.clip(span/(h+g),.4,3.4))
    coef=(stencil*(metric*weight)[:,None])[active]
    H=matrix(q[active],coef)
    # Minimize slope breaks in the reflection field. Higher fidelity at
    # the narrow rolled lip avoids blurring its small radius into the wing.
    band=np.select([lamp,arch,hood],[.003,.0045,.0029],default=.0029)
    prior=H@N
    robust=diags((1+(length(prior)/np.where(zone[q[active,0]]==2,.00049,.0061))**2)**(-.46))
    J=robust@H
    nfree=free.copy()
    rolled=q[active][(zone[q[active,0]]==2)&(length(prior)>.009)]
    nfree[rolled.ravel()]=False
    border=q[active][(zone[q[active]]==2).any(1)&(zone[q[active]]!=2).any(1)]
    nfree[border.ravel()]=False
    A=J[:,nfree]
    dn=np.zeros_like(N)
    # Match the fitted specular normal to the large-scale panel gradient.
    # Weight each incident facet by the angle at this vertex, suppressing
    # slivers and normals crossing a return.
    basis=np.zeros_like(N)
    for k0 in range(3):
        ii,ia,ib=np.roll(t,-k0,1).T
        rayA=p[ia]-p[ii];rayB=p[ib]-p[ii]
        theta=np.arctan2(length(area),dot(rayA,rayB))
        np.add.at(basis,ii,fn*(theta*smooth(dot(fn,N[ii]),.74,.96))[:,None])
    guide=normals(basis)
    align=length(guide-N)
    # The narrow lip is already very smooth, prioritise its continuity.
    gain=np.select([lamp,arch,hood],[.24,.003,.27],default=.21)
    target=(guide-N)*(gain*smooth(align,.53,.28))[:,None]
    dn[nfree]=spsolve((A.T@A+diags(band[nfree])).tocsc(),-A.T@(J@N)+(band[:,None]*target)[nfree])
    cap=np.select([lamp,arch,hood],[.061,.041,.080],default=.069)
    dN=dn*np.minimum(1,cap/np.maximum(length(dn),1e-15))[:,None]
    resolved=normals(N+dN)
    # Fit the skin to its specular field. For an edge of a local quadratic,
    # the average endpoint normal is orthogonal to the secant. Solve that
    # condition in metres, along each old vertex normal. Use a transverse
    # penalty to tame slivers without flattening convex panels.
    M=normals(resolved[i]+resolved[j])
    chord=dot(M,d)
    valid=((zone[i]>0)|(zone[j]>0))&(turn<23)&(dihedral<21)&(span>.0003)&(abs(chord)<span*.20)
    w=(smooth(turn,23,9)*smooth(abs(chord)/span,.20,.053)*np.clip(.022/span,.34,1.8))[valid]
    edge=matrix(q[valid,:2],w[:,None]*np.c_[-dot(N[i],M),dot(N[j],M)][valid])
    mu=normals(N[q[active]].sum(1))
    reg=matrix(q[active],coef*dot(N[q[active]],mu[:,None]))
    B=vstack([edge*.14,reg*2.3],format='csr')[:,free]
    target=np.r_[w*.14*chord[valid],2.3*dot(H@p,mu)]
    damping=np.select([lamp,arch,hood],[.29,.19,.16],default=.15)
    delta=np.zeros(n)
    delta[free]=spsolve((B.T@B+diags(damping[free])).tocsc(),-B.T@target)
    # Protect contact edges, preserve a small error envelope on rolled
    # returns, and fade out the solve at the hidden extremities of the wing.
    limits=np.select([lamp,arch,hood],[.00085,.00095,.00146],default=.00133)
    limits=np.minimum(limits,shortest*.106)*smooth(lampDist,.0026,.010)*smooth(linerDist,.0028,.009)
    delta=np.clip(delta,-limits,limits)
    delta[abs(delta)<1.5e-6]=0
    edited=v.copy()
    edited[free,3:6]=resolved[free]
    edited[length(dN)<.000001,3:6]=v[length(dN)<.000001,3:6]
    for trial in range(46):
        edited[:,:3]=p+delta[:,None]*N
        edited=edited.astype('<f4').astype(float)
        current=cross(edited[:,:3],t)
        bad=(dot(normals(current),fn)<np.cos(np.deg2rad(5)))|(dot(current,fn)<.90*length(area))|(dot(current,edited[t,3:6].mean(1))<=0)
        if not bad.any():break
        step=np.unique(t[bad])
        adjacent=np.flatnonzero(np.isin(t,step).any(1))
        delta[np.unique(t[adjacent])]*=.71
        delta[step]*=.71
        if trial>=32:
            delta[step]=0
            edited[step,3:6]=v[step,3:6]
    assert not bad.any()
    assert np.array_equal(edited[lock],v[lock])
    updated=raw[:8]+edited.astype('<f4').tobytes()+raw[8+28*n:]
    return updated,zone,lock,active,q,H

here=Path(__file__).resolve().parent
def difference(b):
    return np.frombuffer(b,dtype=np.uint8)
def recover(b):
    if sha256(b).hexdigest()==BASE:return b
    packed=gzip.decompress((here/"Contour173.xor.gz").read_bytes())
    basis=bytes(difference(b[:len(packed)])^difference(packed))+b[len(packed):]
    if sha256(basis).hexdigest()!=BASE:
        raise ValueError("Expected the R14.32 or R14.33 812 kit")
    return basis
def save(dest,content):
    with Path(dest).open("xb") as stream:stream.write(content)
if __name__=="__main__":
    import argparse
    parser=argparse.ArgumentParser()
    parser.add_argument("resources",type=Path)
    modes=parser.add_mutually_exclusive_group()
    modes.add_argument("--write",type=Path)
    modes.add_argument("--restore",type=Path)
    args=parser.parse_args()
    raw=recover((args.resources/"R10Kit.bytes").read_bytes())
    if args.restore:
        save(args.restore,raw)
        print("Restored",sha256(raw).hexdigest())
    else:
        result,zone,lock,active,q,H=patch(raw)
        print("Rebuilt",sha256(result).hexdigest())
        if args.write:save(args.write,result)
