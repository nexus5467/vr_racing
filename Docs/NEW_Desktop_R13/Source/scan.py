from pathlib import Path
import numpy as np, struct,sys
def load(i):
 f=open('datum/%02d.dat'%i,'rb')
 l=Path('datum/%02d.tsv'%i).read_text('utf-8-sig').splitlines()
 read=lambda n:np.fromfile(f,'<f4',n)
 num=lambda:struct.unpack('<i',f.read(4))[0]
 e=read(12).reshape(3,4)
 r={}
 for row in l[1:]:
  name,k,pos,mat,valid=row.split('\t')
  m=read(12).reshape(3,4)
  n=num()
  if n:
   v=read(3*n).reshape(-1,3);x=v@m[:,:3].T+m[:,3]
   t=[np.fromfile(f,'<i4',num()).reshape(-1,3) for _ in range(num())]
   r[name]=(x,t,m,mat.split(','),v)
  elif name not in r:r[name]=(None,None,m,[],None)
 assert not f.read()
 return e,r
def bounds(x):return ' '.join('%.3f'%a for a in np.r_[x.min(0),x.max(0)])
if __name__=='__main__':
 for i in map(int,sys.argv[1:]):
  e,r=load(i);print(i,e[:,3])
  for key,(x,t,m,slots,v) in r.items():
   if x is None:
    if 'teer' in key:print(key,'pivot',m[:,3])
    continue
   if not (key in ['Near','Body','Dashboard','interior_car','Fer_SteerWheel','Wheel_Lacing','Turbine_Trim','Door_Controls','Cabin_Piping','Motorbike_Handlebar','Body_Front'] or key.endswith(('_Cabin','_Body','_Wheel')) or key.startswith(('Console_','Dials')) or 'Door' in key and 'Glass' not in key):continue
   print(key, len(x),bounds(x),'origin',m[:,3].round(3))
   if key in ['Near','Body','interior_car','Wheel_Lacing','Turbine_Trim','Motorbike_Handlebar'] or key.endswith(('_Cabin','_Wheel')):
    for j,tri in enumerate(t):
     if len(tri)>0: print(' ',j,slots[j] if j<len(slots) else '?',bounds(x[tri.ravel()]))
   if key.startswith(('Console_', 'Dials','Steering_', 'Fer_Steer')):print(m.round(4),bounds(v))
