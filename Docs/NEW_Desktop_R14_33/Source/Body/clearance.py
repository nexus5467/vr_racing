"""NEW R14.33. Standalone clearance check in static 812 chassis coordinates.
Run python clearance.py RESOURCES [KIT]; uses Python, NumPy and SciPy.
The predecessor R14.29 Body/clearance.py supplied the R152 layout, signed
door mask and broad-phase sweep method. No Unity, GPU or writes required.
"""
from pathlib import Path
import numpy as np
from scipy.spatial import cKDTree
import struct,sys,zlib
from contours import parse,recover,length,dot
folder=Path(sys.argv[1])
new=(Path(sys.argv[2]) if len(sys.argv)>2 else folder/'R10Kit.bytes').read_bytes()
orig=parse(recover(new))
fitted=parse(new)
v=orig[0][0][:,:3]
p=fitted[0][0][:,:3]
moving=np.flatnonzero(length(p-v)>0)
a=v[moving]
d=p[moving]-a
tree=cKDTree(a+d*.5)
extent=length(d).max()*.5
def check(name,part,skip_self=False):
    data,idx=part
    tri=data[:,:3][idx]
    centres=tri.mean(1)
    radius=length(tri-centres[:,None]).max(1)
    buckets=np.ceil(np.log2(np.maximum(radius,1.e-6))).astype(int)
    total=0;crossed=[]
    for bucket in np.unique(buckets):
        selected=np.flatnonzero(buckets==bucket)
        for lo in range(0,len(selected),640):
            sample=selected[lo:lo+640]
            found=tree.query_ball_point(centres[sample],2.0**bucket+extent+1.e-7)
            counts=np.fromiter(map(len,found),dtype=int)
            if counts.sum()==0:continue
            row=np.repeat(sample,counts)
            at=np.concatenate([x for x in found if len(x)])
            if skip_self:
                keep=(idx[row]!=moving[at,None]).all(1)
                row,at=row[keep],at[keep]
            X,Y,Z=tri[row].transpose(1,0,2)
            E=Y-X;F=Z-X
            J=np.cross(d[at],F)
            det=dot(E,J)
            inv=np.divide(1,det,where=abs(det)>1e-17,out=np.zeros_like(det))
            W=a[at]-X
            U=dot(W,J)*inv
            K=np.cross(W,E)
            V=dot(d[at],K)*inv
            T=dot(F,K)*inv
            hit=(U>=0)&(V>=0)&(U+V<=1)&(T>1.e-7)&(T<1-1.e-7)
            total+=len(hit);crossed.extend(moving[at[hit]].tolist())
    print(name, len(idx),"facets",total,"candidate pairs",len(set(crossed)),"crossing samples")
    assert not crossed,(name,crossed[:12])
print("Moving shell vertices",len(moving))
for j in (7,8,9):check("R10 part "+str(j),fitted[j])
raw=(folder/"R155AeroData.bytes").read_bytes()
nv,ni=struct.unpack_from("<ii",raw)
check("R155 aero",(np.frombuffer(raw,"<f4",nv*7,8).reshape(-1,7).astype(float),
                  np.frombuffer(raw,"<i4",ni,8+nv*28).reshape(-1,3)))
data=zlib.decompress((folder/'R152FrontOptics.bytes').read_bytes(),-15)
amount,nv,ni=struct.unpack_from('<iii',data)
assert amount==12
verts=np.frombuffer(data,dtype=np.dtype([('p','<i2',3),('uv','i1',3)]),offset=12,count=nv)['p']*.0001-[-.006969452,.05169989,.016266823]
tri=np.frombuffer(data,'<u2',offset=12+9*nv,count=ni).reshape(-1,3)
check("R152 optics",(verts,tri))
check("other original shell faces",orig[0],True)
check("other new shell faces",fitted[0],True)
def door(p):
    x,y,z=p.T;low=y-.223;h=np.clip((y-.844)/(1.05-.844),0,1)
    t=np.clip((y-.864)/(.952-.864),0,1)
    front=np.minimum(.304-z-h*.067-.075*np.clip(1-low*5,0,1),.291-z-.122*t*t*(3-2*t))
    rear=z+1.01-.17*np.clip(1-low*2.25,0,1)-.048*h
    return np.minimum.reduce([-x-.639,low,1.015-y,front,rear])
d0,d1=door(v),door(p)
for edge in [-.0008,.0008]:
    assert np.array_equal(d0>edge,d1>edge)
print("Door cut classification unchanged.")
