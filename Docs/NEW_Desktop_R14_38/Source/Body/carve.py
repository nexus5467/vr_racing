"""NEW R14.38 body. python -B carve.py R1437_RESOURCES OUT_FOLDER"""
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
    cap=np.minimum(minL*.069,np.select([z==1,z==2,z==3],[.00042,.00079,.00056],default=.00066))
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
    gain=np.select([z==1,z==2,z==3],[.053,.112,.098],default=.104)
    delta*= (gain*smooth(length(delta),.54,.24))[:,None]
    dn=np.zeros_like(n)
    dn[visual]=spsolve((B.T@B+diags(sm[visual])).tocsc(),-B.T@(G@n)+(delta*sm[:,None])[visual])
    dn*=np.minimum(1,.043/np.maximum(length(dn),1e-12))[:,None]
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

HASH={'R174Studio':'738216058ede32bdd3337d86d6b4b993427ca38bfa95e7168c8ada42e019e70a',
      'R174Driver':'eff28cdc93b9f9ada106e84e1fb9a30b8713db161b33a615724110cec52340a3'}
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
def build(raw,key,res):
 assert sha256(raw).hexdigest()==HASH[key]
 v,f,_=read(raw);lab,z,pin=regions(v,f,res)
 w=fair(v,f,z,pin)
 result=pack(w,f)
 return result,v[:,:3],w,f
if __name__=='__main__':
 src,dest=map(Path,sys.argv[1:3]);assert src.resolve()!=dest.resolve()
 for key in HASH:
  out,baseline,v,F=build((src/(key+'.bytes')).read_bytes(),key,Path(sys.argv[3]) if len(sys.argv)>3 else src)
  print(key,len(v),len(F),sum(length(v[:,:3]-baseline)>0.),sha256(out).hexdigest())
  (dest/(key+'.bytes')).write_bytes(out)
