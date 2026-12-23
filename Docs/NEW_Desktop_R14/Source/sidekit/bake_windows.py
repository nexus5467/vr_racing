"""Fit one continuous film for driver, passenger and front glass. Coordinates in metres."""
from pathlib import Path
import numpy as np,struct,sys
root=Path(__file__).resolve().parent
src=np.load(root/'panes.npz')
def fit(p,side):
    # Weld vertices split at source UV seams. Rebuild the original outer perimeter.
    points,inds,index=np.unique(np.round(p[:,:,:3].reshape(-1,3),5),axis=0,return_index=True,return_inverse=True)
    tri=index.reshape(-1,3)
    edges=np.stack((tri,np.roll(tri,1,1)),axis=-1).reshape(-1,2)
    pairs,counts=np.unique(np.sort(edges,1),axis=0,return_counts=True)
    a,b=points[pairs[counts==1]].transpose(1,0,2)
    assert len(a)>3
    v=p.reshape(-1,5)[inds]
    # Midpoints and face centres let even the very coarse legacy door panes have an interior.
    verts=[v];ix=tri
    for _ in range(2 if len(tri)<35 else 1):
        n=len(v)
        edges=np.stack((ix,np.roll(ix,-1,1)),axis=-1).reshape(-1,2)
        pairs,ids=np.unique(np.sort(edges,1),axis=0,return_inverse=True)
        a1,b1,c1=ix.T
        d,e,f=(n+ids.reshape(-1,3)).T
        g=n+len(pairs)+np.arange(len(ix))
        v=np.vstack([v,v[pairs].mean(1),v[ix].mean(1)])
        ix=np.vstack([np.c_[s,t,g] for s,t in [(a1,d),(d,b1),(b1,e),(e,c1),(c1,f),(f,a1)]])
    # Closest point on each true boundary segment. Use metric distance for the seal and frit.
    distances=[]
    for s in range(0,len(v),256):
        rel=v[s:s+256,None,:3]-a
        edge=b-a
        u=np.clip(np.sum(rel*edge,axis=2)/np.maximum(np.sum(edge*edge,axis=1),1e-15),0,1)
        distances.append(np.sqrt(((rel-u[:,:,None]*edge)**2).sum(2).min(1)))
    d=np.concatenate(distances)
    assert np.all(np.isfinite(d)) and d.max()>.04
    return np.c_[v,d,np.full(len(v),side)],ix
def bake(source,out):
    with open(source,'rb') as stream,open(out,'wb') as w:
        for i in range(20):
            n,ti,front,width,height=struct.unpack('<iiiff',stream.read(20))
            stream.seek(n*20+ti*2,1)
            q=np.frombuffer(stream.read(front*20),dtype='<f4').reshape(-1,3,5)
            keys=[k for k in src.files if k.startswith('i%d_'%i)]
            if not keys:
                w.write(bytes(8));continue
            allparts=[fit(q,0)]
            for sign in [-1,1]:
                # Select only the existing front-door pane on each side.
                p=max((src[k] for k in keys if np.sign(src[k][:,:,0].mean())==sign),key=lambda a:a[:,:,2].mean())
                p=p.copy()
                p[:,:,0]-=.00185*sign
                h=p[:,:,1]
                uv=np.stack((p[:,:,2],(h-h.min())/np.ptp(h)),axis=-1)
                allparts.append(fit(np.concatenate((p,uv),axis=2),sign))
            v=np.vstack([t[0] for t in allparts])
            offsets=np.cumsum([0]+[len(t[0]) for t in allparts])
            idx=np.vstack([t[1]+k for t,k in zip(allparts,offsets)])
            assert len(v)<65535 and idx.min()>=0 and idx.max()<len(v)
            print(i,len(v),len(idx))
            w.write(struct.pack('<ii',len(v),idx.size))
            w.write(v.astype('<f4').tobytes()); w.write(idx.astype('<u2').tobytes())
if __name__=='__main__':bake(sys.argv[1],sys.argv[2])
