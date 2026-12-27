"""Check the six outlet rays on the stationary 812, using chassis coordinates."""
from pathlib import Path
import numpy as np,struct,sys
res=Path(sys.argv[1])
raw=(res/'R10Kit.bytes').read_bytes()

nv,ni=struct.unpack_from('<ii',raw)
data=np.frombuffer(raw, dtype='<f4',count=nv*7,offset=8).reshape(-1,7).astype(float)
v,n,z=data[:,:3],data[:,3:6],data[:,6]
f=np.frombuffer(raw,dtype='<i4',count=ni, offset=8+nv*28).reshape(-1,3)
def length(x):return np.sqrt((x*x).sum(1))
def dot(x,y):return (x*y).sum(1)
def unit(x):return x/np.maximum(length(x)[:,None],1e-12)
def ang(x,y):return np.rad2deg(np.arccos(np.clip(dot(x,y),-1,1)))

p=np.array([-2.93,.74,1.84])
a=np.array([-.84,.63,1.23])
def U(x):return x/np.linalg.norm(x)
forward=U(a-p)
right=U(np.cross([0,1,0],forward))
up=U(np.cross(forward,right));lens=405/np.tan(np.deg2rad(20.5))
def hit(x,y):
 ray=U(forward*lens+(x-720)*right+(405-y)*up)
 tri=v[f]
 e1=tri[:,1]-tri[:,0]
 e2=tri[:,2]-tri[:,0]
 h=np.cross(ray,e2)
 inv=1/(dot(e1,h)+1e-22)
 s=p-tri[:,0]
 u=inv*dot(s,h)
 q=np.cross(s,e1)
 w=inv*np.dot(q,ray)
 t=inv*dot(e2,q)
 valid=(u>=0)&(w>=0)&(u+w<=1)&(t>0)
 idx=np.where(valid)[0]
 idx=idx[np.argsort(t[idx])][:1]
 for r in idx:
  normal=U(n[f[r]].T@np.array([1-u[r]-w[r],u[r],w[r]]))
  return r,p+ray*t[r],normal

def smooth(a,b,d):
 f=np.clip((d-a)/(b-a),0,1)
 return f*f*(3-2*f)
source=(res/'R156Paint.cginc').read_text('utf-8-sig')
assert 'smoothstep(.173,.458,-ny)' in source and 'smoothstep(.835,.922,abs(q.x))' in source
for x,y in [(1020,453),(1041,442),(1060,431),(1077,423),(1090,418),(1102,410),(1059,427),(1090,490),(1085,532)]:
 r,q,normal=hit(x,y)
 zGate=smooth(.27,.36,q[2])*(1-smooth(.75,.91,q[2]))
 yGate=smooth(.31,.42,q[1])*(1-smooth(.65,.731,q[1]))
 m=zGate*yGate*smooth(.835,.922,abs(q[0]))*smooth(.173,.458,-normal[1])
 if (x,y) in ((1059,427),(1090,490),(1085,532)):assert m==0
 else:assert m>.90
 print(f'pixel {x:4d} {y} triangle {r:6d} Ny {normal[1]:+.4f} mask {m:.4f} direct spec multiplier {1-.82*m:.4f}')
