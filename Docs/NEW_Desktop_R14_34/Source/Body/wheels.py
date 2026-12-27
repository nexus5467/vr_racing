"""Measure conservative front-tyre clearances in chassis space. Dimensions
match the recorded R155 liner fixture, including its full-width cylinder.
Usage: python wheels.py RESOURCES BODY_FOLDER. Unit: mm.
"""
from pathlib import Path
import sys
import numpy as np
from rebuild import read
source,out=map(Path,sys.argv[1:3])
base,faces,_=read((source/"R10Kit.bytes").read_bytes())
def check(data,modified=False):
    v,f,_=read(data);p=v[:,:3]*1000
    if modified:
        changed=np.r_[(base!=v[:len(base)]).any(1),np.ones(len(v)-len(base),bool)]
        def keys(t):
            a,b,c=np.sort(t.astype(np.int64),1).T
            return (a*200000+b)*200000+c
        f=f[(changed[f]).any(1)|~np.isin(keys(f),keys(faces))]
    tri=p[f]
    for side in [-1,1]:
        # Reject triangles whose bounding box is outside the swept cylinder.
        near=((tri[:,:,0]*side).max(1)>350)&(tri[:,:,2].min(1)<1820)&(tri[:,:,2].max(1)>896)&(tri[:,:,1].min(1)<720)
        panel=tri[near]
        for lift in [0,12,20]:
            hub=np.array([side*830,309+lift,1357.7])
            local=panel-hub
            # A lower bound on distance from each triangle to the cylinder,
            # using its projection on the triangle centre's radial direction
            # and the projection along the tyre axis.
            def gap(row,yaw):
                s,c=np.sin(np.deg2rad(yaw)),np.cos(np.deg2rad(yaw))
                X=row[:,:,0]*c-row[:,:,2]*s
                Z=row[:,:,0]*s+row[:,:,2]*c;Y=row[:,:,1]
                u,w=Y.mean(1),Z.mean(1)
                radius=(Y*u[:,None]+Z*w[:,None])/np.maximum(.001,np.hypot(u,w))[:,None]
                return np.maximum((X*np.sign(X.mean(1))[:,None]).min(1)-141,radius.min(1)-360.3)
            values=[]
            # Split only facets whose orientation makes the bound inconclusive.
            for yaw in (-40,-30,-20,-10,0,10,20,30,40):
                a=local;m=1.e9
                for n in range(6):
                    bound=gap(a,yaw)
                    if bound.min()>0 or n==5:
                        m=min(m,bound.min());break
                    m=min(m,bound[bound>0].min(initial=1.e9))
                    bad=a[bound<=0]
                    j=np.argmax(np.linalg.norm(bad-np.roll(bad,-1,axis=1),axis=2),axis=1)
                    i=np.arange(len(j));mid=.5*(bad[i,j]+bad[i,(j+1)%3])
                    left=bad.copy();right=bad.copy()
                    left[i,j]=mid;right[i,(j+1)%3]=mid
                    a=np.vstack([left,right])
                values.append(m)
            print(side,lift,np.round(values,2),flush=True)
for name in ('R10Kit','R174Driver','R174Studio'):
    print(name)
    data=((source if name=='R10Kit' else out)/(name+'.bytes')).read_bytes()
    check(data)
    if name!='R10Kit':
        print('changed regions only');check(data,True)
