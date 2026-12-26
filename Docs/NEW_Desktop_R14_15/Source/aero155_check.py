"""Conservative liner check against the rolling envelope, in millimetres.
Runs against the baked mesh and the recorded R14.15 812 chassis positions.
The full-width tyre cylinder encloses the rounded tread at every spin angle.
"""
import numpy as np,struct,sys
from pathlib import Path
data=Path(sys.argv[1]).read_bytes()
count,length=struct.unpack_from('<ii',data)
v=np.frombuffer(data,'<f4',count*7,8).reshape(-1,7).astype(float)
t=np.frombuffer(data,'<i4',length,8+28*count).reshape(-1,3)
assert len(data)==8+28*count+4*length and t.max()<count and t.min()>=0
a=v[t,:3]*1000
assert np.isfinite(v).all() and abs(np.linalg.norm(v[:,3:6],axis=1)-1).max()<1e-5
cross=np.cross(a[:,1]-a[:,0],a[:,2]-a[:,0])
assert np.min((cross*v[t,3:6].mean(1)).sum(1))>0
print('positions, normals, indices, triangle winding OK')
# For each liner triangle, a separating plane along the averaged radial
# vector, or along the spin axis, bounds separation from the solid tyre.
# A positive answer certifies all points, not only the sampled vertices.
def gap(a,hub,half,radius,yaw,level=0):
    p=a-hub
    sn,cs=np.sin(np.deg2rad(yaw)),np.cos(np.deg2rad(yaw))
    x=p[:,:,0]*cs-p[:,:,2]*sn
    y=p[:,:,1]
    z=p[:,:,0]*sn+p[:,:,2]*cs
    xm=x.mean(1)
    ym=y.mean(1)
    zm=z.mean(1)
    rad=(y*ym[:,None]+z*zm[:,None])/np.maximum(np.hypot(ym,zm)[:,None],1e-6)
    ax=(x*np.sign(xm)[:,None]).min(1)-half
    distance=np.maximum(rad.min(1)-radius,ax)
    if level==13 or distance.min()>6:return distance.min()
    bad=a[distance<=6]
    j=np.argmax(np.linalg.norm(bad-np.roll(bad,-1,axis=1),axis=2),axis=1)
    i=np.arange(len(bad));m=(bad[i,j]+bad[i,(j+1)%3])*.5
    u,w=bad.copy(),bad.copy()
    u[i,j]=m;w[i,(j+1)%3]=m
    return min(np.min(distance[distance>6],initial=np.inf),gap(np.vstack([u,w]),hub,half,radius,yaw,level+1))
for axle in [1,-1]:
    front=axle==1
    for side in [-1,1]:
        part=a[(v[t[:,0],6]>=4)&(v[t[:,0],6]<=5)&(a[:,0,0]*side>0)&(a[:,0,2]*axle>0)]
        half=141 if front else 145
        radius=360.3 if front else 368.9
        hub=np.array([side*(830 if front else 850),309 if front else 319,1357.7 if front else -1353.5])
        for travel in [0,12,20]:
            results=[gap(part,hub+[0,travel,0],half,radius,yaw) for yaw in (range(-40,41) if front else [0])]
            print('F' if front else 'R',side,'compression',travel,'mm, conservative clearance bound',round(min(results),2))
