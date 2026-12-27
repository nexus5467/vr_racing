"""NEW R14.28. Audit the actual 20 Hz poses and inter-frame estimates.
python proximity.py --resources PATH/TO/Resources --out DIR LOG_pose.csv[.gz] ...
No game-log collision or overlap counters are required.
"""
import argparse,csv,gzip,sys,re,struct,hashlib
from pathlib import Path
import numpy as np
here=Path(__file__).resolve().parent
ap=argparse.ArgumentParser(description=__doc__)
ap.add_argument('poses',nargs='*',type=Path)
ap.add_argument('--out',type=Path,default=Path.cwd())
ap.add_argument('--resources',type=Path,help='Read near-LOD bodies for independent projected hull confirmation')
ap.add_argument('--archive',action='store_true',help='Read the bundled representative poses from Raw')
args=ap.parse_args()
files=sorted((here/'Raw').glob('*_pose.csv*')) if args.archive else args.poses
assert files, 'No pose records'
args.out.mkdir(parents=True,exist_ok=True)
dims=[(2.382,1.065),(2.46,1.055),(2.247,1.05),(2.46,1.055),(2.247,1.05),(2.12,.91),(2.32,1.01),(2.382,1.065)]
names=['R162Pack','R163Fastback','R163Rally','R163Fastback','R163Rally','R166PG86','R166S34','R162Pack']
hulls={}
def point_set(name,groups):
    raw=(args.resources/(name+'.bytes')).read_bytes()
    cursor=0
    chunks=[]
    for _ in range(groups):
        n,m=struct.unpack_from('<II',raw,cursor)
        assert 0<n<=65535 and m%3==0
        vertices=np.frombuffer(raw,'<f4',n*7,cursor+8).reshape(n,7)
        indices=np.frombuffer(raw,'<i4',m,cursor+8+n*28)
        assert indices.min()>=0 and indices.max()<n
        chunks.append(vertices[np.unique(indices)][:,[0,2]].astype(float))
        cursor+=8+n*28+m*4
    return np.vstack(chunks)
def hull(i):
    if i not in hulls:
        cloud=point_set(names[i],1)
        if i==7:cloud=np.vstack([cloud,point_set('R10Kit',2)])
        pts=sorted(set(map(tuple,cloud)))
        def half(seq):
            h=[]
            for x,z in seq:
                while len(h)>1:
                    u,v=h[-2];p,q=h[-1]
                    if (p-u)*(z-v)-(q-v)*(x-u)>0:break
                    h.pop()
                h.append((x,z))
            return h[:-1]
        hulls[i]=np.array(half(pts)+half(reversed(pts)))
    return hulls[i]
def normalize(a):
    return a/np.maximum(1e-10,np.linalg.norm(a,axis=-1,keepdims=True))
def rot(f):return np.stack([f[...,1],-f[...,0]],axis=-1)
def dot(x,y):return (x*y).sum(axis=-1)
def hull_gap(i,j,d,f,g):
    # Translate to a common origin before projection, preserving precision.
    a=hull(i)@np.stack([rot(f),f])
    b=hull(j)@np.stack([rot(g),g])+d
    e=np.vstack([p-np.roll(p,1,0) for p in (a,b)])
    normal=normalize(rot(e))
    u=a@normal.T;v=b@normal.T
    return np.maximum(u.min(0)-v.max(0),v.min(0)-u.max(0)).max()
def interpolated(data,k,weight):
    return data[k] if weight==0 else data[k]+weight*(data[k+1]-data[k])
def obb(d,f,g,wh1,wh2):
    r,s=rot(f),rot(g)
    l1,w1=wh1;l2,w2=wh2
    def project(t):
        return abs(dot(d,t))-l1*abs(dot(f,t))-l2*abs(dot(g,t))-w1*abs(dot(r,t))-w2*abs(dot(s,t))
    return np.maximum.reduce([project(axis) for axis in (f,g,r,s)])
def tags(f):
    tag=f.name.split('_pose.csv')[0]
    match=re.search(r'Car(\d+)',tag,re.I)
    slot=int(match[1]) if match else 0
    for file in (f.with_name(tag+'.log'),here.parent.parent/'Reports'/(tag+'.txt')):
        if file.is_file():
            t=file.read_text('utf8',errors='ignore')
            probe=re.search(r'^R16[78] CAR (\d+)',t,re.M)
            if probe:slot=int(probe[1])
            break
    return tag,slot
def inspect(f):
    tag,slot=tags(f)
    with (gzip.open if f.suffix=='.gz' else open)(f,'rb') as stream:
        data=stream.read()
    cols=data.splitlines()[0].decode('utf-8-sig').strip().lower()
    assert cols=='tick,m,id,s,x,y,z,fx,fy,fz',(f,cols)
    import io
    a=np.loadtxt(io.BytesIO(data),skiprows=1,delimiter=',')
    assert a.shape[1]==10 and np.isfinite(a).all()
    size=int(np.sum(a[:,0]==a[0,0]))
    assert size in (4,6,8),size
    a=a.reshape(-1,size,10)
    tick=a[:,0,0].astype(int)
    m=a[:,0,1]
    ids=list(range(size-1))+[7]
    assert np.all(a[:,:,0]==tick[:,None]) and np.all(a[:,:,2]==ids) and np.all(np.diff(tick)>0)
    assert np.max(abs(a[:,:,1]-m[:,None]))<.001
    positions=a[:,:,4:7]
    orientations=a[:,:,7:10]
    station=a[:,:,3]
    # Gate-waiters are deliberately hidden. Exclude only parked mouths;
    # do not hide the adjacent road or filter out entire stages.
    valid=abs(station-1218)>.005
    valid&=np.linalg.norm(orientations,axis=-1)>.9
    good=(np.diff(tick)==1)[:,None]&valid[:-1]&valid[1:]
    good&=abs(np.diff(station,axis=0))<10
    good&=np.linalg.norm(np.diff(positions,axis=0),axis=-1)<9
    dimensions=dims.copy()
    if slot:dimensions[7]=({9:2.12,10:2.32}.get(slot,2.52),1.12)
    seen=np.zeros(2,int);neg=np.zeros(2,int);stacked=np.zeros(2,int)
    worst=np.full(2,np.inf);closest=np.full(2,np.inf)
    loc=['',''];unresolved=0;hull_bad=0;box_hits=[]
    for ai,i in enumerate(ids[:-1]):
        for aj in range(ai+1,size):
            j=ids[aj]
            d=positions[:,aj]-positions[:,ai]
            # Broad phase over entire relative segment before evaluating
            # midpoint and quarter steps. Separate decks only by actual
            # height and positions, never by route or by station alone.
            direct=valid[:,ai]&valid[:,aj]&(dot(d,d)<64)
            change=np.diff(d,axis=0)
            tau=np.clip(-dot(change,d[:-1])/np.maximum(1e-12,dot(change,change)),0,1)
            near=d[:-1]+tau[:,None]*change
            sub=good[:,ai]&good[:,aj]&(dot(near,near)<64)
            for step in (0,.25,.5,.75):
                mode=int(step>0)
                index=np.flatnonzero(sub if mode else direct)
                if not len(index):continue
                delta=interpolated(d,index,step)
                mask=abs(delta[:,1])<1.5
                stacked[mode]+=int(sum(~mask))
                index=index[mask]
                if not len(index):continue
                delta=delta[mask][:,[0,2]]
                p=normalize(interpolated(orientations[:,ai],index,step)[:,[0,2]])
                q=normalize(interpolated(orientations[:,aj],index,step)[:,[0,2]])
                z=obb(delta,p,q,dimensions[i],dimensions[j])
                seen[mode]+=len(index)
                k=int(np.argmin(z))
                if z[k]<worst[mode]:
                    worst[mode]=z[k];loc[mode]=f'{i}/{j}@{tick[index[k]]+step:.2f}'
                for h in np.flatnonzero(z<0):
                    neg[mode]+=1;at=index[h]
                    mesh=None
                    if args.resources and not (slot and j==7):
                        mesh=hull_gap(i,j,delta[h],p[h],q[h])
                        closest[mode]=min(closest[mode],mesh)
                        hull_bad+=int(mesh<0)
                    else:unresolved+=1
                    at_m=float(interpolated(m,at,step))
                    center=interpolated(positions[:,ai],at,step)[[0,2]]
                    box_hits.append([tag,slot,tick[at]+step,round(at_m,3),i,j,round(float(z[h]),5),
                                     *center,*p[h],*(center+delta[h]),*q[h],'' if mesh is None else round(float(mesh),5)])
    def val(x):return round(float(x),5) if np.isfinite(x) else ''
    row=[tag,slot,size,len(tick),int(tick[0]),int(tick[-1]),int(sum(np.diff(tick)>1)),int(np.sum(~valid)),int(np.sum(~good)),
         *seen,*stacked,*neg,*map(val,worst),*loc,*map(val,closest),hull_bad,unresolved,hashlib.sha256(data).hexdigest()]
    return row,box_hits
with (args.out/'proximity.csv').open('w',encoding='utf8',newline='') as results,(args.out/'overlap.csv').open('w',encoding='utf8',newline='') as hitfile:
    out=csv.writer(results,lineterminator='\n')
    hits=csv.writer(hitfile,lineterminator='\n')
    out.writerow('test slot cars ticks first last breaks unavailable_car_frames skipped_car_intervals observed_pairs interpolated_pairs other_height_obs other_height_interp alerts_obs alerts_interp minimum_obs_m minimum_interp_m where_obs where_interp hull_obs_m hull_interp_m hull_negative unresolved sha256'.split())
    hits.writerow('test slot tick metres i j margin x1 z1 fx1 fz1 x2 z2 fx2 fz2 meshMargin'.split())
    for file in files:
        summary,issues=inspect(file)
        out.writerow(summary);hits.writerows(issues)
        print(summary[0],summary[3],'steps, near pairs',*summary[9:11],'box alerts',*summary[13:15],'minimum',*summary[15:19],'mesh alerts',summary[-3],'unresolved',summary[-2])
