from pathlib import Path
import csv,statistics as st,shutil,re,sys
here=Path(__file__).resolve().parent
inpack=here.name=='QA'
q=here if inpack else here.parents[1]/'VR_Art/R14_39_NEW/QA'
rep=q.parent/'Reports'
import numpy as np
out=[]
for k in ['Old','New']:
 for r in range(1,4):
  folder=here/f'Clock{r}';dest=q/f'Clock{r}'
  tag=f'Screen179{k}QHDNightNative'
  source=folder/(tag+'_clock.csv')
  if not inpack:
   dest.mkdir(exist_ok=True)
   shutil.copyfile(source,dest/source.name)
   log=(folder/(tag+'.log')).read_text('utf8',errors='replace')
   lines=[x for x in log.splitlines() if x.startswith(('R179 surveys','R173 CLOCK','R160 BENCH','ROUND BENCH done=True'))]
   (dest/(tag+'.txt')).write_bytes(('\n'.join(lines)+'\n').encode())
  logs=(dest/(tag+'.txt')).read_text('utf8')
  assert logs.count('actual=2560x1440')==3 and logs.count('ngx=False')>=3 and logs.count('cam=True')>=3 and 'ROUND BENCH done=True' in logs
  x=[a for a in csv.DictReader((dest/source.name).open()) if 460<=int(a['frame'])<=830 or 880<=int(a['frame'])<=1280]
  ms=[float(a['ms']) for a in x]
  gpu=[float(a['gpu_ms']) for a in x if float(a['gpu_ms'])>0]
  assert len(ms)==772 and len(gpu)>740
  out.append([k,r,logs.count('active=True'),len(ms),len(gpu),1000/st.mean(ms),st.mean(gpu),np.percentile(ms,99)])
import io
s=io.StringIO()
w=csv.writer(s,lineterminator='\n')
w.writerow(['version','run','focus','frames','gpu_n','fps','gpu_ms','p99_ms'])
w.writerows([[*a[:5],*[round(b,6) for b in a[5:]]] for a in out])
dst=rep/'Triple179.csv'
if inpack:assert s.getvalue()==dst.read_text('utf8')
else:dst.write_bytes(s.getvalue().encode())
print(s.getvalue())
for group in (out[:3],out[3:]):
 print('median',group[0][0],*[round(st.median(a[i] for a in group),4) for i in range(5,8)])
