"""Bake signed right.y using original deck sections. Python 3 + numpy.
python cant.py output.f32 [R2/context]
The optional second argument refreshes the compact source in this directory.
"""
import sys,struct
from pathlib import Path
import numpy as np
src=Path(__file__).with_name('sections.npz')
if len(sys.argv)>2:
    root=Path(sys.argv[2]);snapshot={}
    decks={'Entry_Deck':1,'Road_Deck':2,'Exit_Deck':3}
    for row in (root/'context.tsv').read_text('utf8').splitlines():
        stage,k,label,*matrix=row.split('\t')
        if stage!='forest' or label not in decks:continue
        data=(root/(k+'.dat')).read_bytes()
        nv,nf=struct.unpack_from('<ii',data)
        v=np.frombuffer(data,'<f4',nv*3,8).reshape(-1,3)
        f=np.frombuffer(data,'<i4',nf,8+12*nv).reshape(-1,3)
        mat=np.array(matrix,float).reshape(3,4)[[0,2,1]][:,[0,2,1,3]]
        v=v@mat[:,:3].T+mat[:,3]
        if np.linalg.det(mat[:,:3])<0:f=f[:,[0,2,1]]
        if label=='Road_Deck':
            edge=v[np.vstack([f[0:3198:2,:2],f[3197,[2,1]]])]
        else:
            edge=v[:nv//2*2].reshape(-1,2,3)
            edge=edge[:np.where(np.linalg.norm(edge[:,1]-edge[:,0],axis=1)<15)[0][0]]
        p=edge.mean(axis=1);axis=edge[:,1]-edge[:,0]
        s=np.r_[0,np.cumsum(np.linalg.norm(np.diff(p,axis=0),axis=1))]
        right=np.cross(np.gradient(p,axis=0),[0,0,1])
        axis*=np.sign(np.sum(axis*right,axis=1))[:,None]
        snapshot[str(decks[label])]=np.c_[s,axis[:,2]/np.linalg.norm(axis,axis=1)].astype('<f4')
    np.savez_compressed(src,**snapshot)
raw=np.load(src);out=np.zeros(11298,'<f4')
for n,start,end in [(1,612,3445),(2,3445,4696),(3,4696,5347)]:
    s,y=raw[str(n)].T
    if n==2:
        # End-cap triangles in the original Road_Deck pair an edge with a
        # diagonal. Interpolate just the two outliers using adjacent sections.
        y=y.copy();y[1]=(y[0]+y[2])*.5;y[-2]=(y[-3]+y[-1])*.5
    v=np.interp(np.arange(end-start)*2,s,y)
    out[start:end]=v
    print(n,len(v),'range',round(v.min(),6),round(v.max(),6),'max step',round(abs(np.diff(v)).max(),6))
assert np.isfinite(out).all() and np.max(abs(np.diff(out[612:])))<.025
Path(sys.argv[1]).write_bytes(out.tobytes())
