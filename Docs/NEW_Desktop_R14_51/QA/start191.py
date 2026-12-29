"""Check warm-up ON/OFF across the six interleaved 3840x2160 launch logs."""
from pathlib import Path
import io,csv,re,statistics as st,sys
p=Path(__file__).resolve().parent.parent/'Reports'
data=[]
for seq,suffix in enumerate(['Cold','','WarmB','ColdB','ColdC','WarmC'],1):
 f=p/('Real191UHDCheck'+suffix+'HighNightPark.txt')
 lines=f.read_text('utf8').splitlines()
 def events(k):
  return [dict(item.split('=',1) for item in row.split() if '=' in item) for row in lines if row.startswith(k+' ')]
 cold=suffix.startswith('Cold')
 assert len(events('R191 DISPLAY'))==int(not cold)
 assert len(events('R191 FIRST'))==1
 assert 'ROUND BENCH done=True check=True frames=183 input=3840x2160 dst=3840x2160 updates=0' in lines
 first=events('R191 FIRST')[0]
 warm=events('R191 DISPLAY')
 data.append([seq,'OFF' if cold else 'ON',float(warm[0]['seconds']) if warm else 0,float(first['render']),float(first['absolute']),float(first['preContext']),f.name])
for mode in ('OFF','ON'):
 batch=[r for r in data if r[1]==mode]
 assert len(batch)==3
 data.append(['median',mode,*[st.median(r[k] for r in batch) for k in range(2,6)],''])
 print(data[-1])
out=io.StringIO()
w=csv.writer(out,lineterminator='\n')
w.writerow('run warmup hall_s first_render_ms engine_elapsed_s pre_context_ms source'.split())
w.writerows(data)
f=p/'First191.csv'
if '--emit' in sys.argv:f.write_bytes(out.getvalue().encode('utf8'))
else:assert f.read_text('utf8')==out.getvalue()
