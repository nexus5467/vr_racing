from pathlib import Path
import csv,sys,gzip,json,statistics
qa=Path(sys.argv[1]);out=Path(sys.argv[2])/'Reports';out.mkdir(exist_ok=True,parents=True)
def read(stem):
 with gzip.open(qa/(stem+'.csv.gz'),'rt',encoding='utf8') as f:return list(csv.DictReader(f))
def pct(vals):
 a=sorted(vals);v=.99*(len(a)-1);i=int(v)
 return a[i]+(v-i)*(a[min(i+1,len(a)-1)]-a[i])
records=[]
pairs=[]
for i,t in enumerate('ABBABAAB',1):
 v='Old' if t=='A' else 'New'
 stem=f'Screen183Visual{i}{v}QHDNightNative'
 c=read(stem+'_clock');w=read(stem+'_weather')
 hints=[r for r in w if 350<=int(r['tick'])<=410]
 assert len(hints)==61 and all(r['mode']=='4' and float(r['night'])>.98 for r in hints)
 txt=(qa/(stem+'.txt')).read_text('utf8')
 state=''.join('1' if 'active=True' in s else '0' for s in txt.splitlines() if s.startswith('R173 CLOCK '))
 assert len(state)==3
 frame=[r for r in c if 350<=int(r['frame'])<=410]
 val=[float(r['ms']) for r in frame];gpu=[float(r['gpu_ms']) for r in frame if float(r['gpu_ms'])>0]
 assert len(val)==61 and len(gpu)>=55,(stem,len(gpu))
 records.append(dict(case=stem,version=v,focus=state,window='350-410',min_m=hints[0]['m'],max_m=hints[-1]['m'],frames=len(val),mean=round(statistics.mean(val),4),p99=round(pct(val),4),peak=round(max(val),4),gpu=round(statistics.mean(gpu),4),over11=sum(x>11.11 for x in val)))
with (out/'Launch183.csv').open('w',encoding='utf8',newline='') as f:
 w=csv.DictWriter(f,list(records[0]),lineterminator='\n');w.writeheader();w.writerows(records)
for j in range(0,8,2):
 a,b=records[j:j+2]
 if a['focus']==b['focus'] and a['focus'] in ('111','000'):
  pairs.extend([a,b])
print('First bend, 61 frames per run. Aligned focus pairs')
for focus in ['111','000']:
 for version in ['Old','New']:
  g=[r for r in pairs if r['version']==version and r['focus']==focus]
  if g:print(focus,version,len(g),[(field,round(statistics.median(r[field] for r in g),3)) for field in ('mean','p99','peak','gpu')])
