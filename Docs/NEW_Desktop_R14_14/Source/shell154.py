"""R14.14, match reflections across both door-to-front-wing shut lines.

python shell154.py R10Kit.bytes shell154.bytes [--proof shell154.jpg]
Requires numpy, scipy; optional offline stripe comparison uses Pillow.
Use the unmodified R14.13 kit. Only vertex normals of mesh zero are written.
"""
from pathlib import Path
from hashlib import sha256
import argparse,struct
import numpy as np
from scipy.sparse import coo_matrix, diags, vstack
from scipy.sparse.csgraph import connected_components
from scipy.sparse.linalg import spsolve


SOURCE='e0e16b36d4b82ab37a0fa3c6692221cde9f81e5f78272069f3662528773e2d45'
# Corresponding open half-edge chains selected on the R14.13 exterior.
# Three sections on each side keep the split creases and inner jamb faces
# independent. Vertex numbers are intentionally tied to the source SHA.
CHAINS=[
([3755,3162,2524,1714,1128,816,559],
 [3779,3193,2546,1773,1142,840,590]),
([569,656,767,1808,2810,2906,3113,2877,2723,1860,999],
 [599,690,798,1839,2838,2953,3143,2892,2757,1921,1041]),
([699,867,1086,1455,2173,2640,2933,2946,2966,3278,3500,3526,3560,3848,4125,4380,4659],
 [724,904,1120,1491,2230,2652,2986,2998,3005,3305,3521,3554,3581,3864,4150,4389,4668]),
([24836,25416,26412,26854,27474,27929,28177],
 [24818,25397,26376,26834,27416,27876,28146]),
([28168,28075,27990,26820,25903,25657,25457,25739,26067,26806,27713],
 [28139,28053,27959,26809,25839,25617,25438,25694,26007,26779,27656]),
([28056,27837,27586,27070,26704,26237,25635,25623,25612,25344,25146,25108,25082,24773,24595,24402,24121],
 [28024,27777,27519,27039,26681,26220,25592,25583,25575,25310,25116,25085,25056,24747,24582,24385,24094])]
def dot(x,y):
    return (x*y).sum(-1)

def length(x):
    return np.sqrt(dot(x,x))

def unit(x):
    return x/np.maximum(length(x)[:,None],1e-12)

def ramp(x,a,b):
    x=((x-a)/(b-a)).clip(0,1)
    return x*x*(3-2*x)

def load(data):
    nv,ni=struct.unpack_from('<ii',data)
    assert (nv,ni)==(61810,333129)
    vertex=np.frombuffer(data,'<f4',nv*7,8).reshape(-1,7).astype(float)
    tri=np.frombuffer(data,'<i4',ni,8+nv*28).reshape(-1,3)
    return vertex,tri

def areas(p,t):
    return np.cross(p[t[:,1]]-p[t[:,0]],p[t[:,2]]-p[t[:,0]])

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


def angles(x,y):
    return np.degrees(np.arccos(dot(unit(x),unit(y)).clip(-1,1)))

def chainSamples(p,t,labels,offset):
    # Sample every ~2 mm along each pair of matched exterior edges. For
    # inset checks, move away from the join in +/- Z, intersecting the
    # actual triangles of the specified outward face in YZ projection.
    matrices=[]
    for side in range(2):
        samples=[]
        for pair in CHAINS:
            ch=np.array(pair[side])
            run=(p[pair[0]]+p[pair[1]])*.5
            num=np.maximum(1,np.ceil(length(np.diff(run,axis=0))/.002).astype(int))
            j=np.repeat(np.arange(len(num)),num)
            f=(np.arange(len(j))+.5-np.repeat(np.cumsum(num)-num,num))/num[j]
            wi=np.c_[1-f,f]
            ids=np.c_[ch[j],ch[j+1]]
            if offset:
                xyz=(p[ids]*wi[:,:,None]).sum(1)
                xyz[:,2]+=offset*(side*2-1)
                part=t[labels[t[:,0]]==labels[ch[0]]]
                part=part[(p[part,0]*np.sign(xyz[0,0])>.69).all(1)&(p[part,2].min(1)<.59)&(p[part,2].max(1)>.15)]
                B=p[part,1:]
                R=B[:,1:]-B[:,0:1]
                ok=np.abs(np.linalg.det(R))>1e-11
                R=R[ok];B=B[ok];part=part[ok]
                weights=np.einsum('sfi,fij->sfj',xyz[:,None,1:]-B[None,:,0],np.linalg.inv(R))
                weights=np.concatenate([1-weights.sum(2,keepdims=True),weights],axis=2)
                fit=np.abs((weights*p[part,0]).sum(2)-xyz[:,0:1])
                fit[weights.min(2)<-1.e-7]=1
                idx=fit.argmin(1)
                ids=part[idx]; wi=weights[np.arange(len(ids)),idx]
                wi[fit.min(1)>.045]=0
            samples.append(coo_matrix((wi.ravel(),(np.arange(len(ids)).repeat(ids.shape[1]),ids.ravel())),shape=(len(ids),len(p))))
        matrices.append(vstack(samples).tocsr())
    a,b=matrices
    ok=((a@np.ones(len(p)))>.9)&((b@np.ones(len(p)))>.9)
    return a[ok],b[ok]

def bake(data):
    if sha256(data).hexdigest()!=SOURCE:
        raise ValueError('Expected R14.13 R10Kit.bytes')
    a,t=load(data)
    p=a[:,:3]; n=a[:,3:6].copy()
    e,c,f,q,span,h,g,H=hinges(p,t)
    _,labels=connected_components(coo_matrix((np.ones(len(e)),e.T),shape=(len(a),len(a))),directed=False)
    openEdges=set(map(tuple,e[c==1]))
    for pair in CHAINS:
        for chain in pair:
            assert all(tuple(sorted(ab)) in openEdges for ab in zip(chain,chain[1:]))
    pairs=np.vstack([np.array(pair).T for pair in CHAINS])
    door,wing=pairs.T
    gap=length(p[door]-p[wing])
    assert gap.max()<.00155 and gap.min()>.001
    print('Verified open boundary pairs',len(pairs),'original 3D spacing mm',gap.min()*1000,gap.max()*1000)
    fn=unit(areas(p,t))
    # Independent smoothing on each painted face, with limited support
    # measured from that face's own chain. Never enter the jamb or the
    # other side of a stamped edge, even at coincident XYZ coordinates.
    dist=np.full(len(p),np.inf)
    for pair in CHAINS:
        for ch in pair:
            x=p[ch]
            v=np.diff(x,axis=0)
            ii=np.flatnonzero((labels==labels[ch[0]])&(p[:,0]*np.sign(x[0,0])>.72)&(abs(p[:,2]-.40)<.24))
            delta=p[ii,None]-x[None,:-1]
            u=(dot(delta,v)/dot(v,v)).clip(0,1)
            d=length(delta-u[:,:,None]*v)
            normal=n[ch[:-1]]+np.diff(n[ch],axis=0)*u[:,:,None]
            d[dot(normal,n[ii,None])<.85]=np.inf
            dist[ii]=np.minimum(dist[ii],d.min(1))
    live=(dist<.115)&(a[:,6]==0)
    live[t[dot(fn,n[t].mean(1))<.25]]=False
    live[pairs.ravel()]=True
    ids=np.flatnonzero(live)
    rows=live[q].any(1)&(dot(fn[f[:,0]],fn[f[:,1]])>.91)&(dot(n[q],n[q].mean(1)[:,None]).min(1)>.96)
    # Fit local derivatives separately on the two panels. As the
    # support ends, the existing paint normals become increasingly stiff.
    radius=np.minimum(dist/.115,1)
    mass=np.bincount(t.ravel(),length(areas(p,t)).repeat(3)/6)
    anchor=np.minimum(9,np.maximum(.09,mass/.001)*(1+18*radius**4))
    M=H[rows][:,ids]
    w=.0014*span[rows]/np.maximum(h[rows]+g[rows],.012)
    w*=np.minimum(1,(6/np.maximum(length(H[rows]@n),1e-9))**1.25)
    anchor*=1+6*ramp(dist,.021,.103)
    anchor[pairs.ravel()]+=5
    K=M.T@diags(w)@M+diags(anchor[ids])
    rhs=-M.T@(w[:,None]*(H[rows]@n))
    # Correspondence in open-edge order, not Euclidean nearest vertices.
    # Additional cross sections keep the reflection continuous through
    # the narrow paint bevels and preserve its trend on the broader skin.
    samples={d:chainSamples(p,t,labels,d*.001) for d in [0,1,3,6,12,20,32]}
    for d,weight in [(0,24),(3,4),(6,1.5)]:
        A,B=samples[d]
        D=A-B; U=D[:,ids]
        K+=U.T@U*weight
        rhs-=U.T@(D@n)*weight
    A0,B0=samples[0]
    for d,weight in [(12,2.5),(20,2.0)]:
        A,B=samples[d]
        assert A.shape==A0.shape
        D=A+B-A0-B0
        ok=(angles(A@n,A0@n)<16)&(angles(B@n,B0@n)<16)
        D=D[ok]
        U=D[:,ids]
        K+=U.T@U*weight
        rhs-=U.T@(D@n)*weight
    J=coo_matrix((np.tile([-1.,1.],len(pairs)),(np.arange(len(pairs)).repeat(2),pairs.ravel())),shape=(len(pairs),len(n))).tocsr()
    U=J[:,ids]
    K+=U.T@U*60
    rhs-=U.T@(J@n)*60
    change=spsolve(K,rhs)
    change*=np.minimum(1,.192/np.maximum(length(change),1.e-12))[:,None]
    result=n.copy()
    result[ids]=unit(n[ids]+change)
    # At the exact two open boundaries retain a common limiting tangent.
    # The original distance, folded jamb and independent hard lines remain.
    result[door]=result[wing]=unit(result[door]+result[wing])
    a[:,3:6]=result
    out=data[:8]+a.astype('<f4').tobytes()+data[8+len(a)*28:]
    baked,_=load(out)
    m=baked[:,3:6]
    assert np.array_equal(baked[:,:3],p) and np.array_equal(baked[:,6],a[:,6])
    assert np.array_equal(m[~live],n[~live])
    assert (dot(fn,m[t].mean(1))>0).all()
    assert np.max(abs(length(m)-1))<2e-5
    print('Changed normals',np.any(m!=n,axis=1).sum(),'max turn degrees',angles(n,m).max(),'max support mm',dist[ids].max()*1000)
    print('Normal angle across matched exterior samples, degrees, p50 / p90 / max')
    print('Knots',np.percentile(angles(n[door],n[wing]),[50,90,100]),'->',np.percentile(angles(m[door],m[wing]),[50,90,100]))
    for d,(A,B) in samples.items():
        print(d,'mm',A.shape[0],np.percentile(angles(A@n,B@n),[50,90,100]).round(3),'->',np.percentile(angles(A@m,B@m),[50,90,100]).round(3))
    # Independent, off-grid checks. Reflect a ray from the proof camera
    # using the interpolated normal and true position on each panel.
    for d in [2,5]:
        A,B=chainSamples(p,t,labels,d*.001)
        def rays(mat,field):
            pt=mat@p
            eye=np.array([2.1,1.04,1.08])*np.c_[np.sign(pt[:,0]),np.ones((len(pt),2))]
            v=unit(eye-pt)
            u=unit(mat@field)
            return 2*dot(v,u)[:,None]*u-v
        old=angles(rays(A,n),rays(B,n))
        new=angles(rays(A,m),rays(B,m))
        print('Reflected ray difference at',d,'mm',len(old),'pairs p50/p90/max',np.percentile(old,[50,90,100]).round(3),'->',np.percentile(new,[50,90,100]).round(3))
    assert out[8+28*len(a):]==data[8+28*len(a):] and len(out)==len(data)
    assert np.array_equal(m[door],m[wing]) and angles(n,m).max()<13
    print('Verified identical XYZ, scalar attributes, triangles and subsequent meshes. Inverted faces: 0.')
    print('SHA256',sha256(out).hexdigest())
    return out
def render(file,eye,target,zoom):
    a,t=load(Path(file).read_bytes())
    p=a[:,:3]; n=a[:,3:6]
    forward=np.array(target)-eye
    forward/=np.linalg.norm(forward)
    right=np.cross(forward,[0,1,0]);right/=np.linalg.norm(right)
    up=np.cross(forward,right)
    W,H=1050,490
    d=(p-eye)@np.stack([right,up,forward]).T
    xy=d[:,:2]/d[:,2,None]*zoom+[W/2,H/2]
    start=np.maximum(0,np.ceil(xy[t].min(1)).astype(int))
    size=np.minimum([W,H],1+np.floor(xy[t].max(1)).astype(int))-start
    count=np.prod(size.clip(0,None),1)*(dot(areas(p,t),eye-p[t[:,0]])>0)
    buff=np.zeros((W*H,3))+20;dist=np.full(W*H,np.inf)
    for block in np.array_split(np.flatnonzero(count),25):
        if len(block)==0:continue
        ids=np.repeat(block,count[block])
        idx=np.arange(len(ids))-np.repeat(np.cumsum(count[block])-count[block],count[block])
        area=np.c_[idx%size[ids,0],idx//size[ids,0]]+start[ids]
        coords=xy[t[ids]]
        x,y,z=(coords-area[:,None]).transpose(1,0,2)
        def cross(b,c):return b[:,0]*c[:,1]-b[:,1]*c[:,0]
        w=np.c_[cross(y,z),cross(z,x),cross(x,y)]
        w/=np.maximum(1e-10,abs(w.sum(1)))[:,None]*np.where(w.sum(1)>0,1,-1)[:,None]
        inside=(w>=0).all(1)
        q=t[ids[inside]]
        w=w[inside]/d[q,2];depth=1/w.sum(1)
        w*=depth[:,None]
        pix=area[inside]@[1,W]
        np.minimum.at(dist,pix,depth)
        keep=dist[pix]==depth
        w=w[keep];q=q[keep];pix=pix[keep]
        N=unit((w[:,:,None]*n[q]).sum(1))
        E=unit(eye-(w[:,:,None]*p[q]).sum(1))
        R=2*dot(E,N)[:,None]*N-E
        stripes=np.exp(-12*(1-np.cos(R[:,1]*26+R[:,0]*5)))
        buff[pix]=np.array([113,12,10])*(.7+.35*N[:,1,None])+stripes[:,None]*165
    return buff.reshape(H,W,3).clip(0,255).astype('u1')

if __name__=='__main__':
    cli=argparse.ArgumentParser(description=__doc__)
    cli.add_argument('source',type=Path)
    cli.add_argument('target',type=Path)
    cli.add_argument('--proof',type=Path)
    args=cli.parse_args()
    if args.target.exists() and args.source.samefile(args.target):
        cli.error('Choose a different output file')
    args.target.write_bytes(bake(args.source.read_bytes()))
    if args.proof:
        from PIL import Image
        frames=[]
        for hand in (-1,1):
            eye=np.array([hand*2.1,1.04,1.08])
            focus=np.array([hand*.93,.59,.426])
            frames.append(np.vstack([render(f,eye,focus,1020) for f in [args.source,args.target]]))
        Image.fromarray(np.hstack(frames)).save(args.proof,quality=96)
