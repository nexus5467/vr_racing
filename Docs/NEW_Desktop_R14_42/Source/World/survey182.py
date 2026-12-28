"""Offline pass. Select lit mountain surfaces visible above guardrails from stage 1.
python survey182.py PATH_TO_R14/LightBase/survey.dat PATH_TO_R14/high160b
Output a compact, auditable set of terrain witnesses for mountain182.py.
"""
from pathlib import Path
import numpy as np,struct,sys
from scipy.spatial import cKDTree
out=Path(__file__).resolve().parent
parent=Path(sys.argv[2])
terrain=[];obstacles=[]
with Path(sys.argv[1]).open('rb') as f:
    f.read(12)
    def read():return struct.unpack('<i',f.read(4))[0]
    for i in range(1,474):
        n=read()
        if n<0:f.seek(24,1);continue
        v=np.fromfile(f,'<f4',3*n).reshape(-1,3)
        faces=[np.fromfile(f,'<i4',read()).reshape(-1,3) for j in range(read())]
        if i<456 or not faces:continue
        (terrain if i==473 else obstacles).append(v[np.vstack(faces)])
assert len(v)==265608
Y=np.array([0.,1.,0.])
def unit(v):return v/max(np.linalg.norm(v),1e-8)
route=np.load(parent/'track.npz')['route']
q=route[route[:,0]==1,1:4]
road=cKDTree(route[:,1:4])
old=np.load(parent/'anchors.npz')
# Collect projections of pre-existing boulders and trees. Do not root a new grove inside one.
taken=old['pos'][old['stage']==1]
prior=cKDTree(taken)
height=old['h'][old['stage']==1]
tri=np.vstack(terrain+obstacles)
cnt=len(terrain[0])
cc=tri.mean(1)
bounds=np.linalg.norm(tri-cc[:,None],axis=-1).max(1)
candidates=np.where(cKDTree(q).query(cc)[0]<90+bounds)[0]
cc=cc[candidates];bounds=bounds[candidates]
tree=cKDTree(cc)
rng=np.random.default_rng(340182)
points=[]
for j in range(4,len(q)-4,4):
    m=2*j
    if not (890<m<1490 or 1920<m<2310 or 2900<m<3450 or 3900<m<4610):continue
    eye=q[j]+Y*1.24
    f=unit(q[j+4]-q[j-4]);s=unit(np.cross(Y,f))
    local=np.array(tree.query_ball_point(eye,90+np.max(bounds)),int)
    if not len(local):continue
    x=cc[local]-eye
    mask=(x@f+bounds[local]>0)&(np.linalg.norm(x,axis=1)-bounds[local]<90)&(x[:,1]+bounds[local]>-.032*np.linalg.norm(x,axis=1))
    idx=candidates[local[mask]]
    if not len(idx) or np.min(idx)>=cnt:continue
    a,b,c=tri[idx].astype(float).transpose(1,0,2)
    u=b-a;v=c-a
    n=np.cross(u,v)
    t=eye-a
    det=-np.sum(n*t,axis=1)
    U=np.cross(t,v);V=np.cross(u,t)
    # Use signed ray/plane distance, followed by the two barycentric weights.
    for yaw,al in zip(rng.uniform(.243,.92,74)*rng.choice([-1,1],74),rng.uniform(.06,.363,74)):
        vec=unit(f*np.cos(yaw)+s*np.sin(yaw)+Y*al)
        dot=n@vec
        dist=det/np.where(abs(dot)>1e-10,dot,1e30)
        sample=np.where((dist>0)&(dist<90))[0]
        if not len(sample):continue
        baryU=(U[sample]@vec)/dot[sample];baryV=(V[sample]@vec)/dot[sample]
        yes=sample[(baryU>0)&(baryV>0)&(baryU+baryV<1)]
        if not len(yes):continue
        hit=yes[np.argmin(dist[yes])]
        d=dist[hit]
        if idx[hit]>=cnt or d<22:continue
        p=eye+vec*d;normal=unit(n[hit])
        if normal@vec>0:normal=-normal
        if normal[1]<-.08 or normal@vec>-.26:continue
        points.append((m,d,yaw,p,normal,idx[hit]))
pos=np.array([a[3] for a in points])
distance,near=road.query(pos)
priorDist,priorId=prior.query(pos)
margin=np.minimum(distance-route[near,4]*.5-4.8,priorDist-.29*height[priorId])
ok=margin>1.32
keepers=np.where(ok)[0]
np.savez_compressed(out/'survey182.npz',station=np.array([a[0] for a in points])[ok],
    dist=np.array([a[1] for a in points])[ok],yaw=np.array([a[2] for a in points])[ok],pos=pos[ok],
    normals=np.array([a[4] for a in points])[ok],margin=margin[ok],surface=tri[[points[i][5] for i in keepers]],
    route=route)
print('eligible',len(keepers),'of',len(points))
for m in range(0,4800,100):
    pool=[points[k] for k in keepers if m<=points[k][0]<m+100]
    if not pool:continue
    print(m,len(pool),int(np.mean([a[1] for a in pool])),sum(a[4][1]>.55 for a in pool),sum(a[2]<0 for a in pool))
