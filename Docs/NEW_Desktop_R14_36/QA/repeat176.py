"""R14.36. Run in VRwork/R14 to collect, or QA to verify archived telemetry."""
from pathlib import Path
import csv,json,gzip,io,statistics,sys
here=Path(__file__).resolve().parent
qa=here if here.name=='QA' else here.parents[1]/'VR_Art/R14_36_NEW/QA'
rep=qa.parent/'Reports'
retry=qa/'Repeats';retry.mkdir(exist_ok=True)
def p99(a):
 t=sorted(a);p=.99*(len(a)-1);j=int(p)
 return t[j]+(p-j)*(t[j+1]-t[j])
out=io.StringIO()
w=csv.writer(out,lineterminator='\n')
w.writerow('case section frames mean p99 peak peak_m over11 over16 mirrors mirror_ms'.split())
for mode in ('Night','Dry','Wild'):
 for kind in ('Old','New','OldRetry','Retry'):
  stem='Perf176'+kind+mode
  base=retry if 'Retry' in kind else qa/'Raw176'
  f=base/(stem+'.csv.gz')
  rows=list(csv.DictReader(gzip.decompress(f.read_bytes()).decode('utf-8-sig').splitlines()))
  assert len(rows)>=13000
  for tag,a,b in [('Dive',570,950),('Approach',836,1200),('Ocean',0,100000)]:
   r=[s for s in rows if int(s['stage'])==5 and a<=int(s['metres'])<=b]
   times=[float(i['wall_ms']) for i in r]
   peak=max(times)
   mirrors=[float(i['rear_ms']) for i in r if float(i['rear_ms'])>0]
   w.writerow([stem,tag,len(r),round(statistics.mean(times),4),round(p99(times),4),peak,r[times.index(peak)]['metres'],sum(x>11.111 for x in times),sum(x>16.667 for x in times),len(mirrors),round(statistics.mean(mirrors),5)])
path=rep/'Repeat176.csv'
if here==qa:assert path.read_bytes()==out.getvalue().encode()
else:path.write_bytes(out.getvalue().encode())
print('\n'.join(l for l in out.getvalue().splitlines() if ',Ocean,' in l))
