from pathlib import Path
import struct,sys,math,csv
from io import BytesIO
names=['812 GTS','V8 Fastback','Electric GT','Hypercar','Pocket Rocket','Rally Hatch','Targa','Track Day','Widebody','PG86','S34','GMS 4x4']
data=BytesIO(Path(sys.argv[1]).read_bytes())
assert data.read(4)==b'R177'
out=[]
for slot,name in enumerate(names):
 v,q=struct.unpack('<ii',data.read(8))
 assert 128<=v<=4096 and 0<q<=15000 and q%3==0
 points=list(struct.iter_unpack('<fffbbbB',data.read(v*16)))
 assert len(points)==v and all(math.isfinite(val) for row in points for val in row[:3])
 idx=struct.unpack('<'+'H'*q,data.read(q*2))
 assert max(idx)<v and len(set(idx))>=128
 dim=[round(max(z)-min(z),3) for z in list(zip(*points))[:3]]
 assert all(0.5<val<8 for val in dim)
 out.append([slot,name,v,q//3,*dim])
assert not data.read(1)
with (Path(__file__).resolve().parents[1]/'Reports/GhostMeshes197.csv').open('w',newline='',encoding='utf8') as f:
 a=csv.writer(f,lineterminator='\n');a.writerow('slot name vertices triangles width_m height_m length_m'.split());a.writerows(out)
print('Checked',len(out),'slots, triangles per proxy',min(x[3] for x in out),max(x[3] for x in out))
