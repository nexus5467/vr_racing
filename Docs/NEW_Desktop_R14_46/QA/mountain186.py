"""Recompute active opponents in the mountain pass from 5 Hz sampled world positions."""
from pathlib import Path
import math,sys,gzip,csv,io,itertools
qa=Path(__file__).resolve().parent
dest=qa.parent/'Reports/Mountain186.csv'
def xyz(r,k):
 return [float(r[d+k]) for d in 'xyz']
def longest(values):
 return round(.2*max([len(list(it)) for key,it in itertools.groupby(values) if not key] or [0]),1)
def pct(values):
 return round(sum(values)*100/len(values),1)
data=[]
for f in sorted((qa/'Raw186').glob('Tour186*_track.csv.gz')):
 records=csv.DictReader(gzip.decompress(f.read_bytes()).decode().splitlines())
 flags=[];front=[];active=[]
 for r in records:
  if r['segment']!='1':continue
  gaps=[]
  for i in range(7):
   if not int(r['visible'])&(1<<i):continue
   ds=float(r['s'+str(i)])-float(r['p'])
   if abs(ds)<=80 and math.dist(xyz(r,''),xyz(r,str(i)))<=80:gaps.append(ds)
  flags.append(len(gaps)>0)
  active.append(int(r['visible'])!=0)
  front.append(any(g>2.5 for g in gaps))
 assert len(flags)>500
 data.append([f.name.split('_track')[0],len(flags),pct(active),pct(flags[:50]),pct(flags),longest(flags),pct(front),longest(front)])
assert len(data)==11
s=io.StringIO()
w=csv.writer(s,lineterminator='\n')
w.writerow('run samples active_pct entry10_near80_pct near80_pct empty_s ahead80_pct noAhead_s'.split())
w.writerows(data)
if '--emit' in sys.argv:dest.write_bytes(s.getvalue().encode())
else:assert s.getvalue()==dest.read_text(encoding='utf8')
print(s.getvalue())
