import struct,numpy as np
from pathlib import Path
base=Path('../../VR_Racing_R10_Playtest/Assets/NEW_R10/Resources')
with (base/'R10Kit.bytes').open('wb') as out:
 for name in ['Coachwork','Optics','Alloy','Caliper','CoachTrim','Tyre','RearPane','InnerArch']:
  raw=Path('parts/'+name+'.bin').read_bytes();n,m=struct.unpack_from('<ii',raw)
  print(name,n,m//3)
  assert n<65536 and len(raw)==8+28*n+4*m
  out.write(raw)
with (base/'R10Reflections.bytes').open('wb') as out:
 for i in range(17):
  data=Path('env/%02d.raw'%i).read_bytes()
  assert len(data)==12+160*160*4*6
  out.write(data)
