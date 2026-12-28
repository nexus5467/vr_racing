"""Offline arch re-sweep. Pass paths to original R14.46 Assets and separate output Assets."""
import re,math,sys
from pathlib import Path
import numpy as np
name='_Game/Environment/OceanTunnel/Meshes/Ocean_ArchRibs.asset'
source=Path(sys.argv[1])/name
target=Path(sys.argv[2])/name
assert target.resolve()!=source.resolve()
s=source.read_text('utf-8-sig')
def raw(pattern):
    return np.frombuffer(bytes.fromhex(re.search(pattern,s).group(1)),dtype='<f4')
v=raw('_typelessdata: ([0-9a-f]{500,})').reshape(-1,12,16,6).astype(float)
assert v.shape==(151,12,16,6) and 'm_IndexFormat: 0' in s
assert np.allclose(v[:,:-1,1,:3],v[:,1:,0,:3],atol=1e-5,rtol=0)
def curve(i,k):
    return np.concatenate((v[:,:,i,:3],v[:,-1:,k,:3]),axis=1)
def unit(x):
    return x/np.linalg.norm(x,axis=-1,keepdims=True)
# Fit each of the four edges in the sloped and banked source frame, not global Y.
n=36
def fit(c):
    def basis(t):
        return np.stack([np.ones_like(t),np.cos(t),np.sin(t)],axis=1)
    t=np.linspace(0,math.pi,13)
    coeff=np.linalg.pinv(basis(t))@c
    dense=basis(np.linspace(0,math.pi,n+1))@coeff
    error=np.max(np.linalg.norm(dense[:,::n//12]-c,axis=-1))
    print('source control error m',round(error,6))
    assert error < .005
    return dense
A,B,C,D=[fit(curve(*item)) for item in [(0,1),(3,2),(5,6),(4,7)]]
# Corners run from inner front towards inner back. 62 mm edge roll.
centre=(A+B+C+D)/4
inner=(A+B)/2
outer=(C+D)/2
outward=unit(outer-inner)
along=unit(B-A)
tangent=np.gradient(centre,axis=1,edge_order=2)
radial=unit(np.cross(along,tangent))
assert np.min((radial*outward).sum(-1))>.97
back=unit(np.cross(tangent,radial))
edge=.062
sections=[(A+edge*along,-radial),(B-edge*along,-radial),(B+edge*outward,back),
          (C-edge*outward,back),(C-edge*along,radial),(D+edge*along,radial),
          (D-edge*outward,-back),(A+edge*outward,-back)]
verts=[]
for j,(p,N) in enumerate(sections):
    uv=np.empty((*p.shape[:2],2))
    uv[:,:,0]=np.linspace(0,1,n+1)
    uv[:,:,1]=[0,0,1,1,0,0,1,1][j]
    verts.append(np.concatenate((p,N,uv),axis=-1))
verts=np.stack(verts,axis=2).reshape(-1,8).astype('<f4')
assert len(verts)<65536
block=np.arange(len(verts)).reshape(151,n+1,8)
x=block[:,:-1]
y=block[:,1:]
indices=np.stack([x,y,np.roll(y,-1,axis=2),x,np.roll(y,-1,axis=2),np.roll(x,-1,axis=2)],axis=-1).reshape(-1,3).astype('<u2')
tri=verts[indices,:3]
axes=unit(np.cross(tri[:,1]-tri[:,0],tri[:,2]-tri[:,0]))
cos=np.sum(axes[:,None,:]*verts[indices,3:6],axis=-1)
assert np.isfinite(verts).all() and cos.min()>.55,cos.min()
print('arches',len(v),'verts',len(verts),'triangles',len(tri),'min face dot',round(float(cos.min()),4))
def replace(pattern,value,count=1):
    global s
    s,m=re.subn(pattern,lambda m:m[1]+str(value),s)
    assert m==count,(m,pattern)
replace('(indexCount: )43488',indices.size)
replace('([vV]ertexCount: )28992',len(verts),2)
replace('(m_DataSize: )695808',verts.nbytes)
replace('(m_IndexBuffer: )[0-9a-f]+',indices.tobytes().hex())
replace('(_typelessdata: )[0-9a-f]{500,}',verts.tobytes().hex())
p=s.index('    m_Channels:')
pos=[f.start() for f in re.finditer('    - stream: 0',s) if f.start()>=p]
assert len(pos)==14
s=s[:pos[4]]+s[pos[4]:pos[5]].replace('offset: 0','offset: 24').replace('dimension: 0','dimension: 2')+s[pos[5]:]
low=verts[:,:3].min(0).astype(float)
high=verts[:,:3].max(0).astype(float)
for key,values in [('Center',(low+high)*.5),('Extent',(high-low)*.5+.005)]:
    replace('(m_'+key+': )[{]x: -[0-9.]+, y: [^}]+[}]' if key=='Center' else '(m_Extent: )[{]x: [0-9.]+, y: [^}]+[}]',
            '{x: %.6f, y: %.6f, z: %.6f}'%tuple(values),2)
target.parent.mkdir(parents=True,exist_ok=True)
target.write_bytes(('\n'.join(line.rstrip() for line in s.splitlines()).rstrip()+'\n').encode())
