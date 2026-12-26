from pathlib import Path
import numpy as np, struct, sys, zlib
from scipy.ndimage import gaussian_filter
from concurrent.futures import ThreadPoolExecutor

def meshes(f):
 with open(f,'rb') as stream:
  while True:
   size=stream.read(4)
   if not size:break
   name=stream.read(int.from_bytes(size,'little')).decode('utf8')
   n,k=struct.unpack('<ii',stream.read(8))
   p=np.fromfile(stream,'<f4',n*3).reshape(-1,3)
   t=np.fromfile(stream,'<i4',k).reshape(-1,3)
   assert np.isfinite(p).all() and abs(p).max()<20 and t.min()>=0 and t.max()<len(p),name
   yield name,p,t

# Volume cells in showroom stand space. The three axes are right, up and forward.
size=np.array([96,80,112])
pitch=np.float32(.01875)
low=np.array([-.90,.10,-1.05],dtype='f')
cut=[.76,.658,.65,.63,.585,.64,.645,.63,.645,1,1,1]

def raster(grid,v,t,i,name):
 # Sample narrow trim and large panels alike with a half-voxel tolerance.
 tri=(v[t]-low)/pitch
 tri=tri[(tri.min(1)<size).all(1)&(tri.max(1)>=0).all(1)]
 for depth in range(24):
  if not len(tri):break
  delta=tri-tri[:,[1,2,0]]
  sq=np.einsum('ijk,ijk->ij',delta,delta)
  far=sq.argmax(1)
  split=sq.max(1)>.62
  p=tri[~split].mean(1)
  if len(p):
   p=p[((p>=0)&(p<size)).all(1)]
   # The base cars contain an integrated door which the display cuts at runtime.
   if i<9 and name in ('Near','Body','body_car','Fascia_Speakers','Door_Controls'):
    x,y,z=(p*pitch+low).T
    p=p[~((x < -cut[i])&(y>.34)&(y<1.17)&(z>-.86)&(z<.51))]
   grid[tuple(p.astype('i').T)]=1
  if not split.any():break
  a=tri[split];j=far[split]
  b=a[np.arange(len(j))[:,None],(j[:,None]+[0,1,2])%3]
  mid=(b[:,0]+b[:,1])*.5
  one=b.copy();b[:,0]=mid;one[:,1]=mid
  tri=np.concatenate((one,b))

def bake(i):
 from itertools import product
 grid=np.zeros(tuple(size),'f')
 for name,v,t in meshes(Path(sys.argv[1])/('%d.dat'%i)):
  if 'Glass' in name or 'Light' in name or name.startswith(('Exhibit','Wheel_F','Wheel_R','windshield','wipers','Brake')):continue
  raster(grid,v,t,i,name)
 # For every voxel trace 26 lattice directions to the closest nearby solid.
 # Along each ray a blocker has an exponential distance falloff. The vertical
 # bias models the ceiling light bank and preserves ambient bounce below it.
 occ=np.zeros_like(grid)
 total=0
 for axis in product((-1,0,1),repeat=3):
  r=np.linalg.norm(axis)
  if r==0:continue
  weight=(1+.38*axis[1]/r)/r
  total+=weight
  k=next(k for k in (2,0,1) if axis[k])
  arr=np.moveaxis(grid,k,0)[::axis[k]]
  arr=arr.copy(order='C')
  rest=[d for j,d in enumerate(axis) if j!=k]
  src=tuple(slice(max(0,d),min(n,n+d)) for d,n in zip(rest,arr.shape[1:]))
  dst=tuple(slice(max(0,-d),min(n,n-d)) for d,n in zip(rest,arr.shape[1:]))
  atten=np.float32(np.exp(-pitch*r/.103))
  for h in range(len(arr)-2,-1,-1):
   np.maximum(arr[h][dst],arr[h+1][src]*atten,out=arr[h][dst])
  occ+=np.moveaxis(arr[::axis[k]],0,k)*weight
 ao=gaussian_filter(occ/total,.91)
 # Offset sampling in the shader discounts the surface itself.
 ao=np.clip((ao-.116)*1.26,0,.77)
 return np.round(ao*255).astype('u1')

def main():
 atlas=np.zeros((size[2]*2,size[1]*2,size[0]*3),'u1')
 with ThreadPoolExecutor(3) as ex:
  for i,volume in enumerate(ex.map(bake,range(12))):
   x=i%3*96;y=i//3%2*80;z=i//6*112
   atlas[z:z+112,y:y+80,x:x+96]=volume.T
   assert 0<volume.mean()<140
   print(i, 'mean',round(volume.mean(),2),'peak',volume.max(),flush=True)
 codec=zlib.compressobj(6,wbits=-15)
 data=codec.compress(atlas.tobytes())+codec.flush()
 Path(sys.argv[2]).write_bytes(data)
 print('volume',atlas.shape,'packed',len(data))
if __name__=='__main__':main()
