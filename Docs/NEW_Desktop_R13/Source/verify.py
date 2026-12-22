from pathlib import Path
import numpy as np,subprocess,sys,shutil,struct,tempfile
if not __debug__:raise RuntimeError('Run without -O')
root=Path(__file__).resolve().parents[1]
assets=Path(sys.argv[1]).resolve() if len(sys.argv)>1 else root.parents[1]/'Assets'
cache=tempfile.TemporaryDirectory(prefix='R13-')

out=Path(cache.name)
for f in (root/'Source').glob('*'):
 if f.suffix in ['.py','.json','.npz']:shutil.copyfile(f,out/f.name)
for script in ['bake.py','lenses.py']:
 subprocess.run([sys.executable,'-X','utf8',script],cwd=out,check=True,stdout=subprocess.DEVNULL)
for name in ['R13Cabins.bytes','R13Field.bytes','R13Windows.bytes']:
 assert (out/name).read_bytes()==(assets/'NEW_R10/Resources'/name.replace('R13Cabins','R12Cabins')).read_bytes()
print('Cabin, contact and glass bakes identical')
rows=[]
with open(out/'R13Cabins.bytes','rb') as f:
 assert f.read(8)==b'CAB3'+struct.pack('<i',20)
 for i in range(20):
  f.read(15*12)
  for k in [0,1]:
   n,t=struct.unpack('<ii',f.read(8))
   if n==0:assert k==1 and t==0 and not (i==18 or 0<i<=12);continue
   v=np.fromfile(f,dtype=[('co','<3f4'),('normal','3i1'),('slot','u1'),('ao','u1'),('channel','u1')],count=n)
   tri=np.fromfile(f,dtype='<u2',count=t).reshape(-1,3).astype('i4')
   assert v['slot'].max()<=19 and np.isfinite(v['co']).all()
   assert np.all(abs(np.linalg.norm(v['normal'].astype(float),axis=1)/127-1)<.01)
   assert tri.max()<n and v['channel'].max()<15
   assert np.all(v['channel'][tri]==v['channel'][tri[:,0:1]])
   if i!=18 and k==0:assert {1,2}<=set(v['channel'])
   edge=np.sort(np.stack((tri,np.roll(tri,1,1)),axis=2).reshape(-1,2),axis=1)
   _,c=np.unique(edge,return_counts=True,axis=0)
   assert np.all(c==2)
   rows.append('%02d,%d,%d,%d,%d,0'%(i,k,n,t//3,len(c)))
 assert not f.read()
print(len(rows),'meshes, closed edges, valid normals and indices')
assert (root/'Reports'/'Topology.csv').read_text('utf8')==('id,moving,vertices,triangles,edges,unpaired_edges\n'+'\n'.join(rows)+'\n')

with (assets/'NEW_R10/Resources/R13Park.bytes').open('rb') as mask:
 for i in range(20):
  count,slot,n=struct.unpack('<iii',mask.read(12))
  if i in (0,18):
   assert n==0
   continue
  idx=np.fromfile(mask,dtype='<i4',count=n)
  assert len(idx)==len(set(idx))==n and idx.min()>=0 and idx.max()<count
 assert not mask.read()
print('Static blade indices valid')
cache.cleanup()
