"""Build R164Line.bytes from the existing left/right route exports and bank profile."""
from pathlib import Path
import csv,struct,sys,math
base=Path(sys.argv[1]);dst=Path(sys.argv[2])
def read(file):
 with (base/file).open(encoding="utf-8-sig") as f:return [list(map(float,r)) for r in csv.reader(f)]
left=read("routeL.csv");right=read("right.csv")
assert [next(i for i,r in enumerate(left) if r[0]==k) for k in range(7)]==[0,612,3445,4696,5347,6648,9045]
assert len(left)==11298 and len(right)==11287
banks=struct.unpack('<11298f',(base/'cant164.f32').read_bytes())
out=bytearray(b'R164')
for i,(s,x,y,z,v) in enumerate(left):
 assert all(math.isfinite(t) for t in (x,y,z,v,banks[i])) and abs(banks[i])<.85 and 0<v<110
 out.extend(struct.pack('<fffff',x,y,z,v,banks[i]))
# Re-sample only the fork. Endpoints retain the shared stationing.
lo,hi=7338,8188
for i in range(lo,hi+1):
 u=(i-lo)/(hi-lo)
 idx=i-11*u
 j=math.floor(idx);t=idx-j
 value=[(1-t)*a+t*b for a,b in zip(right[j][1:4],right[j+1][1:4])]
 k=min(1,(i-lo)/9,(hi-i)/9)
 out.extend(struct.pack('<fff',*[l+(r-l)*k for l,r in zip(left[i][1:4],value)]))
dst.write_bytes(out)
print(len(left),hi-lo+1,len(out))
