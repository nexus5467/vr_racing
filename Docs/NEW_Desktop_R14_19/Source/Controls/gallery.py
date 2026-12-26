"""Verify R150Cabins display card remapping and triangle ownership by source-byte identity."""
from verify import parse
import re,sys
import numpy as np
from pathlib import Path
# e4eed109 table for the 11 CAB3 displays. PG86 uses the dedicated stand.
old={0:(8765,9797,0,0),1:(9097,11328,26524,26804),3:(7781,10012,25208,25488),
4:(8153,10384,25580,25860),6:(9181,11412,26608,26888),7:(7823,10158,25458,25738),
9:(8753,10984,26180,26460),10:(7657,9992,25292,25572),12:(7653,9988,25288,25568),
15:(2274,4548,36189,36775),17:(0,2424,34026,34612)}
def extract(v,f,lo,hi,lower,end):
 mask=np.zeros(len(v),bool);mask[lo:hi]=True;mask[lower:end]=True
 assert np.array_equal(mask[f].any(1),mask[f].all(1))
 assert not v['k'][mask].any()
 remap=np.cumsum(mask)-1
 return v[mask],remap[f[mask[f[:,0]]]]
def check(before,after,code):
 fits=code.read_text(encoding='utf-8-sig')
 a,b=parse(before),parse(after)
 print('cab,n,lo,hi,lower,end,hinge_vertices,hinge_faces,byte_identical')
 for i,(lo,hi,lower,end) in old.items():
  v,f=a[i][1][0];w,g=b[i][1][0]
  ids=np.r_[0,np.cumsum(v['k']==0)]
  new=ids[[lo,hi,lower,end]]
  active=re.search(r'new Fit\('+str(i)+r',(\d+),(\d+),(\d+),(\d+),(\d+),',fits)
  assert list(map(int,active.groups()))==[len(w),*new],i
  v0,f0=extract(v,f,lo,hi,lower,end)
  v1,f1=extract(w,g,*new)
  assert v0.tobytes()==v1.tobytes() and f0.tobytes()==f1.tobytes(),i
  print(i,len(w),*new,len(v0),len(f0),'yes',sep=',')
if __name__=='__main__':check(*map(Path,sys.argv[1:]))
