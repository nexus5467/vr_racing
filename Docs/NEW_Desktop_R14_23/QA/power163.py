"""Rebuild the fixed-step powertrain table from the two lossless data files."""
from pathlib import Path
import csv,io,gzip,sys,shutil
here=Path(__file__).resolve().parent
local=here.name=='R14'
root=here.parents[1]/'VR_Art/R14_23_NEW' if local else here.parent
qa=root/'QA'
names=['812','Fastback','Electric GT','Hyper','Pocket','Rally','Targa','Track','Widebody','PG86','S34','4x4']
def read(label,version):
 f=qa/(label+'.csv.gz')
 if local:
    source=here/version/'torque.csv'
    raw=source.read_bytes()
    f.write_bytes(gzip.compress(raw,compresslevel=6,mtime=0))
 raw=gzip.decompress(f.read_bytes()).decode('ascii')
 return list(csv.DictReader(io.StringIO(raw)))
def shifts(rows):
 return sum(a['gear']!=b['gear'] for a,b in zip(rows,rows[1:]))
def case(data,k,slot):
 return [r for r in data if r['case']==k and int(r['slot'])==slot]
def flight(rows):
 return [r for r in rows if r['air']=='True']
stock=read('StockTorque','Verified162')
final=read('RaceTorque',sys.argv[1] if len(sys.argv)>1 else 'Checked163')
if local:shutil.copyfile(__file__,qa/'power163.py')
summary=io.StringIO()
out=csv.writer(summary,lineterminator='\n')
out.writerow('slot,model,lift_rpm,open_rpm,coast_rpm,axle_lift,axle_open,axle_coast,grip_ms,air_s,gear_changes_before,gear_changes_after'.split(','))
for i in range(12):
 before=case(stock,'jump',i)
 run=case(final,'jump',i)
 gas=flight(run);release=flight(case(final,'coast',i))
 assert len(gas)>50 and len(release)>50
 for m in [gas,release]:
    assert all(float(q['normal_n'])==0 and float(q['rpm'])<=float(q['cutoff']) for q in m)
    assert min(float(q['grip']) for q in m)<=.59
    assert len(set(q['gear'] for q in m))==1
 assert float(gas[-1]['rpm'])>float(gas[0]['rpm'])>float(release[-1]['rpm'])
 assert float(gas[-1]['axle_rpm'])>float(gas[0]['axle_rpm'])>float(release[-1]['axle_rpm'])
 rear=run[run.index(gas[-1])+1:]
 assert rear and float(rear[-1]['grip'])==1
 assert all(float(v['grip'])<=float(w['grip']) for v,w in zip(rear,rear[1:]))
 step=next(j for j,q in enumerate(rear) if float(q['grip'])>=.999)
 out.writerow([i,names[i],gas[0]['rpm'],gas[-1]['rpm'],release[-1]['rpm'],gas[0]['axle_rpm'],gas[-1]['axle_rpm'],release[-1]['axle_rpm'],round(1000*step/120),f'{len(gas)/120:.3f}',shifts(before),shifts(run)])
(root/'Reports/Powertrain.csv').write_bytes(summary.getvalue().encode())
print(summary.getvalue())
