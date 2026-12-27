"""R14.37. Independent review of fresh 812 meshes. No generation or engine required.
Run python -B verify.py OLD_RESOURCES NEW_RESOURCES [KIT_RESOURCES]
"""
import sys,struct,numpy as np,json
from pathlib import Path
from hashlib import sha256
from fascia import read,pairs,HASH,unit,dot,length,face,angle,shape
from detail import parts
original,after=map(Path,sys.argv[1:3]);common=Path(sys.argv[3]) if len(sys.argv)>3 else original
def quantile(x,w):
 ids=np.argsort(x)
 total=np.cumsum(w[ids])
 return round(float(np.interp(total[-1]*.95,total,x[ids])),5)
def summary(v,t):
 p=v[:,:3]
 q,rows,boundary,_=pairs(t)
 i,j=q[:,:2].T;u,w=(rows//3).T
 fn=face(p,t);L=length(fn)
 assert np.min(L)>0 and np.min(dot(fn,v[t,3:6].mean(1)))>0
 assert np.max(abs(length(v[:,3:6])-1))<2e-5
 assert len(np.unique(t))==len(v)
 x,y,z=((p[i]+p[j])*.5).T
 bend=angle(unit(fn[u]),unit(fn[w]))
 fit=(bend<18)&(length(p[i]-p[j])>.001)
 data={'vertices':len(v),'triangles':len(t),'indices':t.size,'indexed_boundary':len(boundary)}
 for n,s in [('front',(z>1.8)&(y>.2)&(y<.64)),('rear',(z<-1.93)&(y>.32)&(y<.745))]:
  key=fit&s;weight=(L[u]+L[w])[key]
  data[n]={'edges':int(key.sum()),'bend_P95_deg':quantile(bend[key],weight)}
 return data
def status(v):
 x,y,z=v[:,:3].T
 h=np.clip((y-.844)/.206,0,1)
 s=np.clip((y-.864)/.088,0,1)
 g=np.minimum(.304-z-h*.067-.075*np.clip(1-(y-.223)*5,0,1),.291-z-.122*s*s*(3-2*s))
 back=z+1.01-.17*np.clip(1-(y-.223)*2.25,0,1)-.048*h
 return np.minimum.reduce([-x-.639,y-.223,1.015-y,g,back])
report={}
for key in HASH:
 raw=(original/(key+'.bytes')).read_bytes()
 assert sha256(raw).hexdigest()==HASH[key]
 old,F,_=read(raw)
 b=(after/(key+'.bytes')).read_bytes()
 new,T,end=read(b)
 assert end==len(b) and 65536<=len(new)<=110000 and 354552<=T.size<=622800
 assert np.array_equal(old[:,6],new[:len(old),6])
 for gap in [-.0008,.0008]:
  assert np.array_equal(status(old)>gap,status(new[:len(old)])>gap)
 same=np.linalg.norm(old[:,:3]-new[:len(old),:3],axis=1)
 report[key]={'old':summary(old,F),'new':summary(new,T),'old_positions_moved':int(sum(same>0)),
 'max_old_mm':round(float(same.max()*1000),5),'output':sha256(b).hexdigest()}
for file,base,light in [('R177Ruby','R152TailFit',True),('R177Outlet','R155AeroData',False)]:
 raw=(common/(base+'.bytes')).read_bytes();old,F,other=parts(raw,light)
 b=(after/(file+'.bytes')).read_bytes();v,T,rest=parts(b,light)
 assert not rest and np.array_equal(old,v[:len(old)]) and np.isfinite(v).all()
 assert T.min()>=0 and T.max()<len(v)<65536
 assert np.min(length(face(v[:,:3],T)))>0
 if light:assert set(v[:,3])==set(old[:,3])
 else:assert set(v[:,6])==set(old[:,6])
 report[file]=dict(old_faces=len(F),faces=len(T),old_count=len(old),new_count=len(v),
                    bytes=len(b),output=sha256(b).hexdigest())
print(json.dumps(report,indent=2))
