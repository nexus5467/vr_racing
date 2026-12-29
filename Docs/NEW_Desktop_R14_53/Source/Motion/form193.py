"""NEW R14.53. Retains R14.40's pinned reveal and contour guards from fair180.py.
python -B form193.py <original R14.52 Resources> <separate output> [same project's shared Resources]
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
 pin|=(abs(x)>.589)&((abs(z+1.01)<.035)|(abs(z-.291)<.004))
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

HASH={'R174Studio':'1e9cac0b1892d1fb74a45b9ae09835bad78b5952b219fbf74ff0d2f5d97f9e45',
      'R174Driver':'af016260d7bde9e2d3d22a9ad0a89fd6969b35fffabb861d190eb594cbbc65ee'}

def refine(v,t,shared):
 p=v[:,:3]; n=unit(v[:,3:6])
 lab,z,pin=regions(v,t,shared)
 q,rows,bd,_=pairs(t); a,b,c,d=q.T
 fn=unit(face(p,t))
 e=p[b]-p[a]; L=length(e)
 def tri(k):
  x=dot(p[k]-p[a],e)/L**2
  return x,length(p[k]-p[a]-x[:,None]*e)
 x,h=tri(c); y,g=tri(d)
 H=unit(np.c_[(x-1)/h+(y-1)/g,-x/h-y/g,1/h,1/g])
 quality=smooth(np.minimum(np.minimum(h,g),L),.00065,.003)*smooth(np.maximum(abs(x-.5),abs(y-.5)),2.1,1.)
 dihedral=angle(fn[rows[:,0]//3],fn[rows[:,1]//3])
 flex=angle(n[a],n[b])
 err=length(np.einsum('ij,ijk->ik',H,n[q]))
 pin[q[(err>.055)|(dihedral>14)|(flex>15)].ravel()]=True
 pin|=(z<2)
 # Mechanical clearance on the right door as well as the left.
 opposite=v.copy();opposite[:,0]*=-1
 pin|=(abs(status(opposite))<.006)
 pin[t[shape(p,t)<.18].ravel()]=True
 # Work exclusively on the side panels of the 812, tapering smoothly away
 # from the hinge. Never move the door clip or straddle
 # a material boundary. Reconstruct a local C1 normal field on each bank.
 X,Y,Z=p.T
 outside=smooth(abs(X),.708,.797)*smooth(np.sign(X)*n[:,0],-.04,.3)
 side=smooth(Z,-.94,-.58)*smooth(Z,.93,.65)
 taper=outside*side*smooth(Y,.214,.286)*smooth(Y,1.02,.87)
 bank=np.isin(lab,[8,192,11])
 pin|=(taper<.001)|~bank
 free=~pin
 good=free[q].any(1)&(quality>0)&(dihedral<14)&(flex<15)&(err<=.055)
 adj=coo_matrix((H[good].ravel(),(np.arange(good.sum()).repeat(4),q[good].ravel())),shape=(good.sum(),len(p))).tocsr()
 W=diags(quality[good]*smooth(dihedral[good],14,7)*smooth(err[good],.055,.028))@adj
 fit=W[:,free]
 source=W@n
 delta=np.zeros((free.sum(),3))
 for _ in range(7):
  residual=length(source+fit@delta)
  # Give the flatter neighbouring panels more influence. Keep the
  # taper inside the fit so the solution never drags an outer boundary.
  base=np.where(lab[a[good]]==11,.00035,.0013)
  weight=diags((.16+residual/base)**(-.55))
  D=weight@fit
  update=spsolve((D.T@D+diags(.012/np.maximum(.025,taper[free]**2))).tocsc(),-D.T@(weight@source))
  delta=.33*delta+.67*update
 out=v.copy()
 out[free,3:6]=unit(n[free]+delta*(np.minimum(.79,.0088/np.maximum(length(delta),1e-12)))[:,None])
 # Project normal increments onto bounded C1 jumps at shared edges.
 # In contrast to average smoothing, a broad flat area cannot subsidise
 # a sharp ridge. All directions are re-normalised in the tangent field.
 local=adj[:,free]
 base=adj@n
 D=local.tocsr()
 # Penalise lifted ridges more than any residual fitting offset.
 initial=out[free,3:6]-n[free]
 capRatio=1-(.18+.23*smooth(length(base),.003,.007))*smooth(length(base),.0001,.00055)*smooth(length(base),.043,.016)
 normcap=length(base)*capRatio+.000005
 from scipy.sparse.linalg import factorized
 W2=diags(np.sqrt(quality[good])*(.16+length(base)/.0026)**(-.42))
 A=W2@D
 Hinv=factorized((A.T@A+diags(np.full(free.sum(),.00063))).tocsc())
 step=initial
 for _ in range(48):
  desired=base+D@step
  desired*=np.minimum(1,normcap/np.maximum(length(desired),1.e-12))[:,None]
  new=Hinv(A.T@(W2@(desired-base))+.00063*initial)
  step=unit(n[free]+new*np.minimum(1.,.009/np.maximum(length(new),1e-12))[:,None])-n[free]
 out[free,3:6]=unit(n[free]+step)
 N=unit(out[:,3:6])
 # Integrate the corrected normal field across the original triangle edges.
 # The calibrated shell is allowed only a small normal displacement.
 ok=(free[a]|free[b])&(L>.0008)&(L<.135)&(flex<13)&(dihedral<11)
 u=a[ok];v2=b[ok]; U=unit(N[u]+N[v2])
 qn=dot(e[ok],U)
 conf=smooth(abs(qn)/L[ok],.064,.007)*smooth(L[ok],.135,.056)
 w=conf/np.maximum(L[ok],.004)
 A=coo_matrix((np.c_[-w*dot(N[u],U),w*dot(N[v2],U)].ravel(),(np.arange(len(u)).repeat(2),np.c_[u,v2].ravel())),shape=(len(u),len(p))).tocsr()[:,free]
 dh=spsolve((A.T@A+diags(np.full(free.sum(),2400.))).tocsc(),A.T@(-w*qn))
 cap=np.full(len(p),.00016)
 np.minimum.at(cap,a,L*.014);np.minimum.at(cap,b,L*.016)
 np.minimum.at(cap,c,h*.013);np.minimum.at(cap,d,g*.015)
 out[free,:3]=p[free]+N[free]*np.clip(.69*taper[free]*dh,-cap[free],cap[free])[:,None]
 # Once the surface moves the tangent-plane distances change. Rebuild
 # that basis and bring the final gradients back towards the targets
 # on the as-built surface. Use the player shell's actual triangle edges.
 P=out[:,:3]; e=P[b]-P[a]; L=length(e)
 def leg193(k):
  v=P[k]-P[a];rel=dot(v,e)/L**2
  return rel,length(v-rel[:,None]*e)
 x,h=leg193(c);y,g=leg193(d)
 B=unit(np.c_[(x-1)/h+(y-1)/g,-x/h-y/g,1/h,1/g])
 final=coo_matrix((B[good].ravel(),(np.arange(good.sum()).repeat(4),q[good].ravel())),shape=adj.shape).tocsr()
 recover=final[:,free]
 measure=diags(np.minimum(3.,np.sqrt(quality[good]/np.maximum(length(base)/.003,.012))))
 L=measure@recover
 bias=adj@N-final@N
 correction=spsolve((L.T@L+diags(np.full(free.sum(),.024))).tocsc(),L.T@(measure@bias))
 blend=correction+N[free]-n[free]
 # The door skin needs a second pass on its narrow facets. The
 # disconnected front wing keeps the initial fit to its larger radii.
 # Limit the worst local gradients once the integrated surface is in
 # place. Avoid pulling small highlights across trim boundaries.
 tail=final@n
 goal=np.minimum(length(adj@n),length(tail))
 box=goal*(.95-.16*smooth(goal,.001,.0027)*smooth(goal,.028,.010))
 factor=factorized((L.T@L+diags(np.full(free.sum(),.0006))).tocsc())
 start=blend.copy()
 for _ in range(40):
  val=tail+recover@blend
  ideal=val*np.minimum(1.,box/np.maximum(length(val),1e-12))[:,None]
  delta=factor(L.T@(measure@(ideal-tail))+.0006*start)
  blend=unit(n[free]+delta*np.minimum(1.,.009/np.maximum(length(delta),1.e-12))[:,None])-n[free]
 blend[lab[free]==11]=start[lab[free]==11]
 out[free,3:6]=unit(n[free]+blend*np.minimum(1.,.009/np.maximum(length(blend),1.e-12))[:,None])
 out=out.astype('<f4').astype(float); P=out[:,:3];N=unit(out[:,3:6])
 assert np.array_equal(v[pin],out[pin]) and np.array_equal(v[:,6],out[:,6])
 assert np.array_equal(v[bd],out[bd]) and np.array_equal(status(v)>0,status(out)>0)
 other=out.copy();other[:,0]*=-1
 assert np.array_equal(status(opposite)>0,status(other)>0)
 assert np.isfinite(out).all()
 assert np.all(dot(fn,unit(face(P,t)))>.991)
 assert np.min(shape(P,t)/shape(p,t))>.945
 assert np.min(dot(unit(face(P,t)),N[t].mean(1)))>0
 assert np.max(abs(length(out[:,3:6])-1))<.00002
 metrics={}
 for key,sel in [('front_fender',lab==11),('hinge',np.isin(lab,[8,192])&(Z>-.32)),('rear_shut',np.isin(lab,[8,192])&(Z<=-.32)),('haunch',np.isin(lab,[141,2,202,5])),('left',X<0),('right',X>0)]:
  hi=sel[q[good,0]]&free[q[good]].all(1)&(quality[good]>.90)
  m=sel[u]&(conf>.90)
  if not (hi.any() and m.any()):continue
  dr=[np.percentile(length(pair@j)[hi],95) for pair,j in ((adj,n),(final,N))]
  tangent=[np.percentile(abs(dot(unit(X[v2]-X[u]),unit(Y[u]+Y[v2])))[m],95) for X,Y in [(p,n),(P,N)]]
  metrics[key]=dict(count=int(hi.sum()),normal_jump_p95=dr,edge_count=int(m.sum()),slope_error_p95=tangent)
 return out,dict(pinned=int(pin.sum()),moved=int((length(P-p)>1e-6).sum()),max_mm=float(length(P-p).max()*1000),normal_rotation_deg=float(angle(n,N).max()),protected_count=int(len(bd)),fine=metrics)

if __name__=='__main__':
 src,out=map(Path,sys.argv[1:3]);assert src.resolve()!=out.resolve()
 out.mkdir(exist_ok=True,parents=True)
 for name,digest in HASH.items():
  data=(src/(name+'.bytes')).read_bytes();assert sha256(data).hexdigest()==digest
  v,t,_=read(data)
  new,report=refine(v,t,Path(sys.argv[3]) if len(sys.argv)>3 else src)
  b=pack(new,t)
  assert len(data)==len(b) and np.array_equal(read(b)[1],t)
  print(json.dumps(dict(name=name,input_sha=digest,output_sha=sha256(b).hexdigest(),vertices=len(new),faces=len(t),**report)))
  (out/(name+'.bytes')).write_bytes(b)
