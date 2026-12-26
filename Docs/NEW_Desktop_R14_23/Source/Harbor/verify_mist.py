"""Offline v3 R163HarborMist check. Arguments: Assets [staged-mist-shader]."""
import hashlib
from pathlib import Path
import sys
import numpy as np

if not __debug__:
    sys.exit("Enable Python assertions for this test.")
resources = Path(sys.argv[1]) / "NEW_R10" / "Resources"
shader = Path(sys.argv[2]) if len(sys.argv) > 2 else resources / "R163HarborMist.shader"
digest = hashlib.sha256(shader.read_text(encoding="utf-8-sig").rstrip().encode()).hexdigest()
print("mist v3 SHA-256 (UTF-8 LF, no BOM or trailing whitespace)", digest)
assert digest == "2b01a67c8b6d7328714168e6429278d49f263d423fdc97e93e719eeb8cde3738"
p = resources / "R163HarborVeil.bytes"
mesh_hash = hashlib.sha256(p.read_bytes()).hexdigest()
print("veil SHA-256 (binary)",mesh_hash)
assert mesh_hash == "09ebf1d202b5f6192b488e054ba3680f03ff64fbb9386bd117fa69a9714869a7"
n,c = np.fromfile(p,'<i4',count=2)
v = np.fromfile(p,'<f4',count=7*n,offset=8).reshape(-1,7)
tri = np.fromfile(p,'<i4',count=c,offset=8+28*n).reshape(-1,3)
f = np.floor(v[:,6]).astype(int)
f[(f==1)&(abs(v[:,4])<.09)] = 3
assert np.ptp(f[tri],axis=1).max()==0 and (f==3).sum()==672
assert abs(v[f==3,4]).max()<.06 and abs(v[f==1,4]).min()>.11
orig = v[:,:3].copy()
for old,base,sx,sz in ((0,68,.046,-.025),(1,82,-.025,.024),(2,103,.033,.041)):
    a = f==old
    v[a,1] = base+sx*(v[a,0]-530)+sz*(v[a,2]-3100)
    print('family',old,'vertices',sum(a),'height',v[a,1].min(),v[a,1].max())
assert (v[:,:3].min(0)>=orig.min(0)).all() and (v[:,:3].max(0)<=orig.max(0)).all()
assert np.array_equal(v[f==3,:3],orig[f==3])
a,b,c = v[tri,:3].transpose(1,0,2)
norm = np.cross(b-a,c-a)
assert np.linalg.norm(norm,axis=1).min()>1e-6
# Weld the duplicate cap ring and test all exposed edges, including spray fans.
_,idx,rev = np.unique(np.column_stack((v[:,:3],v[:,6])),return_index=True,return_inverse=True,axis=0)
welded = rev.reshape(-1)[tri]
edges = np.concatenate([welded[:,[j,(j+1)%3]] for j in range(3)])
rim,num = np.unique(np.sort(edges,axis=1),axis=0,return_counts=True)
assert num.max()==2
r = v[idx[rim[num==1]],6]%1
assert r.max()<.024
print('exposed edges',len(r),'maximum rim weight',r.max(),'threshold 0.024')
print('Projected',n,'vertices',len(tri),'faces',sum(f==3),'fall vertices. Bounds, seams and classification passed.')
