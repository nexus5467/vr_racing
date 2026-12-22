"""Generate tileable materials in linear space. Channels: hide, brushed alloy, walnut, fibre."""
from pathlib import Path
import numpy as np
from scipy.ndimage import gaussian_filter
from scipy.spatial import cKDTree
n=512
rng=np.random.default_rng(49612)
y,x=np.mgrid[:n,:n].astype(float)
def noise(scale):
 v=gaussian_filter(rng.standard_normal((n,n)),scale,mode="wrap")
 return v/max(1e-6,v.std())
dist=cKDTree(rng.random((4400,2))*n,boxsize=n).query(np.stack(((x+.56*noise(1.8))%n,(y+.58*noise(2))%n),2),k=2)[0]
hide=.55+.23*np.tanh(dist[:,:,1]-dist[:,:,0]-1.2)+.074*noise(.42)+.04*noise(9)
metal=.5+.124*noise((.45,14))+.055*noise((1,56))+.03*noise(.25)
z=y*.46+noise((9,54))*2.1+.54*noise((2.5,27))
wood=.50+.13*np.sin(z*2*np.pi*37/(n*.46))+.1*noise((2,28))+.075*noise((18,51))+.027*noise(.61)
fabric=.51+.182*np.cos((x+y)*np.pi/4)*np.cos((y-x)*np.pi/6.4)+.109*noise(.35)+.049*noise(5)
Path('R12Grain.bytes').write_bytes(np.clip(np.stack([hide,metal,wood,fabric],axis=2)*255,0,255).astype('uint8').tobytes())
