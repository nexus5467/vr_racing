"""Offline stripe reflection diagnostic, top original, bottom baked.
Run in the same directory as R14Kit.bytes and shell153.bytes.
This preview isolates the body shell and excludes the engine materials.
"""
from shell153 import Path, load, areas, dot, np, unit
from PIL import Image
def render(file,eye,target,zoom):
    a,t=load(Path(file).read_bytes())
    p=a[:,:3]; n=a[:,3:6]
    forward=np.array(target)-eye
    forward/=np.linalg.norm(forward)
    right=np.cross(forward,[0,1,0]);right/=np.linalg.norm(right)
    up=np.cross(forward,right)
    W,H=1050,490
    d=(p-eye)@np.stack([right,up,forward]).T
    xy=d[:,:2]/d[:,2,None]*zoom+[W/2,H/2]
    start=np.maximum(0,np.ceil(xy[t].min(1)).astype(int))
    size=np.minimum([W,H],1+np.floor(xy[t].max(1)).astype(int))-start
    count=np.prod(size.clip(0,None),1)*(dot(areas(p,t),eye-p[t[:,0]])>0)
    buff=np.zeros((W*H,3))+20;dist=np.full(W*H,np.inf)
    for block in np.array_split(np.flatnonzero(count),25):
        if len(block)==0:continue
        ids=np.repeat(block,count[block])
        idx=np.arange(len(ids))-np.repeat(np.cumsum(count[block])-count[block],count[block])
        area=np.c_[idx%size[ids,0],idx//size[ids,0]]+start[ids]
        coords=xy[t[ids]]
        x,y,z=(coords-area[:,None]).transpose(1,0,2)
        def cross(b,c):return b[:,0]*c[:,1]-b[:,1]*c[:,0]
        w=np.c_[cross(y,z),cross(z,x),cross(x,y)]
        w/=np.maximum(1e-10,abs(w.sum(1)))[:,None]*np.where(w.sum(1)>0,1,-1)[:,None]
        inside=(w>=0).all(1)
        q=t[ids[inside]]
        w=w[inside]/d[q,2];depth=1/w.sum(1)
        w*=depth[:,None]
        pix=area[inside]@[1,W]
        np.minimum.at(dist,pix,depth)
        keep=dist[pix]==depth
        w=w[keep];q=q[keep];pix=pix[keep]
        N=unit((w[:,:,None]*n[q]).sum(1))
        E=unit(eye-(w[:,:,None]*p[q]).sum(1))
        R=2*dot(E,N)[:,None]*N-E
        stripes=np.exp(-12*(1-np.cos(R[:,1]*26+R[:,0]*5)))
        buff[pix]=np.array([113,12,10])*(.7+.35*N[:,1,None])+stripes[:,None]*165
    return buff.reshape(H,W,3).clip(0,255).astype('u1')
if __name__=="__main__":
    for idx,(eye,target,zoom) in enumerate([([-2.4,1.12,2.3],[-.84,.65,.93],1030),([-.84,2.06,3.14],[0,.75,1.34],1080)]):
        Image.fromarray(np.vstack([render(f,np.array(eye),np.array(target),zoom) for f in ['R14Kit.bytes','shell153.bytes']])).save('shell153_%d.jpg'%idx,quality=95)
