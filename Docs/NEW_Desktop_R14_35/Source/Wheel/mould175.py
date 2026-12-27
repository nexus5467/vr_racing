"""Recreate original raised lettering, edge gradients and periodic rubber grain.
Run mould175.py PATH_TO_R175Mould.bytes [--write]. Checks bytes by default."""
import sys,hashlib
from pathlib import Path
import numpy as np
from scipy.ndimage import gaussian_filter

# Coordinates are in the local face of each letter. Positive vertical is
# radially outwards. Multiple strokes can meet at an interior crossbar.
glyph={
'A':'00 37 60/12 52',
'B':'00 07 47 56 55 44 04/44 53 51 40 00',
'C':'56 47 17 06 01 10 40 51',
'D':'00 07 37 56 51 30 00',
'E':'57 07 00 50/04 44',
'F':'00 07 57/04 44',
'G':'56 47 17 06 01 10 40 51 53 33',
'H':'00 07/50 57/04 54',
'I':'07 47/27 20/00 40',
'J':'07 57 51 40 10 01',
'K':'07 00/02 57/23 50',
'L':'07 00 50',
'M':'00 07 33 67 60',
'N':'00 07 50 57',
'O':'10 01 06 17 47 56 51 40 10',
'P':'00 07 47 56 54 43 03',
'Q':'10 01 06 17 47 56 51 40 10/32 60',
'R':'00 07 47 56 54 43 03/23 50',
'S':'56 47 17 06 05 14 43 52 51 40 10 01',
'T':'07 67/37 30',
'U':'07 01 10 40 51 57',
'V':'07 30 67',
'W':'07 10 34 50 67',
'X':'00 67/07 60',
'Y':'07 33 67/33 30',
'Z':'07 57 00 50',
'8':'14 05 06 17 47 56 55 44 14 03 01 10 40 51 53 44',
}
rows=['VR RACING','GRAND TOUR','SPRINT V8','E TOUR','SUPER SPORT','CITY TOUR',
      'RALLY GRIP','ROADSTER','TRACK DAY','DRIFT R','SPORT R','STREET GT',
      'ALL TERRAIN','TUBELESS','RADIAL','FORGED']
height,width=512,256
y,x=np.mgrid[0:32,0:width].astype(float)+.5
# Moulded letters have a small italic rake and a broad rounded heel.
atlas=np.zeros((height,width,4),np.float64)
for i,name in enumerate(rows):
 line=np.full_like(y,1000.)
 scale=2.78; pitch=8.15
 extent=(len(name)-1)*pitch+5
 left=(width-scale*extent)*.5
 for j,c in enumerate(name):
  if c==' ':continue
  for stroke in glyph[c].split('/'):
   points=[(int(a)+.135*(int(b)-3.5),int(b)) for a,b in stroke.split()]
   for (a,b),(c0,d) in zip(points,points[1:]):
    px=(x-left)/scale-j*pitch-a
    py=(y-16)/scale+3.5-b
    u,z=c0-a,d-b
    h=np.clip((px*u+py*z)/(u*u+z*z),0,1)
    line=np.minimum(line,np.hypot(px-h*u,py-h*z)*scale)
 mark=np.clip((2.63-line)/1.48,0,1)
 mark=mark*mark*(3-2*mark)
 gy,gx=np.gradient(gaussian_filter(mark,.59))
 a=atlas[32*i:32*i+32]
 a[:,:,0]=mark
 a[:,:,1]=.5-.79*gx
 a[:,:,2]=.5-.79*gy
 assert 500<mark.sum()<4600 and not np.any(mark[[0,-1]]) and not np.any(mark[:,[0,-1]])
# Broad cured streaks, mould-release speckles and small carbon granules share
# one scalar channel. Use a spatially periodic filter and deterministic seed.
rng=np.random.default_rng(175)
def grain(sigma):
 v=gaussian_filter(rng.standard_normal((height,width)),sigma,mode='wrap')
 return v/v.std()
atlas[:,:,3]=.50+.116*grain(.48)+.071*grain(1.31)+.049*grain((2.8,8.1))
data=np.uint8(np.round(np.clip(atlas,0,1)*255)).tobytes()
path=Path(sys.argv[1])
if '--write' in sys.argv:path.write_bytes(data)
assert path.read_bytes()==data
print('Mould rows',len(rows),'size',width,height,'RGBA8 bytes',len(data),'SHA256',hashlib.sha256(data).hexdigest())
for i,label in enumerate(rows):print(i,label,int(np.sum(atlas[i*32:i*32+32,:,0]>.5)))
