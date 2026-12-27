from pathlib import Path
import csv, gzip, sys, io, statistics, re
base=Path(__file__).resolve().parent
docs=base.parent if base.name=='QA' else base.parents[1]/'VR_Art/R14_34_NEW'
folder=docs/'QA'/'Repeats'
report=docs/'Reports'
folder.mkdir(exist_ok=True)
rows=[]
for case in ['Perf174OldWild','Perf174Wild','Perf174RepeatWild','Perf174Repeat2Wild']:
 def read(ext):
  if '--check' in sys.argv:return gzip.decompress((folder/(case+ext+'.gz')).read_bytes()).decode()
  raw=Path(case+ext).read_bytes()
  if ext=='.log':raw=('\n'.join(x for x in raw.decode('utf8',errors='replace').splitlines() if x.startswith(('R166 CUT ','R166 HIT ','R161 EVENT ocean.','R174 TIER ','STAGE ','ROUND BENCH done=')))+'\n').encode()
  (folder/(case+ext+'.gz')).write_bytes(gzip.compress(raw,compresslevel=5,mtime=0))
  return raw.decode()
 samples=list(csv.DictReader(read('.csv').splitlines()))
 detail={int(r['frame']):r for r in csv.DictReader(read('_detail.csv').splitlines())}
 log=read('.log')
 assert 'ROUND BENCH done=True' in log
 cuts=re.findall('R166 CUT n=(\\d+)',log)
 assert '8686' in cuts,(case,cuts)
 s=[x for x in samples if int(x['stage'])==5 and 570<=int(x['metres'])<=950]
 def pos(m):return next(x for x in s if x['metres']==str(m))
 q=pos(594)
 delays=sorted(float(x['wall_ms']) for x in s)
 p99=statistics.quantiles(delays,n=100,method='inclusive')[98]
 peak=max(s,key=lambda x:float(x['wall_ms']))
 rows.append([case,len(s),pos(592)['wall_ms'],q['wall_ms'],q['draw_ms'],detail[int(q['frame'])-1]['ScriptRunBehaviourLateUpdate'],pos(834)['wall_ms'],f'{p99:.6f}',peak['wall_ms'],peak['metres']])
stream=io.StringIO();w=csv.writer(stream,lineterminator='\n')
w.writerow('case n t592_ms t594_ms draw594_ms previous_late_ms t834_ms p99_ms peak_ms peak_metres'.split())
w.writerows(rows)
target=report/'Repeat174.csv'
if '--check' not in sys.argv:target.write_bytes(stream.getvalue().encode())
assert target.read_bytes()==stream.getvalue().encode()
print(stream.getvalue())
