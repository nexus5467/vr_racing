"""R14.37. Refine 812 fascias and form the door reveals.
Usage: python -B build.py PREVIOUS_RESOURCES NEW_FOLDER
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

HASH={'R174Studio':'7d33315178ff04d8e2adecab454e1f95aab9c9dc9865c06aa16df827f2b54fa2',
      'R174Driver':'94d12180191ca4a8a368477854e76afb884519235b6100b413d0a22f2d66265c'}

def regions(v,f,res):
 p,N,m=v[:,:3],v[:,3:6],v[:,6]
 lab=connected_components(coo_matrix((np.ones(f.size),(f.ravel(),np.roll(f,1,1).ravel())),shape=(len(v),len(v))),directed=False)[1]
 q,rows,boundary,_=pairs(f)
 fn=unit(face(p,f));i,j=q[:,:2].T
 x,y,z=p.T
 turn=angle(fn[rows[:,0]//3],fn[rows[:,1]//3])
 outward=np.sign(x)*N[:,0]
 zones=np.select([
   np.isin(lab,[30,46,72,194])&(z>1.79)&(y>.188),
   (lab==11)&(y>.222)&(z>1.768)&(y<.64)&((N[:,2]>.04)|(outward>.08)),
   np.isin(lab,[33,35,97,120,131,146])&(z<-1.87)&(y>.32)&(y<.748),
   np.isin(lab,[2,5,141,202])&(y>.332)&(z<-1.815)&(y<.738)
 ],[1,2,3,4],0)
 _,inv,cnt=np.unique(p,axis=0,return_inverse=True,return_counts=True)
 pin=cnt[inv.ravel()]!=1
 pin[boundary.ravel()]=True
 pin[q[(turn>21)|(angle(N[i],N[j])>24),:2].ravel()]=True
 pin[f[(m[f].max(1)>0)|(dot(fn[:,None],N[f]).min(1)<.775)].ravel()]=True
 pin|=(zones==0)|((abs(x)>.56)&(outward<-.32))
 # Retain matching hardware interfaces and the original circular openings.
 points=[p[np.isin(lab,[75,76,77,85,86,88,115,116,117,134,135,136,172,173,175,178,179,181])]]
 b=(res/'R10Kit.bytes').read_bytes();o=0
 for j in range(10):
  w,_,o=read(b,o)
  if j in (1,7,8,9):points.append(w[:,:3])
 points.append(read((res/'R155AeroData.bytes').read_bytes())[0][:,:3])
 pin|=cKDTree(np.vstack(points)).query(p)[0]<.008
 pin|=(abs(x)<.407)&(y>.546)&(z<-2.075)
 return lab,zones,pin

def grooves(v,t,lab,studio):
 # Intersect each original side triangle with parallel section planes.
 # Edge keys ensure adjoining triangles use exactly the same intersection.
 # A circumferential reveal is pressed inward only on the painted flanks.
 # Depth fades before the upper glass, kick-up, and wheelhouse returns.
 values=list(v);newtri=[];parent=[];replacements=[];occupied=np.zeros(len(t),bool)
 groove_key=[];data=[]
 for ids,z0 in [((2,141),-1.01),((8,192),.291)]:
  levels=np.array([-.0065,-.0034,-.00145,0,.00145,.0034,.0065]) if studio else np.array([-.006,-.002,0,.002,.006])
  levels=levels+z0
  parts=np.flatnonzero(np.isin(lab[t[:,0]],ids))
  mask=(v[t[parts],2].min(1)<levels[-1])&(v[t[parts],2].max(1)>levels[0])
  affected=parts[mask]
  occupied[affected]=True
  cache={}
  for ix in affected:
   seed=t[ix];edges=[(int(a),int(b)) for a,b in zip(seed,np.roll(seed,-1))]
   polygon=list(map(int,seed))
   for d in levels:
    if not polygon:break
    lo=[];hi=[]
    for a,b in zip(polygon,polygon[1:]+polygon[:1]):
     x=values[a][2]-d;y=values[b][2]-d
     eps=.000024
     if x<=eps:lo.append(a)
     if x>=-eps:hi.append(a)
     if (x>eps and y<-eps) or (x<-eps and y>eps):
      ref=(min(a,b),max(a,b),d)
      if ref not in cache:
       A,B=values[a],values[b]
       V=A+(B-A)*(x/(x-y));V[3:6]=unit(V[3:6])
       cache[ref]=len(values);values.append(V)
      lo.append(cache[ref]);hi.append(cache[ref])
    # If the whole current polygon lies along the tolerance band do not
    # emit it twice. Keep the original parent orientation for fold checks.
    if len(lo)>=3 and len(hi)>=3 and set(lo)==set(hi):lo=[]
    if len(lo)>=3:
     for j in range(1,len(lo)-1):newtri.append([lo[0],lo[j],lo[j+1]]);parent.append(ix)
    polygon=hi if len(hi)>=3 else []
   for j in range(1,len(polygon)-1):newtri.append([polygon[0],polygon[j],polygon[j+1]]);parent.append(ix)
  data.append((z0,len(cache),len(affected)))
 out=np.asarray(values)
 target=np.vstack([t[~occupied],np.array(newtri)])
 parents=np.r_[np.flatnonzero(~occupied),np.array(parent)]
 ref=out[:,:3].copy()
 x,y,z=ref.T
 offset=np.where(z<-.5,z+1.01,z-.291)
 strength=smooth(y,.454,.507)*smooth(y,.837,.806)*smooth(abs(x),.79,.858)
 # Both front corners of the rear intakes cross just below the latch.
 # Preserve the thin web at this height and taper back to the reveal.
 strength*=np.where(z<-.5,smooth(np.abs(y-.553),.023,.051),
                    smooth(np.abs(y-.646),.014,.033))
 painted=np.zeros(len(out),bool);painted[np.unique(newtri)]=True
 strength*=painted
 dip=.00122*strength*(1-smooth(abs(offset),.00015,.006))
 # Do not move unmatched boundary vertices even if they cross a seam.
 N=out[:,3:6].copy()
 selected=np.flatnonzero(dip>0)
 base=unit(face(v[:,:3],t))[parents]
 for it in range(19):
  out[:,0]=x-np.sign(x)*dip
  cross=face(out[:,:3],target)
  bad=(dot(unit(cross),base)<.903)|(dot(cross,N[target].mean(1))<=0)
  if not bad.any():break
  at=np.unique(target[bad]);dip[at]*=.55
  if it>10:dip[at]=0
 assert not bad.any()
 s=np.clip((abs(offset)-.00015)/.00585,0,1)
 tilt=-np.sign(offset)*6*s*(1-s)*(.00122/.00585)
 tilt*=strength
 guide=N.copy();guide[:,2]+=tilt*.48
 out[selected,3:6]=unit(guide[selected])
 print('cuts',data,'pressed',sum(dip>0),'max mm',round(dip.max()*1e3,4))
 return out,target,parents,ref
def build(raw,key,res):
 assert sha256(raw).hexdigest()==HASH[key]
 v,f,_=read(raw);lab,z,pin=regions(v,f,res)
 studio=key=='R174Studio'
 edits=[]
 for _ in range(2):
  f,n=flip(v,f,z,pin);edits.append(n)
 quota=[840,1710,1830,910] if studio else [310,615,720,407]
 w,t,r,locked,at=refine(v,f,z,pin,quota)
 for _ in range(2):
  t,n=flip(w,t,r,locked);edits.append(n)
 fitted=fair(w,t,r,locked)
 baseline=np.vstack([v[:,:3],at])
 fresh,F,parent,origin=grooves(fitted,t,np.r_[lab,np.full(len(at),-1)],studio)
 baseline=np.vstack([baseline,origin[len(w):]])
 result=pack(fresh,F)
 P,T,end=read(result)
 assert end==len(result) and len(P)<=110000 and T.size<=622800
 q,rows,boundary,code=pairs(T)
 assert (dot(face(P[:,:3],T),P[T,3:6].mean(1))>0).all()
 assert len(np.unique(T))==len(P)
 print(key,'vertices',len(v),len(P),'triangles',len(f),len(T),'added fascia points',len(at),'flips',edits)
 print('moved by zone',np.bincount(r[length(fitted[:,:3]-baseline[:len(fitted)])>0]),'digest',sha256(result).hexdigest())
 return result,baseline,P,T
if __name__=='__main__':
 src,dest=map(Path,sys.argv[1:3])
 assert src.resolve()!=dest.resolve()
 for key in HASH:
  out,*_=build((src/(key+'.bytes')).read_bytes(),key,src)
  (dest/(key+'.bytes')).write_bytes(out)
