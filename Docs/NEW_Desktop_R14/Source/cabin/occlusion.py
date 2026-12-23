import bpy,struct,zlib,numpy as np
from mathutils.bvhtree import BVHTree
from scipy.ndimage import gaussian_filter
def ambient(v,tri,n,stock=None):
 # Only fixed front cabin vertices use the contact proxy. Shafts, pedals and
 # rear components keep their independent bake and do not cast frozen shadows.
 if stock is not None:
  base,faces=stock
  verts=np.vstack((v,base))
  polys=np.vstack((tri,faces.astype(np.int32)+len(v)))
 else:verts,polys=v,tri
 tree=BVHTree.FromPolygons(verts.tolist(),polys.tolist(),all_triangles=True)
 # Forty-eight directions on a sphere, cosine-weighted in the normal hemisphere.
 result=np.zeros(len(n));total=np.zeros(len(n))
 ray=tree.ray_cast
 origin=(v+n*.7).tolist()
 directions=64 if stock is not None else 48
 for k in range(directions):
  a=k*2.3999632;y=(k+.5)/(directions/2)-1;r=np.sqrt(1-y*y)
  d=[r*np.cos(a),y,r*np.sin(a)];w=n@d
  ids=np.flatnonzero(w>.06)
  total[ids]+=w[ids]
  hits=np.fromiter((ray(origin[j],d,135)[3] or 135 for j in ids),float,count=len(ids))
  far=(1-hits/135)**1.4
  if stock is not None:
   # Preserve tight contact at seams without spreading shade over lit panels.
   near=np.maximum(0,1-hits/34)**1.65
   far=.79*far+.31*near
  result[ids]+=w[ids]*far
 return np.clip(np.rint(255*result/total),0,255).astype('u1')
def volume(f,id,parts,m):
 # Rasterise fixed trim into local coordinates, then integrate at two distances.
 v,tri,_,__,tag=parts[0];tri=tri[tag[tri[:,0]]==0]
 dims=np.array([120,72,88])
 eye=np.array(m['eye'])[:,3]
 lo=np.array([-990,eye[1]-861,eye[2]-355])
 step=np.array([16.5,15.5,15])
 pix=np.zeros(dims,dtype=np.float32)
 def draw(a,b,c):
  mid=(a+b+c)/3
  p=np.rint((mid-lo)/step).astype(int)
  if id in (0,1,3,4,6,7,9,10,12,13,15,17):
   p=p[((p>=0)&(p<dims)).all(1)]
  else:p=np.clip(p,0,dims-1)
  pix[tuple(p.T)]=1.
  mask=np.maximum.reduce([np.linalg.norm(a-b,axis=1),np.linalg.norm(b-c,axis=1),np.linalg.norm(c-a,axis=1)])>11
  if not np.any(mask):return
  a,b,c=a[mask],b[mask],c[mask];x=(a+b)*.5;y=(b+c)*.5;z=(a+c)*.5
  # Bisect longest edge only, for thin metal strips.
  L=np.stack([np.sum((a-b)**2,1),np.sum((b-c)**2,1),np.sum((c-a)**2,1)],1).argmax(1)
  q=np.array([a,b,c]);k=np.arange(len(a));a,b,c=(q[(L+i)%3,k] for i in range(3))
  x=(a+b)/2;draw(np.vstack([a,x]),np.vstack([x,b]),np.vstack([c,c]))
 draw(*v[tri].transpose(1,0,2))
 # Single R8 field, same GPU memory. The fine lobe falls off within a few cm.
 values=np.minimum(1,gaussian_filter(pix,.88,mode='constant')*1.12+
                   gaussian_filter(pix,1.74,mode='constant')*.88+
                   gaussian_filter(pix,3.74,mode='constant')*.46)
 data=zlib.compress(np.rint(values.T*255).astype('u1').tobytes(),7,wbits=-15)
 f.write(struct.pack('<fffi',*list(lo*.001),len(data))+data)
