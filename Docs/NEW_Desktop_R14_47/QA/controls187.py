"""Match new and baseline vehicle logs at equal steering/handbrake timings."""
from pathlib import Path
import sys,io,csv,statistics as st,gzip
qa=Path(__file__).resolve().parent
dest=qa.parent/'Reports/ControlDelta187.csv'
def test(path):
 rows=csv.DictReader(gzip.decompress(path.read_bytes()).decode().splitlines())
 live=[x for x in rows if int(x['age'])>=0]
 assert len(live)>=95 and all(x['impact']=='0' for x in live),path
 rates=[float(x['actualYaw']) for x in live]
 time=[float(x['fixed']) for x in live]
 acc=[abs((v-u)/round((s-z)*120)*120) for u,v,z,s in zip(rates,rates[1:],time,time[1:]) if s-z>.004]
 return live,max(map(abs,rates)),max(acc),st.quantiles(acc,n=20)[-1],max(abs(float(x['angle'])) for x in live)
pairs=[]
for f in sorted((qa/'Raw187').glob('Keys187Final*.csv.gz')):
 label=f.name.split('_')[1]
 fast='Fast187' in label
 old=f.with_name(f.name.replace('187Final','187Old' if fast else '186Final'))
 x,*before=test(old);y,*after=test(f)
 assert len(x)==len(y)
 for a,b in zip(x,y):
  assert all(a[k]==b[k] for k in ['age','req','held','gas','comfort']),label
  if 'Keys' in label:assert all(a[k]==b[k] for k in ['actualYaw','steer','angle','grip','speed']),label
 assert x[-1]['entry']==y[-1]['entry']
 assert ('Safe' in label)==(y[-1]['comfort']=='True')
 if 'Safe' in label:assert after[1]<before[1]
 pairs.append([label, len(x),x[0]['speed'],y[0]['speed'],*[round(n,3) for pair in zip(before,after) for n in pair],round((1-after[1]/before[1])*100,1),y[-1]['entry']])
assert len(pairs)==12
out=io.StringIO()
w=csv.writer(out,lineterminator='\n')
w.writerow('case samples oldStartKmh newStartKmh oldPeakYaw newPeakYaw oldPeakAccel newPeakAccel oldP95Accel newP95Accel oldPeakSlip newPeakSlip accelReduction_pct entries'.split())
w.writerows(pairs)
if '--emit' in sys.argv:dest.write_bytes(out.getvalue().encode())
else:assert dest.read_text('utf8')==out.getvalue()
print(out.getvalue())
