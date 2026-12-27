"""Validate R14.37 accessory materials, index ranges and steering visibility in model space."""
import struct,sys,hashlib
import numpy as np
from pathlib import Path
directory=Path(sys.argv[1])
data=(directory/'R177Dial.bytes').read_bytes()
assert data[:4]==b'R177'
print('R177Dial',len(data),hashlib.sha256(data).hexdigest())
for j in range(3):
 offset,end=struct.unpack_from('<II',data,4+4*j)
 nv,nt,n,m=struct.unpack_from('<IIII',data,offset)
 assert offset+16+16*nv+nt*2==end and m%3==0 and m<=nt
 v=np.frombuffer(data,'(3,)<f4,(3,)i1,u1',nv,offset+16)
 t=np.frombuffer(data,'<u2',nt,offset+16+16*nv).reshape(-1,3)
 assert np.isfinite(v['f0']).all()
 assert t.max()<nv and t[:m//3].max()<n and t[m//3:].min()>=n
 A,B,C=v['f0'][t].transpose(1,0,2)
 normals=np.cross(B-A,C-A)
 assert np.min((normals*v['f1'][t].sum(1)).sum(1))>0
 p=v['f0'][:n]
 tags=v['f2'][:n]
 channels=sorted(int(x) for x in np.unique(tags[tags>=8]))
 assert channels==list(range(8,20 if j==1 else 11))
 # No trim vertex may cover a live R11 screen when projected along +Z.
 def display(x,y,z,w,h):
  active=(p[:,2]<=z)&(abs(p[:,0]-x)<w*.5)&(abs(p[:,1]-y)<h*.5)
  assert not active.any(),p[active][:4]
 if j==0:
  display(.071,.918,.451,.043,.040)
  display(-.020,.910,.446,.048,.048)
 elif j==1:display(.092,.951,.486,.139,.058)
 else:
  display(.072,1.092,.581,.046,.049)
  display(-.026,1.088,.573,.060,.060)
 print('slot',9+j,'triangles',nt//3,m//3,'indicators',len(channels),'centres clear')
raw=(directory/'R177Fair.bytes').read_bytes()
magic,count=struct.unpack_from('<ii',raw);assert magic==177
cursor=8;loaded=set()
for _ in range(count):
 hall,k=struct.unpack_from('<BB',raw,cursor);cursor+=2
 name=raw[cursor:cursor+k].decode('ascii');cursor+=k
 size,N=struct.unpack_from('<ii',raw,cursor);cursor+=8
 r=np.frombuffer(raw,dtype='<u2,(3,)<f4,(3,)<i2,(3,)<i2',count=N,offset=cursor)
 cursor+=N*26
 assert np.isfinite(r['f1']).all() and len(np.unique(r['f0']))==N and r['f0'].max()<size
 assert np.all(np.linalg.norm(r['f3'],axis=1)>32757)
 assert np.linalg.norm(r['f2'],axis=1).max()<=(1852 if hall else 722)
 assert 'Door' not in name and 'Glass' not in name
 assert (hall,name) not in loaded
 loaded.add((hall,name))
assert cursor==len(raw)
assert all((mode,name) in loaded for mode in (0,1) for name in ('PG86_Body','G34_Body','GMS_4x4_Body'))
print('R177Fair',count,'records',len(raw),hashlib.sha256(raw).hexdigest())
