"""Validate the 812 projector disk basis and shader optics against the original vertex stream."""
from pathlib import Path
import numpy as np,sys,zlib,struct
mesh=Path(sys.argv[1])/'NEW_R10/Resources/R152FrontOptics.bytes'
data=zlib.decompress(mesh.read_bytes(),-15)
count,nv,ni=struct.unpack_from('<III',data)
assert count==12
a=np.frombuffer(data,np.dtype([('p','<3i2'),('q','2i1'),('id','u1')]),nv,12)
for sign in (-1,1):
    lens=a[(a['id']==11)&(a['p'][:,0]*sign>0)]
    xyz=lens['p']*.0001
    uv=lens['q']/127.
    model=np.c_[uv,np.sum(uv**2,axis=1),np.ones(len(uv))]
    fit=np.linalg.lstsq(model,xyz,rcond=None)[0]
    err=np.linalg.norm(xyz-model@fit,axis=1)
    ex=np.array([.98699,0,-.16078*sign])
    ey=np.array([-.02374*sign,.98912,-.14531])
    basis=np.array([ex,ey,np.cross(ex,ey)])
    assert len(xyz)==241 and np.isfinite(err).all()
    assert np.max(np.abs(basis@basis.T-np.eye(3)))<.0006
    assert np.max(np.abs(fit[:2]-basis[:2]*.026))<.0001
    assert abs(np.linalg.norm(fit[2])-.01606)<.0001
    print('side',sign,'vertices',len(xyz),'rms_mm',round(np.sqrt((err**2).mean())*1e3,4),'max_mm',round(err.max()*1e3,4),'sag_mm',round(np.linalg.norm(fit[2])*1e3,4))
    # Evaluate Snell refraction only on the front hemisphere.
    normal=np.c_[uv*1.235,np.ones(len(uv))]
    normal/=np.linalg.norm(normal,axis=1)[:,None]
    k=0;max_error=0
    for dx in np.linspace(-.75,.75,41):
        for dy in np.linspace(-.44,.44,17):
            eye=np.array([dx,dy,1.])
            eye/=np.linalg.norm(eye)
            ct=normal@eye;front=ct>=0
            eta=1/1.517
            path=-eta*eye+(eta*ct-np.sqrt(1-eta**2*(1-ct**2)))[:,None]*normal
            assert np.isfinite(path).all()
            ei=np.linalg.norm(np.cross(eye,normal),axis=1)
            eo=np.linalg.norm(np.cross(path,normal),axis=1)
            max_error=max(max_error,np.abs(ei[front]-1.517*eo[front]).max())
            new_uv=uv+path[:,:2]*np.maximum(.09,.845-.617*(uv**2).sum(1))[:,None]/np.maximum(.19,-path[:,2,None])
            assert np.isfinite(new_uv).all()
            k+=front.sum()
    assert max_error<1e-8
    print('tested front-facing paths',k,'Snell max error %.3g'%max_error)
angles=np.linspace(0,1,10001)
f=.0413+.9587*angles**5
assert np.all(np.diff(f)>=0) and f[0]>.04 and abs(f[-1]-1)<1e-8
print('Clear coat dielectric F0',f[0],'F90',f[-1])
