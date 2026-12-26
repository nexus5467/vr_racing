"""Offline R14.16 body checks; usage:
python body156_check.py R10Kit.bytes R155AeroData.bytes [shape/004.dat]
The optional 004.dat is the original 812 donor vertex/submesh capture.
No dependency on the authoring scene or project paths.
"""
import argparse
from pathlib import Path
import struct
import numpy as np
from body156 import dot,length,unit,areas,read_part,CHAINS,REAR
cli=argparse.ArgumentParser(description=__doc__)
cli.add_argument('kit',type=Path)
cli.add_argument('aero',type=Path)
cli.add_argument('source',type=Path,nargs='?')
args=cli.parse_args()
p,t,remain=read_part(args.kit.read_bytes())
assert p.shape==(61810,7) and t.shape==(111043,3)
assert np.min(dot(areas(p[:,:3],t),p[t,3:6].mean(1)))>0
for j in range(1,10):
    v,k,remain=read_part(remain)
    assert k.min()>=0 and k.max()<len(v) and np.isfinite(v).all()
    if j==1:
        assert len(k)==16576 and np.min(v[:,1])>.51
assert not remain
u,w=np.hstack(CHAINS+REAR)
dist=length(p[u,:3]-p[w,:3])*1000
print('Old join residual mm p50,p95,max',np.percentile(dist,[50,95,100]).round(4))
a,tri,end=read_part(args.aero.read_bytes())
assert not end and len(a)==29472 and len(tri)==32364
assert np.min(dot(areas(a[:,:3],tri),a[tri,3:6].mean(1)))>0
assert np.max(abs(length(a[:,3:6])-1))<2e-5
assert np.sum(a[tri[:,0],6]>=7)==10560
print('10 kit sections, surface orientation and welds checked')
if args.source:
    data=args.source.read_bytes()
    n,m=struct.unpack_from('<ii',data)
    assert (n,m)==(45471,22)
    pos=np.frombuffer(data,'<f4',3*n,8).reshape(-1,3)*1000
    index=8+12*n
    source=[]
    for j in range(m):
        count=struct.unpack_from('<i',data,index)[0]
        face=np.frombuffer(data,'<i4',count,index+4).reshape(-1,3)
        if j==7:
            assert np.array_equal(face[[178,1152,2208],0],[31277,32355,33444])
            assert np.array_equal(face[[497,1471,2719],2],[31692,32770,33849])
            face=np.vstack([face[:178],face[498:1152],face[1472:2208]])
        if j>0:source.append(face)
        index+=count*4+4
    original=pos[np.vstack(source)]
    # Sample both inlet walls and the recess behind them. Each inner wall
    # section is piecewise linear in the sleeve depth. The local axis
    # follows the deflection of the two inboard silencers.
    for side in (-1,1):
        for x in (575,687):
            axis=np.array([side*.18,0,-.984])
            axis/=np.linalg.norm(axis)
            origin=np.array([side*x-9,382,-2277+(x-575)*.448+7*side])
            up=np.array([0,1,0])
            mat=np.stack([np.cross(axis,up),up,-axis]).T
            local=(original-origin)@mat
            sel=(local[:,:,2].max(1)>-5)&(local[:,:,2].min(1)<120)&(local[:,:,:2].min(1)<85).all(1)&(local[:,:,:2].max(1)>-85).all(1)
            A,B,C=local[sel].transpose(1,0,2)
            # 129 x 129 barycentric grid on each candidate donor triangle.
            points=np.concatenate([(1-u)*A+u*(B*(1-s)+C*s) for u in np.linspace(0,1,129) for s in np.linspace(0,1,129)])
            s=points[(points[:,2]>0)&(points[:,2]<117)]
            if not len(s):continue
            d=s[:,2]
            if x==575:s[:,0]-=.235*side*np.maximum(0,d-18)
            bore=np.interp(d,[0,4.8,18,68,79,92,112,113,116,117],[41,40.9,40.7,39.6,36.9,30,28,23,11,0])
            margin=np.hypot(s[:,0],s[:,1])-bore
            print('Pipe',side*x,'nearest sampled donor clearance inside throat mm',float(margin.min().round(3)))
            assert margin.min()>0
