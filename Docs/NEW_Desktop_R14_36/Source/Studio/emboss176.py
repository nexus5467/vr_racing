"""NEW R14.36. Seamless grain normal, height and valley roughness.
python -B emboss176.py R176Hide.bytes
The tile covers 154 mm. Work in micrometres before packing slopes.
"""
from pathlib import Path
import sys,hashlib,numpy as np
from scipy.ndimage import gaussian_filter
from scipy.spatial import cKDTree
rng=np.random.default_rng(176835)
n=512
y,x=np.mgrid[:n,:n].astype('float64')
def noise(s):
 a=gaussian_filter(rng.normal(size=(n,n)),s,mode="wrap")
 return a/a.std()
def hide(a,b):
 pts=rng.random((a*b,2))*[a,b]
 uv=np.stack([x*a/n+noise(12)*.31,y*b/n+noise(16)*.28],-1)%[a,b]
 d,ids=cKDTree(pts,boxsize=(a,b)).query(uv,k=2)
 edge=(d[:,:,1]-d[:,:,0])
 crown=1-np.exp(-4.1*edge)
 corr=rng.normal(size=len(pts))[ids[:,:,0]]
 return gaussian_filter(crown+.102*corr,.55,mode="wrap")
macro=hide(57,79)
pores=hide(109,132)
broad=noise(9)
height=37*macro+13*pores+1.75*noise(.55)+3*broad
slope=np.stack([np.roll(height,-1,k)-np.roll(height,1,k) for k in (1,0)],-1)/(2*154000/n)
rough=.54-.19*(macro-.48)+.038*broad+.025*noise(1.2)
out=np.concatenate([.5-slope*9.5,(height[:,:,None]-height.mean())/88+.5,rough[:,:,None]],2)
buf=np.uint8(np.round(out.clip(0,1)*255)).tobytes()
assert len(buf)==n*n*4 and np.isfinite(out).all()
Path(sys.argv[1]).write_bytes(buf)
print('512 x 512 linear tile, pitch mm',154/n,'height std um',height.std(),'slope rms',np.sqrt(np.mean(slope*slope)))
print('clamped fraction',np.mean((out>1)|(out<0)),hashlib.sha256(buf).hexdigest())
