"""Optional. Generate the original pre-decimation submeshes from the recorded R13 exports."""
import numpy as np,sys,struct
from pathlib import Path
def datum(index):
 root=Path(sys.argv[1]);out=[]
 with (root/('%02d.dat'%index)).open('rb') as f:
  def read(n):return np.fromfile(f,'<f4',n)
  def num():return struct.unpack('<i',f.read(4))[0]
  read(12)
  for row in (root/('%02d.tsv'%index)).read_text('utf-8-sig').splitlines()[1:]:
   name,key,position,material,valid=row.split('\t')
   m=read(12).reshape(3,4)
   n=num()
   if not n:continue
   p=read(3*n).reshape(-1,3)@m[:,:3].T+m[:,3]
   faces=[np.fromfile(f,'<i4',num()).reshape(-1,3) for k in range(num())]
   if name.startswith(('PG86_','G34_')):out.append((name,p,faces,material.split(',')))
  assert not f.read()
 return out
source={}
for slot in (9,10):
  parts=datum(13 if slot==9 else 15)
  lift=np.array([0,.0 if slot==9 else .037,0])
  pieces={0:[],1:[],3:[],4:[],5:[],9:[]}
  for key,pts,sub,mats in parts:
   for ids,mat in zip(sub,mats):
    if mat in ('M_S34_2','M_PG86_2') or mat.startswith('M_PG86_2 '):tag=0
    elif mat.startswith('M_OpacityMtl'):
     if 'Headlight' in key:continue
     tag=3
    elif mat.startswith('M_OnLightsMtl'):
     if 'Turn' in key and not '_R_L_' in key and not '_R_R_' in key:tag=9
     elif 'Reverse' in key:tag=5
     elif '_F_' in key:tag=5
     else:tag=4
    else:tag=1
    if len(ids):pieces[tag].append((pts+lift,ids))
  for tag,items in pieces.items():
   if not items:continue
   pos=np.vstack([a for a,b in items])
   face=np.vstack([b+off for (a,b),off in zip(items,np.cumsum([0]+[len(p) for p,f in items]))])
   source[f'p{slot}_{tag}']=pos
   source[f'f{slot}_{tag}']=face
np.savez_compressed(sys.argv[2],**source)
