"""NEW R14.38. Use the R177 high mesh budget for real optical internals."""
from pathlib import Path
import sys,numpy as np,struct
from hashlib import sha256
def mag(q):return np.linalg.norm(q,axis=-1)
def unit(q):return q/np.maximum(mag(q)[...,None],1e-12)
def dot(a,b):return (a*b).sum(-1)
def cross(v,f):
 a,b,c=v[f,:3].transpose(1,0,2)
 return np.cross(b-a,c-a)
def parts(raw,light):
 n,m=struct.unpack_from('<ii',raw)
 width,ibytes=(5,2) if light else (7,4)
 v=np.frombuffer(raw,'<f4',n*width,8).reshape(-1,width).astype(float)
 f=np.frombuffer(raw,'<u2' if light else '<i4',m,8+n*width*4).reshape(-1,3).astype(int)
 tail=raw[8+n*width*4+m*ibytes:]
 return v,f,tail
def output(v,f,tail,light):
 assert len(v)<65536 and f.size<=(300000 if light else 400000)
 return struct.pack('<ii',len(v),f.size)+v.astype('<f4').tobytes()+f.astype('<u2' if light else '<i4').tobytes()+tail
def frame(v,first):
 pts=v[first:first+48,:3];C=pts.mean(0)
 U=unit(pts[0]-C);W=unit(np.cross(U,pts[12]-C));V=np.cross(W,U)
 assert W[2]<-.89
 return C,U,V,W
def rebuild(res,common):
 low=(common/'R152TailFit.bytes').read_bytes()
 old=(res/'R177Ruby.bytes').read_bytes()
 assert sha256(old).hexdigest()=='516f69da92e86065d2d3396bb7f929cbb7d1c2c450b970dfea513ebf62831195'
 v,t,_=parts(low,True)
 high,F,_=parts(old,True)
 assert np.array_equal(v,high[:len(v)])
 # The R177 diagonal half-edges on the circular collars did not affect
 # silhouette. Reconnect the 96-point sections directly. Keep the original
 # pressed flutes and crimp on each lamp and spend the saved triangles on
 # two refractor rails and the centre Fresnel steps.
 out=[v];tris=[];index=len(v)
 def band(a,b):
  x=np.roll(a,-1);y=np.roll(b,-1)
  tris.extend([np.c_[a,x,b],np.c_[b,x,y]])
 def add(points):
  nonlocal index
  ids=np.arange(index,index+len(points));index+=len(points)
  out.append(points);return ids
 for k in range(4):
  start=1961*k;C,U,V,W=frame(v,start)
  def ring(theta,r,d,code,intensity):
   ct=np.cos(theta)[:,None];st=np.sin(theta)[:,None]
   P=C+((ct*U+st*V)*r+np.asarray(d).reshape(-1,1)*W)*.001
   return add(np.c_[P,np.full(len(P),code),np.broadcast_to(intensity,theta.shape)])
  theta=(np.arange(48)+.5)*np.pi/24
  for first,size in ((0,4),(4,4),(8,5),(13,5),(18,4)):
   prev=None
   for j in range(first,first+size):
    ix=start+j*48+np.arange(48)
    distance=(v[ix,:3].mean(0)-C)@W
    radius=mag(v[ix,:3].mean(0)-v[ix,:3]).mean()
    mid=ring(theta,radius*1000,distance*1000,*v[ix[0],3:])
    ids=np.column_stack((ix,mid)).ravel()
    if prev is not None:band(prev,ids)
    prev=ids
  # Preserve the lower reflectors. Re-cut only the centre of the lens.
  subset=t[(t>=start+1056).all(1)&(t<start+1864).all(1)]
  tris.append(subset)
  prev=start+1832+np.arange(32)
  code=v[prev[0],3]
  for base,r,d,energy in [(1864,13,2,.68),(None,11.9,3.86,.91),
       (1896,10,4,.72),(None,8.93,3.56,.27),(None,8.32,5.22,.97),
       (1928,6,5.4,.41)]:
   ids=ring(np.arange(32)*np.pi/16,r,d,code,energy) if base is None else start+base+np.arange(32)
   band(prev,ids);prev=ids
  tris.append(np.c_[prev,np.roll(prev,-1),np.full(32,start+1960)])
  oldidx=len(high)-2880+720*k
  collar=high[oldidx:oldidx+720]
  ids=add(collar)
  tris.append(F[(F>=oldidx).all(1)&(F<oldidx+720).all(1)]-oldidx+ids[0])
  # Each narrow light pipe is a closed five-sided tube. The channel
  # rises over a die and returns through a darker bridge between dies.
  # The inner array is amber on the two outboard lamps.
  def pipe(n,code,profile,wave,shift):
   theta=(np.arange(n)+shift)*2*np.pi/n
   h=np.resize(np.array(wave),n)
   rings=[ring(theta,r,d+height*h,code,base+gain*h) for r,d,height,base,gain in profile]
   for a,b in zip(rings,rings[1:]+rings[:1]):band(a,b)
  pipe(96,6,[(46.04,7.92,.22,.15,.19),(45.70,8.18,.61,.20,.59),
        (44.63,8.11,.84,.19,.81),(44.11,7.78,.51,.11,.23),
        (44.90,7.55,.16,.08,.04)],[0,.58,1,.58],0)
  pipe(48,7 if k%2 else 6,[(32.90,6.46,.10,.11,.34),(32.42,6.87,.80,.22,.78),
        (31.33,6.95,.74,.18,.75),(30.66,6.47,.42,.12,.30),
        (31.52,6.34,.08,.07,.06)],[1,.07,.07],0)
  print('module',k,'hub channel',int(code),'rails',6,7 if k%2 else 6)
 result=output(np.vstack(out),np.vstack(tris),b'',True)
 P,T,tail=parts(result,True)
 print(len(P),len(T),len(result),sha256(result).hexdigest())
 assert P.shape==high.shape and T.shape==F.shape and len(result)==len(old)
 assert np.isfinite(P).all() and T.min()>=0 and T.max()<len(P) and len(np.unique(T))==len(P)
 assert mag(cross(P,T)).min()>1e-13 and (np.ptp(P[T,3],axis=1)==0).all()
 assert np.array_equal(v,P[:len(v)]) and not tail
 return result
if __name__=='__main__':
 src,out=map(Path,sys.argv[1:3]);assert src.resolve()!=out.resolve()
 (out/'R177Ruby.bytes').write_bytes(rebuild(src,Path(sys.argv[3]) if len(sys.argv)>3 else src))
