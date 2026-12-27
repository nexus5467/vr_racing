"""Replay R14.35's local vertex displacement on the 36 shipped wheel meshes.
This test measures the support plane in normalized 325 mm wheel coordinates.
It does not run the physics engine. Requires numpy, accepts Resources directory.
"""
import sys,struct
from pathlib import Path
import numpy as np

root=Path(sys.argv[1])
meshes=[(root / x).read_bytes() for x in ('R155RimData.bytes','R174Rims.bytes')]
flanges=np.array([253,227,247,259,217,235,251,246,239,207,243,196])*.001

def fetch(style,lod):
    data=meshes[int(lod>0)]
    index=style*2 if lod==0 else style+12*(lod-1)
    off=struct.unpack_from('<I', data,4+4*index)[0]
    n,t=struct.unpack_from('<II',data,off)
    src=np.frombuffer(data,'(3,)<i2,(3,)i1,(4,)u1,u1,u1',n,off+8)
    sel=np.isin(src['f3'],(3,4))
    assert np.any(sel)
    return src['f0'][sel].astype(float)*1e-5

def ss(lo,hi,x):
    t=np.clip((x-lo)/(hi-lo),0,1)
    return t*t*(3-2*t)

def evaluate(p,flange):
    x=p[:,0]
    radius=np.linalg.norm(p[:,1:],axis=1)
    crown=flange+(.310-flange)*.63
    wall=ss(flange+.002,crown,radius)*(1-ss(.297,.320,radius))
    channel=np.where((abs(x)<.071)&(radius>.319),np.maximum(0,.325-radius),0)
    lo=np.inf
    hi=-np.inf
    width=0.
    patch=[]
    angles=.031+np.arange(29)*(2*np.pi/29)
    for force in (.35,1,2.2):
        load=np.clip(.55*force,0,1)
        d=.325*(.030+.015*(.259-flange)/.063)*min(1.56,np.sqrt(force))
        softness=.0012+.00068*load
        span=[]
        for tilt in (-.055,0,.055):
            h=np.sin(tilt)
            side=np.clip(.5+np.sign(x)*h*1.83,0,1)
            dot=np.cos(tilt)*(p[:,1]*np.cos(angles[:,None])+p[:,2]*np.sin(angles[:,None]))
            weight=ss(.869-.124*load,.986-.015*load,-dot/np.maximum(.1,radius))
            bulge=weight*wall*(1.1-.2*side)
            disp=np.sign(x)*min(.0085,.38*d)*bulge
            width=max(width,np.max(abs(disp)))
            depth=(x+disp)*h+dot
            overlap=d-.325-depth+channel
            lift=np.maximum(0,overlap)+np.maximum(0,softness-abs(overlap))**2/(4*softness)
            gap=depth+np.maximum(lift,.13*d*bulge)+.325-d
            lo=min(lo,gap.min())
            hi=max(hi,gap.min(axis=1).max())
            if tilt==0:
                along=p[:,2]*np.cos(angles[:,None])-p[:,1]*np.sin(angles[:,None])
                at=gap<.0007
                band=np.where(at,along,-np.inf).max(axis=1)-np.where(at,along,np.inf).min(axis=1)
                span.extend(band)
        patch.append(round(float(np.mean(span)*1000),3))
    assert lo>=-1e-8 and hi<.0007,(lo,hi)
    assert width<.0091 and patch[2]>=patch[1]>=patch[0]>0
    return [round(float(q)*1000,6) for q in (lo,hi,width)]+patch

print('style,lod,min_gap_mm,worst_support_gap_mm,max_bulge_mm,span_035_mm,span_100_mm,span_220_mm')
for idx in range(12):
    for level in range(3):
        print(idx,level,*evaluate(fetch(idx,level),flanges[idx]),sep=',')
