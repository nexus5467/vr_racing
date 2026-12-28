from pathlib import Path
import csv,math,statistics as st,sys,json,re,gzip,hashlib
doc=Path(__file__).resolve().parent.parent
rep=doc/'Reports'
pts=[]
for case,slot,level in [('Alt',9,1),('Low',0,0)]:
 for version in ('Old','New'):
  name=f'Perf186{version}{case}Park'
  f=doc/'QA'/'Raw186'/(name+'.csv.gz')
  rows=list(csv.DictReader(gzip.decompress(f.read_bytes()).decode().splitlines()))
  for stage,label in [(-1,'Full'),(0,'City'),(1,'Mountain'),(4,'Bridge'),(5,'Ocean'),(6,'Finale')]:
   selected=[r for r in rows if int(r['tick'])>=120 and (stage<0 or int(r['stage'])==stage)]
   assert len(selected)>200
   walls=[float(r['wall_ms']) for r in selected];draws=[float(r['draw_ms']) for r in selected]
   stats=[st.median(walls),st.quantiles(walls,n=100)[98],max(walls),st.median(draws),st.quantiles(draws,n=100)[98]]
   pts.append([name,label,level,slot,len(selected),*[round(x,4) for x in stats],sum(s>16.67 for s in walls),int(selected[-1]['mirror_frames'])-int(selected[0]['mirror_frames'])])
   if label in ['Full','Ocean']: print(*pts[-1])
o=__import__('io').StringIO()
w=csv.writer(o,lineterminator='\n')
w.writerow('test sector tier car samples wall50_ms wall99_ms max_ms draw50_ms draw99_ms over16_67 mirrorUpdates'.split())
w.writerows(pts)
assert (rep/'Perf186.csv').read_text(encoding='utf8')==o.getvalue()
