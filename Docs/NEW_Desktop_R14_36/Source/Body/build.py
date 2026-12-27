"""R14.36. Rebuild 812 pocket and rerefine driver and display shells.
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

HASH={'R174Studio':'4bd607f90927d9f7353cd57c5917c9020bdcd4725d4d61a930902895353a3751',
      'R174Driver':'2569d24ffeb5a839380af1befe9d9f33e852cea4a8496455c8aa5832cf00012c'}
def areas(v,f):
 p,N,m=v[:,:3],v[:,3:6],v[:,6]
 lab=connected_components(coo_matrix((np.ones(f.size),(f.ravel(),np.roll(f,1,1).ravel())),shape=(len(v),len(v))),directed=False)[1]
 q,rows,boundary,_=pairs(f)
 fn=unit(face(p,f))
 i,j,k,l=q.T
 x,y,z=p.T;X=np.abs(x-.012)
 turn=angle(fn[rows[:,0]//3],fn[rows[:,1]//3])
 outward=np.sign(x)*N[:,0]
 arch=np.hypot(z-1.357,y-.308)
 zone=np.select([
  np.isin(lab,[2,149,5,210])&(outward>.18)&(z<-.99)&(y>.415)&(y<1.02),
  np.isin(lab,[8,200])&(z<.255)&(z>-.85)&(y>.326)&(y<.875)&(outward>.21),
  np.isin(lab,[41,88,118,2,149])&(z<-1.59)&(y>.30)&((N[:,2]<-.18)|(N[:,1]>.27)),
  (lab==11)&(X>.746)&(outward>.16)&(y>.477)&(z>.56)&(z<1.826)&(arch>.458)
 ],[1,2,3,4],0)
 _,inv,cnt=np.unique(p,axis=0,return_inverse=True,return_counts=True)
 pin=cnt[inv.ravel()]!=1
 pin[boundary.ravel()]=True
 pin[q[(turn>18.5)|(angle(N[i],N[j])>20),:2].ravel()]=True
 pin[f[(m[f].max(1)>0)|(dot(fn[:,None],N[f]).min(1)<.8)].ravel()]=True
 pin|=(zone==0)|((z>-.94)&(z<-.605)&(y>.652))|((y>.75)&(z<.35)&(z>.16))
 pin|=(abs(z+1.01)<.097)|(abs(z-.291)<.079)
 pin|=(abs(z+1.35)<.45)&(np.hypot(z+1.35,y-.315)<.439)
 # The inner return beneath the deck lid passes behind the upper tail lamps.
 pin|=(z<-2.09)&(abs(y-.919)<.024)&(X<.413)
 pin|=(z<-1.94)&(abs(y-.81)<.149)&(X>.40)
 return lab,zone,pin

def pocket(v,f,lab,side,studio):
 # The old moulded recess and handle are eight separate vertex islands.
 # Recover the 12-segment outer perimeter from the four wall islands.
 if side<0:
  walls=[18,19,25,27];hardware=[20,21,22,29]
 else:
  walls=[234,235,236,238];hardware=[239,240,241,242]
 surface=f[np.isin(lab[f[:,0]],walls)]
 p=v[:,:3]
 pts,first,inv=np.unique(p,axis=0,return_index=True,return_inverse=True)
 t=inv.ravel()[surface]
 ed=np.vstack([t[:,[0,1]],t[:,[1,2]],t[:,[2,0]]])
 _,ix,cnt=np.unique(np.sort(ed,axis=1),axis=0,return_counts=True,return_index=True)
 following=dict(ed[ix[cnt==1]])
 ring=[next(iter(following))]
 while following[ring[-1]]!=ring[0]:ring.append(following[ring[-1]])
 assert len(ring)==12
 border=pts[ring]
 start=np.argmin(norm:=length(border-[side*.957,.751,-.895 if side<0 else -.910]))
 border=np.roll(border,-int(start),axis=0)
 if side>0:border=border[np.r_[0,np.arange(11,0,-1)]]
 # Consistent loop order on the two sides. The fitted baseline interpolates
 # the twelve measured points exactly. Deal with the lip in tangential space.
 from scipy.interpolate import RBFInterpolator
 yz=border[:,1:];center=yz.mean(0)
 fit=RBFInterpolator(yz,border[:,0],kernel='thin_plate_spline',degree=1)
 def eval_x(a):
  y,z=a.T
  axis=z+(.017 if side>0 else 0.)
  u=(axis+.800)/.073
  tilt=.783-.128*(axis+.800)
  w=(y-tilt)/.029
  r=np.sqrt(u**2+w**2)
  # Compact C2 relief fades fully before the old aperture edge.
  local=.0049*(1-smooth(r,.18,1.05))
  top=.791-(axis+.717)*.412
  floor=.7504-.006*(axis+.712)
  gate=smooth(y-floor,0,.018)*smooth(top-y,0,.019)*smooth(axis,-.877,-.855)*smooth(axis,-.715,-.735)
  return fit(a)-side*local*gate
 # Split the internal aperture into a staggered triangular lattice.
 # Boundary chains retain all original samples. Concentric rings,
 # starting with the old perimeter, refine toward the hand scoop.
 points=[border];tri=[];N=12
 for k in range(1,16):
  ratio=(16-k)/16
  parts=4 if k>1 else 2
  new=np.concatenate([yz*(1-u)+np.roll(yz,-1,0)*u for u in np.arange(parts)/parts]).reshape(parts,12,2).transpose(1,0,2).reshape(-1,2)
  new=center+ratio*(new-center)
  P=np.c_[eval_x(new),new]
  start=sum(map(len,points))
  prev=start-len(points[-1]);num=len(points[-1])
  mul=len(P)//num
  for i in range(num):
   a,b=prev+i,prev+(i+1)%num
   c,d=start+i*mul,start+((i+1)*mul)%len(P)
   if mul==2:
    tri.extend([[a,b,c+1],[a,c+1,c],[b,d,c+1]])
   else:tri.extend([[a,b,c],[b,d,c]])
  points.append(P)
 last=sum(map(len,points));points.append(np.c_[eval_x(center[None]),center[None]])
 for i in range(48):tri.append([last-48+i,last-48+(i+1)%48,last])
 P=np.vstack(points);T=np.array(tri,dtype=int)
 if side>0:T=T[:,::-1]
 dy=np.array([.0005,0]);dz=np.array([0,.0005])
 ny=(eval_x(P[:,1:]+dy)-eval_x(P[:,1:]-dy))/.001
 nz=(eval_x(P[:,1:]+dz)-eval_x(P[:,1:]-dz))/.001
 normals=side*unit(np.c_[np.ones(len(P)),-ny,-nz])
 for k,pos in enumerate(border):
  sel=(p==pos).all(1)&(lab==(8 if side<0 else 200))
  if sel.any():normals[k]=v[sel][0,3:6]
 # Extend the neighbouring varnish normals across the entire former cut.
 # Each shared segment has its exact interpolant. Blend the support field
 # toward the centre and perturb it only by the new, shallow finger hollow.
 anchors=normals[:12].copy()
 for k in (9,10,11):
  blend=(border[k,1]-border[0,1])/(border[8,1]-border[0,1])
  anchors[k]=unit(anchors[0]*(1-blend)+anchors[8]*blend)
 support=[anchors];centre_normal=unit(np.array([side,.255,.088]))
 for k in range(1,16):
  parts=4 if k>1 else 2
  weights=np.arange(parts)/parts
  ns=np.stack([anchors*(1-u)+np.roll(anchors,-1,0)*u for u in weights],1).reshape(-1,3)
  support.append(ns*(1-k/16)+centre_normal*(k/16))
 support.append(centre_normal[None])
 base_norm=unit(np.vstack(support))
 plane_y=(fit(P[:,1:]+dy)-fit(P[:,1:]-dy))/.001
 plane_z=(fit(P[:,1:]+dz)-fit(P[:,1:]-dz))/.001
 tangent=side*np.c_[np.zeros(len(P)),plane_y-ny,plane_z-nz]
 normals=unit(base_norm+.44*tangent)
 normals[:12]=anchors
 # At the back edge the donor's inner flange was shaded like a vertical
 # mirror even at its outermost vertex. Roll only the outer edge of its
 # normals; preserve the geometry and orientation of the hidden flange.
 flap=np.flatnonzero(lab==(9 if side<0 else 220))
 reference=np.flatnonzero(lab==(8 if side<0 else 200))
 surf=np.vstack([p[reference],P[:12]])
 cur=np.vstack([v[reference,3:6],normals[:12]])
 gap,index=cKDTree(surf).query(p[flap])
 weight=.66*(1-smooth(gap,.0004,.0046))
 original=v[flap,3:6].copy()
 triangles=f[lab[f[:,0]]==(9 if side<0 else 220)]
 A=unit(face(p,triangles))
 for step in range(14):
  v[flap,3:6]=unit(original*(1-weight[:,None])+cur[index]*weight[:,None])
  fail=dot(A,v[triangles,3:6].mean(1))<=.001
  if not fail.any():break
  weight[np.isin(flap,triangles[fail])]*=.53
  if step==11:weight[np.isin(flap,triangles[fail])]=0
 newV=np.c_[P,normals,np.zeros(len(P))]
 assert dot(face(P,T),normals[T].mean(1)).min()>0
 discard=np.isin(lab[f[:,0]],walls+hardware)
 keep=f[~discard]
 return newV,T,keep
def built_in_grip(side):
 # The race car has no opening-door rig. Match the moving lever's closed
 # silhouette in the body material. Leave its visible surfaces unoccluded.
 points=[];faces=[]
 for x0,x1,y0,y1,z0,z1,d,h,arc,rise,ao in [
  (.9344,.944,.769,.790,-.682,-.888,.0115,.0183,.0022,0,1.),
  (.958,.971,.770,.792,-.690,-.875,.0081,.0096,.008,.002,0.),
  (.949,.951,.768,.774,-.692,-.720,.0117,.0124,0,0,.8),
  (.958,.961,.789,.792,-.849,-.879,.0097,.0112,0,0,.8)]:
  steps=26 if abs(z0-z1)>.1 else 9
  sides=16
  mark=len(points)
  for k in range(steps+1):
   u=.5-.5*np.cos(np.pi*k/steps)
   z=z0+(z1-z0)*u
   x=x0+(x1-x0)*u+arc*np.sin(np.pi*u)
   y=y0+(y1-y0)*u+rise*np.sin(np.pi*u)
   tip=max(0,1-min(u,1-u)*abs(z1-z0)/min(.013,abs(z1-z0)*.38))
   r=np.sqrt(1-.991*tip*tip)
   for j in range(sides):
    a=j*2*np.pi/sides
    h0=h*r*np.sign(np.sin(a))*abs(np.sin(a))**.66
    width=x+d*r*np.sign(np.cos(a))*abs(np.cos(a))**.66-.19*h0
    if side>0:width+=.0018-.003*u
    points.append([side*width,y+h0,z-(.017 if side>0 else 0),ao])
    if k:
     A=mark+(k-1)*sides+j;B=mark+(k-1)*sides+(j+1)%sides
     faces.extend([[A,B,A+sides],[B,B+sides,A+sides]])
  for j in range(1,sides-1):
   A=mark;B=mark+steps*sides
   faces.extend([[A,A+j+1,A+j],[B,B+j,B+j+1]])
 V=np.array(points);T=np.array(faces)
 if side>0:T=T[:,::-1]
 area=face(V[:,:3],T);N=np.zeros((len(V),3))
 for part in T.T:np.add.at(N,part,area)
 N=unit(N)
 return np.c_[V[:,:3],N,V[:,3]],T

def process(raw,key):
 assert sha256(raw).hexdigest()==HASH[key]
 v,f,_=read(raw)
 lab,z,pin=areas(v,f)
 studio=key=='R174Studio'
 flipCount=[]
 for _ in range(2):
  f,amount=flip(v,f,z,pin);flipCount.append(amount)
 old=v[:,:3].copy()
 quota=[1700,1550,2600,950] if studio else [380,580,660,370]
 w,t,znew,locked,at=refine(v,f,z,pin,quota)
 for _ in range(2):
  t,amount=flip(w,t,znew,locked);flipCount.append(amount)
 new=fair(w,t,znew,locked)
 baseline=np.vstack([old,at])
 parts=[];lab=np.r_[lab,np.full(len(w)-len(v),-1)]
 for side in [-1,1]:
  patch,faces,t=pocket(new,t,lab,side,studio)
  parts.append((patch,faces))
  if not studio or side>0:parts.append(built_in_grip(side))
 used,remap=np.unique(t,return_inverse=True)
 merged=new[used];indices=remap.reshape(-1,3)
 for P,T in parts:
  indices=np.vstack([indices,T+len(merged)]);merged=np.vstack([merged,P])
 merged=merged.astype('<f4').astype(float)
 cross=face(merged[:,:3],indices)
 test=dot(cross,merged[indices,3:6].mean(1))
 assert np.all(test>0),('inversion',np.flatnonzero(test<=0)[:10])
 assert len(merged)<=110000 and indices.size<=622800
 q,rows,boundary,code=pairs(indices)
 result=pack(merged,indices)
 print(key,'faces',len(f),len(indices),'vertices',len(v),len(merged),'flips',flipCount,'extra',len(at),'bytes',len(result))
 print('plate movements',np.bincount(z[length(new[:len(v),:3]-old)>0]),'max mm',round(float(length(new[:len(v),:3]-old).max()*1000),5))
 print('opening samples',len(boundary),'digest',sha256(result).hexdigest())
 return result,baseline,new,used,indices,merged,z,znew
if __name__=='__main__':
 src,dest=map(Path,sys.argv[1:3])
 assert src.resolve()!=dest.resolve()
 for key in HASH:
  out,*_=process((src/(key+'.bytes')).read_bytes(),key)
  (dest/(key+'.bytes')).write_bytes(out)
