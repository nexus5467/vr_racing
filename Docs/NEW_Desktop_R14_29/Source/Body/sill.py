"""Sample the side skirt return at the R169 StandSill camera. Usage: python sill.py R10Kit.bytes"""
import sys
import numpy as np, struct
from pathlib import Path
d=Path(sys.argv[1]).read_bytes()
nv,ni=struct.unpack_from('<ii',d)
x=np.frombuffer(d,dtype='<f4',count=nv*7,offset=8).reshape(-1,7).astype(float)
p=x[:,:3];n=x[:,3:6];f=np.frombuffer(d,dtype='<i4',count=ni,offset=8+nv*28).reshape(-1,3)
def U(v):return v/np.linalg.norm(v)
def dot(a,b):return np.einsum('...i,...i->...',a,b)
def smooth(v):
    t=np.clip(v,0.,1.)
    return t*t*(3.-2.*t)
def coat(p,normal):
    x,y,z=p;ny=normal[1]
    zone=min((1.105-abs(z))*6.25,(.393-y)*13.9,(abs(x)-.805)*13.34)
    wing=smooth((z-.27)/.09)*(1-smooth((z-.75)/.16))*smooth((y-.31)/.11)*(1-smooth((y-.65)/.081))*smooth((abs(x)-.835)/.087)*smooth((-ny-.173)/.285)
    rocker=smooth(zone)*smooth((-ny-.104)/.266)
    return max(wing,.925*rocker)
def analyse(eye,target,fov,xy):
    a,b,c=p[f].transpose(1,0,2)
    e1,e2=b-a,c-a;off=eye-a;q=np.cross(off,e1);w=dot(q,e2)
    z=U(np.array(target)-eye)
    y=np.array([0.,1.,0.]);x=U(np.cross(y,z));y=U(np.cross(z,x))
    for sx,sy in xy:
        ray=U((sx-720)*x-(sy-405)*y+z*405/np.tan(np.deg2rad(fov/2)))
        h=np.cross(ray,e2);inv=1/(1e-18+dot(e1,h));s=dot(off,h)*inv;t=dot(q,ray)*inv;d=w*inv
        valid=(s>=0)&(t>=0)&(d>0)&(s+t<=1)
        assert valid.any()
        k=np.argmin(np.where(valid,d,np.inf));pos=eye+ray*d[k]
        normal=U(np.array([1-s[k]-t[k],s[k],t[k]])@n[f[k]])
        reflect=ray-2*normal*dot(normal,ray)
        response=coat(pos,normal)
        if (sx,sy) in xy[:9]:assert response>.72 and reflect[1]<-.35
        if (sx,sy) in xy[9:]:assert response<.001
        print('%4d %4d    y %.3f   ny %+.3f   reflection.y %+.3f    spec factor %.3f    mip increment %.3f' %
              (sx,sy,pos[1],normal[1],reflect[1],1-.82*response,1.48*response))
analyse(np.array([-2.48,.37,-.57]),np.array([-.92,.29,.04]),43,
 [(300,406),(432,411),(520,419),(600,428),(760,427),(900,416),(1090,401),(1250,420),(1297,470),(600,400),(670,389),(505,342)])
