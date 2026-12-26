"""NEW R14.18 812 panel refinement. Requires NumPy and SciPy.
Run python body158.py R14.17/R10Kit.bytes output/R10Kit.bytes
All coordinates are in metres. Only the body (0) and projector mounts (8) are changed.
"""
from scipy.sparse import diags
from scipy.sparse.linalg import spsolve
from pathlib import Path
from hashlib import sha256
import struct,argparse
import numpy as np
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components
def dot(a,b):return (a*b).sum(-1)
def length(a):return np.sqrt(dot(a,a))
def unit(a):return a/np.maximum(length(a)[...,None],1e-15)
def ramp(x,a,b):
    t=((x-a)/(b-a)).clip(0,1)
    return t*t*(3-2*t)
def faces(p,t):return np.cross(p[t[:,1]]-p[t[:,0]],p[t[:,2]]-p[t[:,0]])
def labels(t,count):
    return connected_components(coo_matrix((np.ones(t.size),(t.ravel(),np.roll(t,-1,axis=1).ravel())),shape=(count,count)),directed=False)[1]
def read(d):
    n,m=struct.unpack_from('<ii',d)
    a=np.frombuffer(d,'<f4',n*7,8).reshape(-1,7).astype(float)
    t=np.frombuffer(d,'<i4',m,8+n*28).reshape(-1,3).copy()
    return a,t,d[8+n*28+4*m:]
def pack(a,t):
    assert len(a)<65536 and t.size<400000 and np.isfinite(a).all() and t.min()>=0 and t.max()<len(a)
    assert abs(length(a[:,3:6])-1).max()<2e-5
    return struct.pack('<ii',len(a),t.size)+a.astype('<f4').tobytes()+t.astype('<i4').tobytes()
def hinges(p,t):
    # Two opposite vertices of each manifold edge, both triangles unfolded
    # into the same plane. H evaluates the jump of the transverse derivative
    # of a linear field, zero for an affine field even with uneven triangles.
    ijk=np.stack([t,np.roll(t,-1,1),np.roll(t,1,1)],-1).reshape(-1,3)
    e,inv,c=np.unique(np.sort(ijk[:,:2],axis=1),axis=0,return_inverse=True,return_counts=True)
    r=np.argsort(inv.ravel())[np.cumsum(c)[c==2,None]-[2,1]]
    i,j=e[c==2].T
    k,m=ijk[r,2].T
    d=p[j]-p[i]
    span=length(d)
    def across(v):
        along=dot(p[v]-p[i],d)/span**2
        return along,length(p[v]-p[i]-d*along[:,None])
    x,h=across(k)
    y,g=across(m)
    cols=np.c_[i,j,k,m]
    weights=np.c_[(x-1)/h+(y-1)/g,-x/h-y/g,1/h,1/g]
    H=coo_matrix((weights.ravel(),(np.arange(len(cols)).repeat(4),cols.ravel())),
                 shape=(len(cols),len(p))).tocsr()
    return e,c,r//3,cols,span,h,g,H

def split(a,t,refine=False):
    # Split only selected shared edges, preserving winding and split normals.
    p=a[:,:3]
    edge=np.stack([t,np.roll(t,-1,1)],2).reshape(-1,2)
    e,k,c=np.unique(np.sort(edge,1),axis=0,return_inverse=True,return_counts=True)
    i,j=e.T
    center=.5*(p[i]+p[j])

    span=length(p[i]-p[j])
    x,y,z=center.T
    normal=a[:,3:6]
    if refine:
        # Spend the remaining index budget on elongated, reflective patches,
        # reserving all aperture and panel boundaries.
        l=labels(t,len(a))
        ok=np.isin(l[i],[2,5,8,11,14,41,54,64,88,118,149,200,210,232])
        turn=length(normal[i]-normal[j])
        eligible=ok&(span>.049)&(y>.23)&(c==2)&(turn<.37)&(a[e,6].max(1)==0)
        score=span*np.minimum(.21,turn+.031)*(1+.35*(y>.61))
        active=np.flatnonzero(eligible)
        select=np.zeros(len(e),bool)
        select[active[np.argsort(-score[active],kind='stable')[:1330]]]=True
    else:
        select=(abs(abs(x)-.90)<.057)&(abs(y-.83)<.05)&(abs(z-.283)<.13)&(span>.033)
    v=a[e[select]].mean(1)
    v[:,3:6]=unit(v[:,3:6])
    tag=np.full(len(e),-1)
    tag[select]=len(a)+np.arange(len(v))
    ids=tag[k.ravel()].reshape(-1,3);out=[]
    for z in range(8):
        keep=((ids>=0)@[1,2,4])==z
        if not np.any(keep):continue
        if z==0:out.append(t[keep]);continue
        rot={1:0,2:1,4:2,3:0,6:1,5:2,7:0}[z]
        u,v0,w=np.roll(t[keep],-rot,axis=1).T;A,B,C=np.roll(ids[keep],-rot,axis=1).T
        if z==7:out.extend([np.c_[u,A,C],np.c_[A,v0,B],np.c_[C,B,w],np.c_[A,B,C]])
        elif z in (1,2,4):out.extend([np.c_[u,A,w],np.c_[A,v0,w]])
        else:out.extend([np.c_[u,A,w],np.c_[v0,B,A],np.c_[A,B,w]])
    return np.vstack([a,v]),np.vstack(out)

def shoulder(p,old=False):
    # Coax the 19 mm shelf below the belt into a rising tangent. Preserve
    # lateral dimensions, glass mount, door hinge and shader cut coordinates.
    x,y,z=p.T
    shift=(x>0)*.016
    u=abs(x)-.892-.017*(x>0)
    mid=.831-.097*(z+shift-.291)
    return (-.00285*np.tanh(u/.011) if old else -.00315*np.tanh(u/.012))*ramp(abs(u),.043,.019)*ramp(abs(y-mid),.038,.012)*ramp(z+shift,.102,.23)*ramp(z+shift,.435,.344)
def remesh(a,t):
    # Undo only the previous belt rise. Subdivide in its original rest frame.
    base=a[:,:3].copy()
    # Sixteen crease vertices were damped by the previous bake's
    # foldover guard; use their exact previous iteration counts.
    gain=np.ones(len(a))
    gain[[2914,2918,2958,2963,2969,2975,2980,2990,25474,25511,25528,25573,47839,47840,47841,56615]]=.62**np.array([2,4,2,2,1,4,2,2,2,1,2,1,4,4,3,2])
    for _ in range(12):
        a[:,1]=base[:,1]-shoulder(a[:,:3],True)*gain
    for _ in range(4):a,t=split(a,t)
    p=a[:,:3];n=a[:,3:6]
    prior=faces(p,t)
    dy=shoulder(p)
    p[:,1]+=dy
    # Tight seam triangles should retain the rest orientation.
    _,shared=np.unique(p,axis=0,return_inverse=True)
    for _ in range(32):
        area=faces(p,t)
        bad=(dot(area,prior)<.12*dot(prior,prior))|(dot(area,n[t].mean(1))<1e-12)
        if not bad.any():break
        sel=np.isin(shared.ravel(),shared.ravel()[t[bad].ravel()])
        p[sel,1]-=.38*dy[sel]
        dy[sel]*=.62
    assert (dot(faces(p,t),prior)>0).all()
    a,t=split(a,t,True)
    return a,t

def fair(a,t):
    p=a[:,:3];n=a[:,3:6]
    lab=labels(t,len(a))
    e,c,f,q,span,h,g,H=hinges(p,t)
    raw=faces(p,t);fn=unit(raw)
    align=dot(fn,n[t].mean(1))
    print('initial',len(a),len(t),'reverse',sum(align<0))
    panels={'hood':[64,73],'front wing':[11,14,232,39,204],'door':[8,200],
            'rear quarter':[2,149,5,210,88,118],'bumpers':[41,54,80,38,202]}
    skin=np.isin(lab,sum(panels.values(),[]))&(a[:,6]==0)&(p[:,1]>.166)
    skin[t[align<.55]]=False
    quality=ramp(dot(fn[f[:,0]],fn[f[:,1]]),.82,.966)
    quality*=ramp(align[f].min(1),.58,.91)
    quality*=ramp(dot(n[q],n[q].mean(1)[:,None]).min(1),.85,.98)*skin[q].all(1)
    # Bilateral weight on the two faces, not on Euclidean proximity.
    # Suppress short-lived slope reversals but retain large stamped folds.
    scale=np.select([np.isin(lab,[8,200]),lab==64,lab==11],[.058,.046,.044],default=.05)
    old=length(H@n)
    weight=quality*scale[q[:,0]]**4*span/np.maximum(.01,g+h)
    weight*=np.maximum(.07,np.minimum(1,3.7/np.maximum(.001,old)))
    K=H.T@diags(weight)@H
    on=K.diagonal()>0
    mass=np.bincount(t.ravel(),length(raw).repeat(3)/6)
    anchor=np.maximum(mass,.000025)
    seam=np.zeros(len(p),bool)
    seam[e[c!=2].ravel()]=True
    anchor[seam]=np.maximum(.0009,anchor[seam]*4)
    # Preserve tangent continuity at previously paired door seams.
    oldjoin=(abs(p[:,0])>.77)&((abs(p[:,2]-.407)<.055)|((p[:,2]<-.60)&(p[:,2]>-.94)))
    anchor[oldjoin]*=5
    def solve(field,mask,w):
        ids=np.flatnonzero(mask&on)
        result=np.zeros_like(field)
        A=K[ids][:,ids]*w+diags(anchor[ids])
        result[ids]=spsolve(A,-w*(K[ids]@field))
        return result
    turn=solve(n,skin,1)
    turn[oldjoin&seam]=0
    new=n.copy()
    clipped=np.minimum(1,.104/np.maximum(length(turn),1e-10))
    new[on]=unit(n+turn*clipped[:,None])[on]
    # Project the shape correction onto the panel normal, limiting the
    # displacement by incident heights on near-degenerate trim triangles.
    _,idx,count=np.unique(p,axis=0,return_inverse=True,return_counts=True)
    fixed=seam|~skin|(count[idx.ravel()]>1)
    fixed[q[dot(fn[f[:,0]],fn[f[:,1]])<.961,:2]]=True
    fixed|=(abs(p[:,2]-.295)<.11)&(p[:,1]>.781)&(abs(p[:,0])>.768)
    altitude=length(raw)[:,None]/length(p[np.roll(t,-1,1)]-p[np.roll(t,1,1)])
    cap=np.full(len(p),.00125)
    np.minimum.at(cap,t,.044*altitude)
    shift=dot(solve(p,~fixed,.043),n).clip(-cap,cap)
    pos=p+shift[:,None]*n
    area=faces(pos,t)
    assert np.min(dot(raw,area))>0 and np.min(dot(area,new[t].mean(1)))>0
    after=length(hinges(pos,t)[-1]@new)
    print('Solver diagnostics on the subdivided rest topology (not the original file)')
    for name,parts in panels.items():
        ok=np.isin(lab[q[:,0]],parts)&(quality>.5)&(np.minimum(h,g)>.001)
        print(name,sum(ok),'p90',round(np.percentile(old[ok],90),3),'->',round(np.percentile(after[ok],90),3))
    print('position edits',sum(abs(shift)>1e-6),'max mm',round(abs(shift).max()*1000,4),'normal changes',sum(length(n-new)>1.e-5))
    a[:,:3]=pos;a[:,3:6]=new
    return a,t

def projector(rest):
    # Recess the two previous 812 mounting barrels into their original
    # bores. Keep the outermost ring seated, with the new optical stack
    # occupying the first 17 mm ahead of the mounting shoulder.
    chunk=rest
    for j in range(1,8):
        _,_,chunk=read(chunk)
    a,t,tail=read(chunk)
    v,idx=np.unique(a[:,:3].round(6),axis=0,return_inverse=True)
    ix=idx.ravel()[t]
    lab=labels(ix,len(v))[ix[:,0]]
    for s in (-1,1):
        center=np.array([24+s*730,649,1906-7*s])
        axis=unit(np.array([.163*s,.151,1]))
        dv=v*1000-center;h=dv@axis;r=length(dv-h[:,None]*axis)
        selected=[k for k in np.unique(lab) if (lab==k).sum()==768 and r[ix[lab==k]].max()<67]
        assert len(selected)==1
        ids=np.unique(t[lab==selected[0]])
        point=a[ids,:3]*1000-center
        height=point@axis
        a[ids,:3]-=axis*(.375*(height+47)*.001)[:,None]
        normal=a[ids,3:6]
        a[ids,3:6]=unit(normal+.60*dot(normal,axis)[:,None]*axis)
    return rest[:-len(chunk)]+pack(a,t)+tail

def bake(data):
    if sha256(data).hexdigest()!='d1911f119a52122695aab7778f7faebec56c986e075e2ee5107309f1e8ed02d8':
        raise ValueError('Expected original R14.17 R10Kit.bytes')
    a,t,rest=read(data)
    rest=projector(rest)
    out=pack(*fair(*remesh(a,t)))+rest
    v,f,r=read(out)
    assert np.min(dot(faces(v[:,:3],f),v[f,3:6].mean(1)))>0 and r==rest
    print('SHA256',sha256(out).hexdigest())
    return out
if __name__=='__main__':
    cli=argparse.ArgumentParser(description=__doc__)
    cli.add_argument('source',type=Path)
    cli.add_argument('output',type=Path)
    args=cli.parse_args()
    if args.output.exists() and args.output.samefile(args.source):
        cli.error('Keep the input intact. Pick a separate output file.')
    data=bake(args.source.read_bytes())
    args.output.parent.mkdir(parents=True,exist_ok=True)
    args.output.write_bytes(data)
