"""Check the Tuanjie captures and export paired motion reports. Python 3 + NumPy."""
from pathlib import Path
import csv,io,re
import numpy as np
d=Path('../../VR_Art/R14_17_NEW/Reports')
data=io.StringIO()
writer=csv.writer(data,lineterminator='\n')
writer.writerow(['slot','build','lift_deg','dive_deg','roll_deg','max_kmh','max_left_right_travel_mm','bump_rise_mm','bump_pitch_max','bump_pitch_min','settled_pitch_range_deg','settled_height_range_mm','contact_loss_FL_frames','contact_loss_RL_frames'])
for i in range(12):
 for key,version in [('Before','R14.16'),('After','R14.17')]:
  root=Path('Flat'+key+'157')
  log=root.with_suffix('.log').read_text('utf8',errors='replace')
  assert 'ROUND DONE errors=0' in log
  f=root/f'motion{i:02d}.csv'
  t=np.loadtxt(f,delimiter=',',skiprows=1)
  assert t.shape==(347,13) and np.isfinite(t).all()
  lift=t[20:96,4].max()-t[19,4]
  dive=t[19,4]-t[204:,4].min()
  roll=abs(t[124:183,5]-t[19,5]).max()
  speed=3.6*t[:,1].max()
  stroke=max(abs(t[:,6]-t[:,7]))*1000
  assert .1<lift<4 and .1<dive<6 and .1<roll<5 and speed>80
  a,b,c=map(float,re.search(r'^ROUND '+str(i)+r' lift=(\S+) dive=(\S+) roll=(\S+)',log,re.M).groups())
  assert np.allclose([a,b,c],[lift,dive,roll],atol=.001)
  bump=root/f'ripple{i:02d}.csv'
  rows=list(csv.reader(bump.read_text().splitlines()))[1:]
  m=np.array([r[:6] for r in rows],float)
  assert m.shape==(114,6) and np.isfinite(m).all()
  samples=(m[:,1]>=5)&(m[:,1]<=17)
  x=m[samples]
  loss=[sum(row[n]!='True' for row,on in zip(rows,samples) if on) for n in (6,7)]
  settle=m[-14:]
  pitch=np.ptp(settle[:,3]);ystop=np.ptp(settle[:,2])*1000
  rise=(max(x[:,2])-np.median(settle[:,2]))*1000
  if key=='After':
   assert 9<rise<30 and x[:,3].max()>.35 and x[:,3].min()<-.35
   assert pitch<.095 and ystop<1,(i,pitch,ystop)
  writer.writerow([i,version,*[round(y,4) for y in (lift,dive,roll,speed,stroke,rise,x[:,3].max(),x[:,3].min(),pitch,ystop)],*loss])
  ds=d/'Telemetry'
  ds.mkdir(exist_ok=True)
  for src in [f,bump]:
   (ds/(key+'_'+src.name)).write_bytes(src.read_text().replace('\r\n','\n').encode())
(d/'Suspension.csv').write_bytes(data.getvalue().encode())
print('\n'.join(data.getvalue().splitlines()[2::2]))
