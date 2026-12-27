"""Check the shipped 812 shell in R10Kit.bytes. Optional comparison with R14.28.
Usage: python verify.py NEW_R10Kit.bytes [OLD_R10Kit.bytes]
Requires NumPy. Does not write to the game project or rebuild any assets.
"""
from pathlib import Path
import sys,struct,json
from hashlib import sha256
import numpy as np

results=json.loads(Path(__file__).with_name('geometry.json').read_text('utf8'))
def read(file,checksum):
    b=Path(file).read_bytes()
    assert sha256(b).hexdigest()==checksum, 'Wrong asset version'
    ofs=0;parts=[]
    for part in range(10):
        nv,ni=struct.unpack_from('<ii',b,ofs)
        assert 2<nv<65536 and 2<ni<=400000 and ni%3==0
        d=np.frombuffer(b,dtype='<f4',offset=ofs+8,count=nv*7).reshape(nv,7).astype(float)
        f=np.frombuffer(b,dtype='<i4',offset=ofs+8+nv*28,count=ni).reshape(-1,3)
        assert np.isfinite(d).all() and f.min()>=0 and f.max()<nv
        parts.append((d,f))
        ofs+=8+nv*28+ni*4
        if part==0:tail=b[ofs:]
    assert ofs==len(b)
    assert sha256(tail).hexdigest()==results['other_parts']
    return parts
def norm(v):return np.linalg.norm(v,axis=-1)
def dot(a,b):return np.einsum('...i,...i->...',a,b)
def unit(a):return a/norm(a)[...,None]
def cross(pos,t):
    x,y,z=pos[t].transpose(1,0,2)
    return np.cross(y-x,z-x)
def key(e):return np.min(e,axis=1).astype('i8')*65536+np.max(e,axis=1)
def facets(f,c):
    ed=np.concatenate([f[:,[a,b]] for a,b in ((0,1),(1,2),(2,0))])
    keys=key(ed)
    order=np.argsort(keys)
    ids,first,count=np.unique(keys[order],return_index=True,return_counts=True)
    assert count.max()==2
    # An interior edge must have opposite winding on its two sides.
    start=first[count==2]
    rows=order[start[:,None]+[0,1]]
    assert (ed[rows[:,0]]==ed[rows[:,1],::-1]).all()
    a,b=unit(c)[rows%len(f)].transpose(1,0,2)
    angle=np.rad2deg(np.arccos(np.clip(dot(a,b),-1,1)))
    return ids[count==1],ids[count==2],angle
def report(d,f):
    v=d[:,:3];n=d[:,3:6];c=cross(v,f)
    assert len(np.unique(f))==len(v)
    assert np.min(norm(c))>0
    assert norm(n).min()>.99 and norm(n).max()<1.01
    assert (dot(c,n[f].sum(1))>0).all()
    shell=facets(f,c)
    return v,n,c,*shell
parts=read(sys.argv[1],results['output'])
d,f=parts[0]
v,n,c,outer,ids,angles=report(d,f)
nv,nf=results['vertices'][0],results['triangles'][0]
cut=len(v)-nv
assert len(v)==results['vertices'][1]
assert len(f)==nf+cut*2 and cut==561
assert len(outer)==results['untouched_open_edges']
assert outer.max()%65536<nv
assert np.all(np.bincount(f.ravel())[nv:]==4)
print('R14.29:',len(v),'vertices,',len(f),'triangles,',len(outer),'open edges')
print('10 parts read. Index budget, additional split incidence, winding, nonzero triangle area and material bounds pass.')
print('All nine following parts match the original tail checksum.')
if len(sys.argv)<3:sys.exit()
source=read(sys.argv[2],results['input'])
d0,f0=source[0]
v0,n0,c0,outer0,ids0,angles0=report(d0,f0)
assert np.array_equal(outer,outer0)
boundary=np.unique(np.stack([outer//65536,outer%65536]))
assert np.array_equal(d[boundary],d0[boundary])
assert np.array_equal(d[:nv,6],d0[:,6])
assert (d[nv:,6]==0).all()
for a,b in zip(source[1:],parts[1:]):
    assert all(np.array_equal(i,j) for i,j in zip(a,b))
# Reconstruct the two new half-edges and the old face belonging to each
# new child triangle. The collapse is checked combinatorially, not guessed
# from coincident points on the other side of a door or sill.
changed=np.flatnonzero((f[:nf]>=nv).any(1))
assert len(changed)==cut*2 and (f[changed,1]>=nv).all() and (f[nf:,0]>=nv).all()
code1=key(f[changed][:,[1,2]])
code2=key(f[nf:][:,[0,2]])
ix=np.argsort(code1);iy=np.argsort(code2)
assert np.array_equal(code1[ix],code2[iy]) and len(np.unique(code1))==len(ix)
first=changed[ix];second=nf+iy
original=np.stack([f[first,0],f[second,1],f[first,2]],1)
assert np.array_equal(np.sort(f0[first],axis=1),np.sort(original,axis=1))
parent=np.arange(len(f));parent[second]=first
assert np.min(dot(unit(c),unit(c0[parent])))>.98
assert np.min(dot(c,c0[parent])/dot(c0[parent],c0[parent]))>.40
half=key(original[:,:2]);q=(f[first,1]-nv)
assert np.array_equal(np.bincount(q),np.full(cut,2))
lookup=np.zeros(cut,'i8');lookup[q]=half
assert np.array_equal(lookup[q],half)
assert np.array_equal(np.setdiff1d(ids0,ids),np.sort(lookup))
dist=norm(v[:nv]-v0)
assert dist.max()<.00153
assert (dist>0).sum()==sum(results[k]['moved_vertices'] for k in ['bumper','fender','sill'])
print('Moved',int(sum(dist>0)),'existing vertices. Largest adjustment %.4f mm.'%(dist.max()*1000))
print('No new openings. All boundary vertices and original per-vertex finish channels match.')
# Compare the original edge with the maximum bend of its two children
# when it was split. Ignore new spokes (no old counterpart), boundary
# edges, very short edges and preexisting intentional hard corners.
now=np.zeros(len(ids0))
same,t0,t1=np.intersect1d(ids0,ids,return_indices=True)
now[t0]=angles[t1]
a,b=lookup//65536,lookup%65536
mids=np.arange(nv,len(v))
halfangles=[]
for end in [a,b]:
    kid=key(np.stack([mids,end],axis=1))
    which=np.searchsorted(ids,kid)
    assert np.array_equal(ids[which],kid)
    halfangles.append(angles[which])
now[np.searchsorted(ids0,lookup)]=np.maximum(*halfangles)
u,w=ids0//65536,ids0%65536
X,Y,Z=(.5*(v0[u]+v0[w])).T
A=np.abs(X-.014)
smooth=(angles0<18)&(norm(v0[u]-v0[w])>.001)
for label,sel in [
  ('bumper',(Z>1.775)&(Y>.177)&(Y<.66)),
  ('fender',(Z>.435)&(Z<1.775)&(A>.765)&(Y>.364)&(Y<.868)),
  ('sill',(Z>-.985)&(Z<.945)&(A>.775)&(Y>.17)&(Y<.364))]:
    q=sel&smooth
    p0,p1=[np.percentile(values[q],95) for values in (angles0,now)]
    print('%s: %d comparable full-region edges. P95 %.4f to %.4f degrees (%+.2f%%).'%
          (label,q.sum(),p0,p1,(p1/p0-1)*100))
    assert p1<p0
