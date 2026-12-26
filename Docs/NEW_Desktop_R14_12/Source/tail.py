"""Fit tail lamps to individual contours and adjacent body panels."""
from pathlib import Path
import numpy as np
R=Path.cwd()
source=np.load(Path(__file__).with_name('apertures.npz'),allow_pickle=False)
def raw(i):
 prefix=f'rear{i}_'
 for key in source.files:
  if key.startswith(prefix):yield key[len(prefix):],source[key]
def trim(i):
 prefix=f'trim{i}_'
 for key in source.files:
  if key.startswith(prefix):
   name=key[len(prefix):]
   yield name,source[key],source[f'faces{i}_{name}']

import struct
from skimage.measure import find_contours
from scipy import ndimage as nd

def group(i,side,items):
 # Rear-quarter orthographic depth surface, in millimetres.
 a=np.deg2rad([29,5,40,15,42,39,39,15,39,40,14,42][i])
 u=np.array([side*np.cos(a),0,np.sin(a)])
 w=np.array([side*np.sin(a),0,-np.cos(a)])
 basis=np.array([u,[0,1,0],w])
 groups={}
 for k,t in items:
  if i==5 and k=='6':continue
  if i==10 and 'Reverse' in k:continue
  t=t[t[:,:,0].mean(1)*side>0]
  if not len(t):continue
  name=k if i in [9,11] else 'all'
  groups.setdefault(name,[]).append(t@basis.T*1000)
 for k,tri in groups.items():
  p=np.concatenate(tri)
  base=np.floor(p.reshape(-1,3).min(0)[:2])-5
  p[:,:,:2]-=base
  depth=np.full(tuple(np.ceil(p.reshape(-1,3).max(0)[:2]).astype(int)+6),-np.inf)
  # The 812 centre cap and the fifth index car's ebony trim sit ahead of
  # the source reflector. Compute support depth from the surrounding shell too.
  extra=[]
  if i in (0,5):
   for name,verts,indices in trim(i):
    if name not in ('Body','Exhibit 0','Exhibit 1','body_car'):continue
    allfaces=(verts@basis.T*1000)[indices]-np.r_[base,0]
    box=np.r_[depth.shape,p[:,:,2].max()+25]
    lo=np.array([0,0,p[:,:,2].min()-3])
    extra.append(allfaces[(allfaces.max(1)>lo).all(1)&(allfaces.min(1)<box).all(1)])
  for j,t in enumerate(np.concatenate([p,*extra])):
   if j==len(p):mask=np.isfinite(depth)
   x,y=np.mgrid[tuple(slice(max(int(l),0),min(int(h)+1,d)) for l,h,d in zip(t.min(0)[:2],t.max(0)[:2],depth.shape))]
   e,f=t[1:]-t[0];det=e[0]*f[1]-e[1]*f[0]
   if abs(det)<1e-5:continue
   h=x-t[0,0];v=y-t[0,1]
   s=(h*f[1]-v*f[0])/det;r=(v*e[0]-h*e[1])/det
   sel=(s>=-1e-4)&(r>=-1e-4)&(s+r<=1.0001)
   z=t[0,2]+s*e[2]+r*f[2]
   depth[x[sel],y[sel]]=np.maximum(depth[x[sel],y[sel]],z[sel])
  if not extra:mask=np.isfinite(depth)
  area=nd.binary_fill_holes(nd.binary_closing(mask,iterations=2))
  # Preserve the shape of open centres by interpolating the two rim depths.
  for line in depth:
   idx=np.flatnonzero(np.isfinite(line))
   if len(idx):line[:]=np.interp(np.arange(len(line)),idx,line[idx])
  depth=depth[tuple(nd.distance_transform_edt(~np.isfinite(depth),return_indices=True,return_distances=False))]
  z=nd.gaussian_filter(depth,1.5)
  dist=nd.gaussian_filter(nd.distance_transform_edt(area),1.4)
  def lift(xy,height):
   h=nd.map_coordinates(z,xy.T,order=1)+height
   return np.column_stack([xy+base,h])@basis*.001
  amber='Turn' in k
  clear='Reverse' in k
  def rings(offset,width,style,height):
   for rawpath in find_contours(dist,offset):
    length=np.r_[0,np.cumsum(np.linalg.norm(np.diff(rawpath,axis=0),axis=1))]
    if length[-1]<65:continue
    count=max(18,int(length[-1]/(5 if i in [0,10,4] else 8)))
    t=np.arange(count)*length[-1]/count
    xy=np.stack([np.interp(t,length,a) for a in rawpath.T],axis=1)
    xy=nd.gaussian_filter1d(xy,1.65 if i==10 else .62,axis=0,mode='wrap')
    d=np.roll(xy,1,0)-np.roll(xy,-1,0)
    n=np.column_stack([-d[:,1],d[:,0]])/np.maximum(np.linalg.norm(d,axis=1,keepdims=True),.01)
    prev=None
    for shift,rise,level in [(-1,-2,0),(-.89,.69,.19),(-.58,1,.93),(.58,1,1),(.9,.65,.19),(1,-2,0)]:
     pos=lift(xy+n*width*shift,rise*height)
     idx=add(pos,style,level)
     if prev is not None:
      stitch(prev,idx)
     prev=idx
  rings(4.4,2.65,0,6)
  narrow=i in (2,3,6,7,8,11)
  rings(10.7 if narrow else 14.3,3.45 if narrow else 4.8,3 if clear else 2 if amber else 1,8)
  # Matched rectangular reflector cups. Bottom, lip and recessed die.
  ids,num=nd.label(area)
  for label,box in enumerate(nd.find_objects(ids),1):
   lo,hi=np.array([(s.start,s.stop) for s in box]).T
   width,height=hi-lo
   pitch=[16,18,24,19,16,21,24,21,22,16,17,15][i]
   nx=max(1,round((width-30)/pitch));ny=max(1,round((height-30)/pitch))
   for x in (lo[0]+hi[0])*.5+(np.arange(nx)-(nx-1)*.5)*pitch:
    mid=(lo[1]+hi[1])*.5
    if i in (2,3,5,6,7,8,9,11):
     strip=np.flatnonzero(ids[int(x)]==label)
     if not len(strip):continue
     mid=(strip[0]+strip[-1])*.5
     if i in (2,6,8):ny=1
     if i==3:ny=2 if len(strip)>=60 else 1
     if i==7:ny=1
     if i==5:ny=3
    for y in mid+(np.arange(ny)-(ny-1)*.5)*(16 if i==3 else pitch):
     clearance=dist[int(x),int(y)]
     size=min(clearance-(15 if narrow else 20),pitch*.43)
     if size<3.3:continue
     unit=(x-lo[0])/width
     flash=amber or (i<9 and ((lo[0]+hi[0])*.5>depth.shape[0]*.60 if i in (0,1) else y>lo[1]+height*.55 if i==4 else unit>(.64 if i==2 else .69))) or (i==10 and x<depth.shape[0]*.44 and size>4)
     mode=3 if clear else 2 if flash else 1
     shape=np.array([[-1,-1],[-1,1],[1,1],[1,-1]],float)
     if i==7:shape[:,1]*=1.30
     if i in (3,5,6,7,8):shape[:,0]+=shape[:,1]*(.28 if i in (3,6) else -.28)
     if i in (0,4,10):shape=shape@np.array([[.66,.66],[-.66,.66]])
     last=None
     for scale,rise,light in [(1.,-.8,0),(.92,4,.31),(.61,2.3,.08),(.47,4.5,1.15)]:
      idx=add(lift(shape*size*scale+[x,y],rise),mode,light)
      if last is not None:stitch(last,idx)
      last=idx
     faces.extend([idx[[0,1,2]],idx[[2,3,0]]])

def add(p,style,l):
 j=len(verts)
 verts.extend([(*v,style,l) for v in p])
 return np.arange(j,j+len(p))
def stitch(a,b):
 c,d=np.roll(a,-1),np.roll(b,-1)
 faces.extend(np.stack([a,b,c,c,b,d],axis=1).reshape(-1,3))
out=bytearray()
for i in range(12):
 verts=[];faces=[]
 items=list(raw(i))
 for s in [1,-1]:group(i,s,items)
 print('triangles',i,len(verts),len(faces),flush=True)
 assert len(verts)<65535 and len(verts)>0 and np.isfinite(verts).all()
 out+=struct.pack('<ii',len(verts),len(faces)*3)+np.array(verts,'<f4').tobytes()+np.array(faces,'<u2').tobytes()
(R/'R152TailFit.bytes').write_bytes(out)
