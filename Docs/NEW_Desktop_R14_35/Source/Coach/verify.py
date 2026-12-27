"""Verify the installed PG86 panel corrections and unchanged boundaries.
Run: python -B verify.py R175CoachData.bytes [Probe151/9.dat]
Reads only. The optional reference is the original R150 booth export.
"""
from pathlib import Path
import sys,hashlib,struct,io
import numpy as np
from coach import meshes
def area(p,t):
 a,b,c=p[t].transpose(1,0,2)
 return np.cross(b-a,c-a)
def dot(x,y):return np.einsum('ij,ij->i',x,y)
def norm(v):return np.linalg.norm(v,axis=1)
raw=Path(sys.argv[1]).read_bytes()
assert hashlib.sha256(raw).hexdigest()=='4b215d9159c4ff31963576da0833515f6594517c5a5ef97b22feb292431b0b84'
data=io.BytesIO(raw)
assert struct.unpack('<ii',data.read(8))==(175,5)
ref={k:(p,t) for k,p,t in meshes(sys.argv[2]) if k.startswith('PG86_')} if len(sys.argv)>2 else {}
total=0;faces=0;points=0
for k in range(5):
 name=data.read(data.read(1)[0]).decode()
 count,size=struct.unpack('<ii',data.read(8))
 records=np.array([struct.unpack('<H3f6h',data.read(26)) for _ in range(size)])
 ids=records[:,0].astype(int)
 assert len(set(ids))==len(ids) and ids.min()>=0 and ids.max()<count
 assert np.isfinite(records).all()
 assert np.max(abs(norm(records[:,7:10])/32760-1))<.0001
 shifts=records[:,4:7]*1.e-6
 changed=np.count_nonzero(norm(shifts))
 total+=changed;points+=count
 assert np.max(norm(shifts))<.0021
 if not ref:print(name,changed,'displacements');continue
 p,t=ref[name];faces+=len(t)
 assert len(p)==count
 assert np.max(norm(p[ids]-p[0]-records[:,1:4]))<1.e-6
 q=p.copy();q[ids]+=shifts
 e=np.vstack([t[:,[0,1]],t[:,[1,2]],t[:,[2,0]]])
 u,c=np.unique(np.sort(e,1),axis=0,return_counts=True)
 boundary=np.unique(u[c!=2]);assert np.array_equal(p[boundary],q[boundary])
 x,y=area(p,t),area(q,t)
 ratio=dot(x,y)/dot(x,x)
 angle=np.degrees(np.arccos(np.clip(dot(x,y)/(norm(x)*norm(y)),-1.,1.)))
 assert ratio.min()>.93 and angle.max()<5.734
 print(name,changed,'moved',len(boundary),'fixed edge points',round(float(ratio.min()),4),'area floor',
    round(float(angle.max()),3),'max face rotation (deg)')
assert data.tell()==len(raw)
print('Total',total,'moved out of',points,'gallery points')
if ref:print(faces,'triangles, indices unchanged')
