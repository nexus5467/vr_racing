"""NEW R14.40. python -B fair180.py R1439_RESOURCES OUT_FOLDER [COMMON_RESOURCES]"""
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

HASH={'R174Studio':'0633f9ad474677cebf77a2c510d561d2e29c4796095afc027115881a8afcd32d',
      'R174Driver':'e3bbfe61676e39e19989cacd34db5f43cd171100a8e10794355d39d416ebacf2'}
def fit(v,t,src):
    p,n=v[:,:3],unit(v[:,3:6])
    lab,z,pin=regions(v,t,src)
    quad,rows,boundary,_=pairs(t)
    fn=unit(face(p,t))
    dihed=angle(fn[rows[:,0]//3],fn[rows[:,1]//3])
    # Unfold incident face pairs around their common edge. Measure the
    # normal-derivative jump, not the slope itself. A sphere (linear N in
    # Cartesian coordinates) then needs almost no change to the finish.
    a,b,c,d=quad.T
    edge=p[b]-p[a]; L=length(edge)
    def dist(k):
        x=dot(p[k]-p[a],edge)/L**2
        return x,length(p[k]-p[a]-x[:,None]*edge)
    x,h=dist(c);y,g=dist(d)
    coeff=np.c_[(x-1)/h+(y-1)/g,-x/h-y/g,1/h,1/g]
    # Compare derivatives on a common local scale. Very thin triangles
    # and hard seams are unreliable guides and must not bridge a crease.
    cm=np.minimum(np.minimum(h,g),L)
    flex=angle(n[a],n[b])
    quality=smooth(cm,.00051,.0038)*smooth(np.maximum(abs(x-.5),abs(y-.5)),2.55,1.23)
    ok=(~pin[quad]).any(1)&(dihed<16)&(flex<16)&(quality>.02)
    cols=quad[ok]
    vals=unit(coeff[ok])
    H=coo_matrix((vals.ravel(),(np.arange(len(cols)).repeat(4),cols.ravel())),shape=(len(cols),len(p))).tocsr()
    old=length(H@n)
    weight=quality[ok]*smooth(dihed[ok],16,8)*smooth(flex[ok],16,9)
    weight*=smooth(old,.068,.012)
    # Only polish the broad painted sheet and the front/rear transitions.
    # Freeze abrupt styling lines and the protective holes from R14.38.
    pin[cols[old>.059].ravel()]=True
    pin|=z==1
    free=~pin
    G=diags(weight)@H;B=G[:,free]
    lam=np.select([z==2,z==3],[.0038,.0067],default=.009)[free]
    correction=spsolve((B.T@B+diags(lam)).tocsc(),-B.T@(G@n))
    # Clip tangential changes, with a tighter guard on the compound bumper.
    cap=np.select([z==2,z==3],[.023,.020],default=.016)[free]
    dn=correction*np.minimum(1,cap/np.maximum(length(correction),1.e-10))[:,None]
    out=v.copy()
    out[free,3:6]=unit(n[free]+.51*dn).astype('<f4')
    N=unit(out[:,3:6])
    assert np.array_equal(v[pin],out[pin]) and np.array_equal(out[boundary],v[boundary])
    assert np.array_equal(v[:,[0,1,2,6]],out[:,[0,1,2,6]])
    assert np.min(dot(fn,N[t].mean(1)))>0 and np.max(abs(length(out[:,3:6])-1))<.00002
    assert np.isfinite(out).all()
    change=angle(n,N)
    report={'vertices':len(p),'triangle_count':len(t),'locked_vertices':int(pin.sum()),
            'changed_above_0.01_deg':int((change>.01).sum()),'max_rotation_deg':float(change.max())}
    new=length(H@N)
    for name,mask in [('hood_deck',2),('flank',3),('quarter_bumpers',4)]:
        use=(weight>.9)&(z[cols[:,0]]==mask)&free[cols].all(1)
        report[name]={'sample':int(use.sum()),'residual_P95':[float(np.percentile(u[use],95)) for u in [old,new]]}
    eligible=(weight>.9)&free[cols].any(1)
    report['all_incl_pinned_neighbours']={'sample':int(eligible.sum()),'residual_P95':[float(np.percentile(u[eligible],95)) for u in [old,new]]}
    report['rms']=[float(np.sqrt((u[eligible]**2).mean())) for u in [old,new]]
    return out,report

if __name__=='__main__':
 src,dest=map(Path,sys.argv[1:3]);assert src.resolve()!=dest.resolve()
 report={}
 for key,digest in HASH.items():
  fn=key+'.bytes';raw=(src/fn).read_bytes()
  assert sha256(raw).hexdigest()==digest
  v,t,_=read(raw)
  out,r=fit(v,t,Path(sys.argv[3]) if len(sys.argv)>3 else src)
  data=pack(out,t)
  assert len(data)==len(raw) and np.array_equal(read(data)[1],t)
  (dest/fn).write_bytes(data)
  r['sha256']=sha256(data).hexdigest()
  report[key]=r
 print(json.dumps(report,indent=2))
