"""NEW R14.35. Use R14.34 R174Studio and R174Driver in RESOURCES. Run python -B polish175.py RESOURCES OUTDIR.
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

# A second constrained fit specifically for the transition between the bumper,
# leading wheel lip, light aperture, rocker and outer rear haunch.
src,out=map(Path,sys.argv[1:]);assert src.resolve()!=out.resolve()
for k in ('R174Studio','R174Driver'):
    raw=(src/(k+'.bytes')).read_bytes()
    v,f,end=read(raw);assert end==len(raw)
    p,n,m=v[:,:3],v[:,3:6],v[:,6]
    xyz,inv,count=np.unique(p,axis=0,return_inverse=True,return_counts=True)
    pin=count[inv.ravel()]!=1
    q,rows,edges,_=pairs(f)
    pin[edges.ravel()]=1
    tri=rows//3
    fn=unit(face(p,f))
    folded=angle(fn[tri[:,0]],fn[tri[:,1]])>13
    pin[q[folded,:2].ravel()]=1
    pin[f[(m[f].max(1)>0)|(dot(fn[:,None],n[f]).min(1)<.898)].ravel()]=1
    pin[f[shape(p,f)<.026].ravel()]=1
    x,y,z=p.T;side=np.abs(x-.014);flank=n[:,0]*np.sign(x-.014)
    front=(z>1.775)&(y>.233)&(y<.708)&((n[:,2]>.32)|(flank>.43))
    wing=(z>.78)&(z<1.92)&(y>.49)&(y<.855)&(side>.761)&(flank>.14)
    rear=(z<-.818)&(z>-1.86)&(side>.743)&(y>.447)&(y<.946)&(flank>.52)
    sill=(side>.772)&(y>.197)&(y<.30)&(z>-.808)&(z<.84)&(flank>.43)
    region=np.select([front,wing,rear,sill],[3,2,4,4],default=0)
    pin|=region==0
    # Avoid opening a tangent discontinuity next to any aperture.
    pin[q[(pin[q[:,:2]]).any(axis=1),:2].ravel()]=True
    w=fair(v,f,region,pin)
    # Bound displacement after the second pass. No topology or UV edits.
    alpha=.58 if 'Studio' in k else .39
    w[:,:3]=p+(w[:,:3]-p)*alpha
    w[:,3:6]=unit(n+(w[:,3:6]-n)*.71)
    w[pin]=v[pin]
    blob=pack(w,f);w,t,_=read(blob)
    shift=length(w[:,:3]-p)
    normalAngle=angle(unit(w[:,3:6]),unit(n))
    fn2=face(w[:,:3],f)
    assert (t==f).all() and (w[pin]==v[pin]).all() and (w[:,6]==v[:,6]).all()
    assert (dot(unit(fn2),fn)>.99).all() and (length(fn2)/length(face(p,f))>.9).all()
    assert shift.max()<.00075 and normalAngle.max()<2.6
    print(k,'sha256',sha256(blob).hexdigest(),'v',len(v),'tri',len(t),'moved',np.count_nonzero(shift),'max_mm',shift.max()*1e3,'max_deg',normalAngle.max(),'free',sum(~pin),'byRegion',[(mask & (shift>0)).sum() for mask in (front,wing,rear,sill)])
    (out/(k+'.bytes')).write_bytes(blob)
