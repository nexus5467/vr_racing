from pathlib import Path
import numpy as np,struct,sys,math
root=Path(sys.argv[1])
side=(root/'NEW_R10/Resources/R144Sides.bytes').open('rb')
pane=(root/'NEW_R10/Resources/R13Windows.bytes').open('rb')
ids=(0,1,3,4,6,7,9,10,12,13,15,17)
for id in range(20):
 n,t,w,width,height=struct.unpack('<iiiff',pane.read(20))
 pane.seek((n+w)*20+t*2,1)
 vertices,tri=struct.unpack('<ii',side.read(8))
 data=np.frombuffer(side.read(vertices*28),'<f4').reshape(-1,7)
 side.seek(2*tri,1)
 if id not in ids:continue
 if id==0:
  raw=(root/'_Import/Ferrari812/Parts/windshield_car.asset').read_text().split('_typelessdata: ')[-1].splitlines()[0]
  pos=np.frombuffer(bytes.fromhex(raw),'<f4').reshape(306,-1)[:218,:3]
  u=pos[:,0]-.011+.004*((pos[:,1]-.824)/.394).clip(0,1)
  v=(pos[:,1]-.828)*2.23
  width,height=1.608,.86
 else:
  data=data[abs(data[:,-1])<.5]
  pos=data[:,:3];u,v=data[:,3],data[:,4]
 M=np.array([np.ones_like(u),v,v**2,v**3,v**4,u**2,u**2*v,u**2*v*v,u**4],dtype=float).T
 coeff,*_=np.linalg.lstsq(M,pos[:,1:],rcond=None)
 err=np.linalg.norm(pos[:,1:]-M@coeff,axis=1)
 def num(q):
  return (('%.7f'%q) if abs(q)>1e-7 else '0')+'f'
 print('case',id,': return new float[]{'+','.join(map(num,coeff.flatten(order='F')))+'};')
