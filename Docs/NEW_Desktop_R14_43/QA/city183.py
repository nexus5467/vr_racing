"""python -B city183.py Raw183 destination"""
import sys,csv,json,gzip,statistics as st,math,re
from pathlib import Path
qa=Path(sys.argv[1]);out=Path(sys.argv[2])/'Reports';out.mkdir(parents=True,exist_ok=True)
def read(n):
 with gzip.open(qa/(n+'.csv.gz'),'rt',encoding='utf8') as f:return list(csv.DictReader(f))
def stats(x):
 a=sorted(x);v=.99*(len(a)-1);i=int(v)
 return [round(st.mean(a),4),round(a[i]+(v-i)*(a[min(i+1,len(a)-1)]-a[i]),4),round(a[-1],4),sum(q>11.11 for q in a),sum(q>16 for q in a)]
def summary(n,kind,rows):
 peak=max(rows,key=lambda r:r['wall'])
 return dict(case=n,window=kind,n=len(rows),**dict(zip(('mean','p99','peak','over11','over16'),stats([r['wall'] for r in rows]))),
   peakAt=peak['m'],peakFrame=peak['f'],peakDraw=peak['draw'],peakPrevPost=peak['post'],peakPrevBatch=peak['batch'],peakFixed=peak['fixed'],
   **{k+'P99':stats([x[k] for x in rows])[1] for k in ['fixed','phys','post','batch','canvas','draw','rear','stream','chunks']})
sections=[];total={};series=[]
for i,v in enumerate(["OldDry","NewDry","NewNight","OldNight","NewDry","OldDry","OldNight","NewNight","OldDry","NewDry","NewNight","OldNight"],1):
 n=f'PerfCity183P{i:02d}{v}';log=(qa/(n+'.txt')).read_text('utf8')
 for word in ('ROUND BENCH done=True stage=0','entrants=8','ticks=650','dimensions=640x360','size=1600x900 msaa=2','tier=1','camera=True','R167 CAR 0','gpu=NVIDIA GeForce RTX 4060 Laptop GPU'):
  assert word in log,(n,word)
 ver='Old' if 'Old' in v else 'New';wet='Night' in v
 main=read(n);fine=read(n+'_detail');assert len(main)==650 and float(main[-1]['metres'])>=350
 assert all(r['stage']=='0' for r in main)
 rows=[]
 for r in main[120:]:
  j=int(r['frame']);d=fine[j];p=fine[j-1]
  assert int(d['frame'])==j==int(p['frame'])+1 and j==int(r['tick'])+1
  rows.append(dict(m=int(r['metres']),f=j,wall=float(r['wall_ms']),draw=float(r['draw_ms']),rear=float(r['rear_ms']),fixed=float(d['FixedUpdate']),phys=float(d['PhysicsFixedUpdate']),stream=float(d['UpdateTextureStreamingManager']),post=float(p['PostLateUpdate']),batch=float(p['BatchModeUpdate']),canvas=float(p['PlayerUpdateCanvases']),chunks=float(p['ShaderUnloadChunks'])))
 for tag,lo,hi in [('Launch',0,180),('Streets',0,310),('At116',104,128),('At202',190,214),('Full',0,999)]:
  part=[r for r in rows if lo<=r['m']<=hi]
  total.setdefault((ver,tag),[]).extend(part);sections.append(summary(n,tag,part))
 total.setdefault((ver,'Rain' if wet else 'Dry'),[]).extend(rows)
 series.append(dict(name=n,version=ver,weather='Night' if wet else 'Dry',stats=stats([r['wall'] for r in rows])))
result={}
for k in ['Full','Launch','Streets','At116','At202','Rain','Dry']:
 result[k]=[summary(v,k,total[v,k]) for v in ('Old','New')]
 sections.extend(result[k])
 print(k,*[(r['n'],r['p99'],r['peak'],r['peakAt'],r['over11'],r['over16']) for r in result[k]])
with (out/'Sections183.csv').open('w',newline='',encoding='utf8') as f:
 w=csv.DictWriter(f,list(sections[0]),lineterminator='\n');w.writeheader();w.writerows(sections)
delta=[]
for j in range(0,len(series),2):
 p=sorted(series[j:j+2],key=lambda x:x['version'],reverse=True)
 assert p[0]['version']=='Old' and p[1]['version']=='New' and p[0]['weather']==p[1]['weather']
 delta.append(round(p[1]['stats'][1]-p[0]['stats'][1],4))
(out/'City183.json').write_bytes((json.dumps(dict(summary=result,samples=series,pairedP99=delta),indent=2,ensure_ascii=False)+'\n').encode())
print('pair differences',delta)
