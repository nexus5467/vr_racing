"""Compare the runtime fit to the installed windshield meshes.
python -B validate_blades.py <Assets> [R14_31 staging]
"""
from pathlib import Path
import numpy as np,struct,sys,math
root=Path(sys.argv[1])
side=(root/'NEW_R10/Resources/R144Sides.bytes').open('rb')
pane=(root/'NEW_R10/Resources/R13Windows.bytes').open('rb')
ids=(0,1,3,4,6,7,9,10,12,13,15,17)
import re
staging=Path(sys.argv[2]) if len(sys.argv)>2 else root/'NEW_R10'
cs=(staging/'Runtime/R171Wipers.cs').read_text('utf8')
print('id  axes  n   residual_mm_p95  axis_gap_mm_min  sweep_area')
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
 row=re.search(r'case '+str(id)+r' : return new float\[\]\{([^}]+)\}',cs)
 assert row
 fitted=np.array([float(s.rstrip('f')) for s in row[1].split(',')]).reshape(2,9).T
 M=np.array([np.ones_like(u),v,v**2,v**3,v**4,u**2,u**2*v,u**2*v*v,u**4],dtype=float).T
 error=np.linalg.norm(pos[:,1:]-M@fitted,axis=1)
 assert np.percentile(error,95)<(.019 if id==0 else .006)
 if id==0: arms=[(-.061,.018,.703,.11,1.34),(.565,.015,.703,.11,1.34)]
 else:
  single=id in (4,10)
  rise=.13 if height>=1.04 else .08
  radius=.721*width if single else min(height*.94,width*.536)
  arms=[((.157 if single else -.013)*width,.008,radius,.086,1.49+rise)]
  if not single:arms.append((.432*width,.008,.909*radius,.096,1.27+rise))
 gap=10
 for i in range(101):
  def blade(x,y,length,rest,span):
   angle=rest+span*i/100
   tip=np.array([-math.cos(angle),math.sin(angle)])*length
   return np.array([x,y])+tip*np.linspace(.13,.994,101)[:,None]
  positions=[blade(*arm) for arm in arms]
  assert np.isfinite(positions).all()
  if len(positions)>1:
   a,b=positions
   gap=min(gap,np.linalg.norm(a[:,None,:]-b[None,:,:],axis=2).min())
 assert gap>.048
 good=0
 for ix in range(17):
  for iy in range(17):
   x=width*(-.31+.01*ix);y=height*(.24+.016*iy)
   if any(.143*length<=math.hypot(x-px,y-py)<=.99*length and
       rest<=math.atan2(y-py,px-x)<=rest+span for px,py,length,rest,span in arms):
    good+=1
 assert good==289
 print(id,len(arms),len(u),round(np.percentile(error,95)*1000,3),round(gap*1000,2) if len(arms)>1 else '-',good)
print('PASS 12 driver apertures, 101 sampling angles per linkage')
