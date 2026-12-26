"""CPU replay of control transforms in R159Vert / R13Vert, millimetres."""
from pathlib import Path
import json,hashlib
from verify import parse
import numpy as np
import sys
root=Path(__file__).resolve().parent
models=[0,1,3,4,6,7,9,10,12,13,15,17]
def rotate(q,axis,angle):
 a=np.asarray(axis)
 c,s=np.cos(angle),np.sin(angle)
 return c*q+s*np.cross(a,q)+(1-c)*(q@a)[:,None]*a
def smooth(a,b,x):
 u=np.clip((x-a)/(b-a),0,1)
 return u*u*(3-2*u)
def poses(i,k,q,m):
 if k==3:
  long=i in (7,12)
  seq=long or i==15
  legacy=i>=13
  flex=(m==13)|(m==25)
  for x in ([0] if seq else [-1,-.5,0,.5,1,1.26]):
   for z in np.linspace(-1,1,21):
    travel=np.array([x*(11 if legacy else 23),z*(16 if legacy else 38 if seq else 33)])
    if i in (6,7,12):
     r=np.linalg.norm(travel)
     axis=np.array([travel[1],0,-travel[0]])/max(1e-9,r)
     angle=r*(.00845 if i==6 else .00564)
     w=np.where(flex,smooth(6.2,49.6,q[:,1]),1)
     rigid=rotate(q,axis,angle)
     p=q+(rigid-q)*w[:,None]
     # Rigid shaft, silver ferrule and top bead rotate around a shared pin.
     fixed=flex & (q[:,1]<=6.2)
     top=flex & (q[:,1]>=49.6)
     assert np.any(fixed) and np.any(top) and np.array_equal(q[fixed],p[fixed])
     assert np.max(abs(p[~flex|top]-rigid[~flex|top]))<1e-9
    else:
     weight=smooth(4,82 if legacy else 46,q[:,1])
     p=q+weight[:,None]*[travel[0],0,travel[1]]
    yield p
 elif k in (11,12,13):
  for y in [-4.2,0]:yield q+[0,y,0]
 else:
  angle={1:-.229,2:-.158,4:-.29,5:-.82,6:-.21,7:.21}[k]
  for t in np.linspace(0,1,21):yield rotate(q,[0,1,0] if k in (5,6,7) else [1,0,0],angle*t)
def normals(p,f):
 a,b,c=p[f].transpose(1,0,2)
 cross=np.cross(b-a,c-a)
 size=np.linalg.norm(cross,axis=1)
 assert np.all(np.isfinite(size)) and np.min(size)>1.e-7
 return cross/size[:,None],size
def all_controls(data):
 print('slot,cab,part,channel,vertices,triangles,poses,max_mm,area_ratio_min,min_normal_dot')
 for i in models:
  piv,parts=data[i]
  for j,(v,f) in enumerate(parts):
   for k in np.unique(v['k']):
    if not k:continue
    mask=v['k']==k
    local=(np.cumsum(mask)-1)[f[mask[f[:,0]]]]
    centre=piv[k].astype(float)*1000
    if j and k in (6,7) and i in (4,10):centre=np.array([(-1 if k==6 else 1)*68,7,52])
    q=v['p'][mask].astype(float)*1000-centre
    n,d=normals(q,local)
    minA=minDot=1;delta=0
    for count,p in enumerate(poses(i,int(k),q,v['m'][mask]),1):
     nn,aa=normals(p,local)
     minA=min(minA,np.min(aa/d))
     minDot=min(minDot,np.min(np.sum(nn*n,axis=1)))
     delta=max(delta,np.max(np.linalg.norm(p-q,axis=1)))
    assert minDot>0 and minA>.10 and delta>1,(i,k,minA,minDot,delta)
    print(models.index(i),i,j,k,len(q),len(local),count,round(float(delta),5),round(float(minA),6),round(float(minDot),6),sep=',')
def clearance(data):
 mounts=json.loads((root/'shaft_frames.json').read_text())
 for i,drop,slope,x0 in [(4,16,.031,502),(10,9,.068,560)]:
  v,f=data[i][1][0]
  panel=v[288:550];pts=panel['p'].astype(float)*1000
  assert set(panel['m'])=={8,2,4,5} and not panel['k'].any()
  hit=(f>=288)&(f<550)
  assert np.array_equal(hit.any(1),hit.all(1))
  assert np.isclose(pts[:,0].max(),x0,atol=.1)
  t=np.array(mounts[str(i)]['Steering_Wheel']);U,_,V=np.linalg.svd(t[:,:3]);R=U@V
  C=np.array(mounts[str(i)]['Console_']);n=np.linalg.inv(C[:,:3])[2]
  s=t[:,3]-np.array([0,drop,0]);w,_=data[i][1][1]
  # Support-plane bound across the full shaft rotation. Compare the backmost
  # blade point to the frontmost point of any of the four fascia pieces.
  for side in [-1,1]:
   L=w['p'][w['k']==(6 if side<0 else 7)].astype(float)*1000
   d=n+np.array([slope*n[2],0,0]);bias=C[:,3]@n+x0*slope*n[2]
   limit=np.min(pts@n-C[:,3]@n)
   pin=np.array([68*side,7,52]);mind=1e9
   for angle in np.linspace(0,.21,65):
    pos=rotate(L-pin,[0,1,0],side*angle)+pin
    local=R.T@d
    h=np.max(np.linalg.norm(pos[:,:2],axis=1)*np.linalg.norm(local[:2])+pos[:,2]*local[2])+s@d-bias
    mind=min(mind,(limit-h)/np.linalg.norm(d))
   # Worst-case motion bound between adjacent paddle samples (half interval).
   mind-=np.max(np.linalg.norm(L-pin,axis=1))*.21/128
   assert mind>8,(i,side,mind)
   print('CAB',i,'side',side,'minimum fascia plane margin (mm)',round(float(mind),5),file=sys.stderr)
if __name__=='__main__':
 resources=Path(sys.argv[1]);cab=resources/'R12Cabins.bytes';shader=resources/'R12Finish.shader'
 s=shader.read_text('utf-8-sig')
 for token in ['model==10?.068:.031','model==6?8.45:5.64','smoothstep(.0062,.0496,q.y)','vertexID>=288u && vertexID<550u','R13Rotate(q,axis,angle)']:
  assert token in s
 for p in (cab,shader):print(p.name,hashlib.sha256(p.read_bytes()).hexdigest(),file=sys.stderr)
 data=parse(cab)
 all_controls(data);clearance(data)
