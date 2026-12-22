from pathlib import Path
import struct,numpy as np
r=Path('.')
with (r/'R10Kit.bytes').open('wb') as o:
 for label in ['Coachwork','Optics','Alloy','Caliper','CoachTrim','Tyre','RearPane','InnerArch','LensAssembly','Nose']:
  b=Path('parts/'+label+'.bin').read_bytes();n,i=struct.unpack_from('<ii',b)
  v=np.frombuffer(b,dtype='<f4',count=n*7,offset=8).reshape(-1,7)
  t=np.frombuffer(b,dtype='<i4',count=i,offset=8+28*n)
  assert 0<n<65536 and 0<i<=400000 and t.min()>=0 and t.max()<n and i%3==0 and np.isfinite(v).all() and len(b)==8+n*28+i*4
  print(label,n,i//3);o.write(b)
