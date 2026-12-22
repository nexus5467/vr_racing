from pathlib import Path
import io,numpy as np,shutil,struct,json,sys
old=Path(sys.argv[1])
out=Path(sys.argv[2])
mask=json.loads(Path('seatmask.json').read_text())
src=io.BytesIO((old/'R13Park.bytes').read_bytes())
f=io.BytesIO()
for k in range(20):
 count,slot,n=struct.unpack('<iii',src.read(12))
 values=np.frombuffer(src.read(n*4),'<i4')
 if str(k) in mask:
  assert slot==1 and count>max(mask[str(k)])
  values=np.unique(np.r_[values,mask[str(k)]]).astype('<i4')
 f.write(struct.pack('<iii',count,slot,len(values)))
 f.write(values.tobytes())
assert not src.read()
(out/'R13Park.bytes').write_bytes(f.getvalue())
shutil.copyfile('R14Cabins.bytes',out/'R12Cabins.bytes')
shutil.copyfile('R14Field.bytes',out/'R13Field.bytes')
