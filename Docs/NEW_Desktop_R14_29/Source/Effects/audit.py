"""NEW R14.29. Compare tyre marks, puffs, sound envelopes and physical wheel slip."""
from pathlib import Path
import csv,gzip,sys,io,statistics
here=Path(__file__).resolve().parent
folder=Path(sys.argv[1]) if len(sys.argv)>1 and not sys.argv[1].startswith('--') else here.parent/'Thermal'/'Samples'
sources=sorted(f for f in folder.iterdir() if f.name.startswith(('Heat169Brake','Run169Skid','Lap169Skid','Last169Skid')) and f.name.endswith(('_heat.csv','_heat.csv.gz')))
if '--lap' in sys.argv:
 sources=[p for p in sources if p.name.startswith('Lap169')]
else:
 sources=[p for p in sources if not p.name.startswith('Lap169')]
def read(path):
 data=gzip.decompress(path.read_bytes()) if path.suffix=='.gz' else path.read_bytes()
 wheel=list(csv.DictReader(io.StringIO(data.decode('utf-8-sig'))))
 assert len(wheel)%4==0 and len(wheel)>20,path
 for j in range(0,len(wheel),4):
  group=wheel[j:j+4];row=group[0]
  assert [v['id'] for v in group]==list('0123')
  assert len({v['tick'] for v in group})==1
  assert len({(v['marks'],v['puffs'],v['squeal'],v['scrub']) for v in group})==1
  yield dict(tick=int(row['tick']),speed=float(row['kmh']),
             marks=int(row['marks']),puffs=int(row['puffs']),
             squeal=float(row['squeal']),scrub=float(row['scrub']),
             ground=sum(int(v['ground']) for v in group),
             slip=max(float(v['slip']) for v in group))
def check(path):
 a=list(read(path))
 moving=air=smoke=mark=strong=mute=0
 high=[];quiet=[]
 for i,v in enumerate(a):
  assert all(0<=v[k]<=1 for k in ('squeal','scrub','slip'))
  if not i:continue
  prev=a[i-1]
  assert v['tick']-prev['tick']==1
  dm=v['marks']-prev['marks'];dp=v['puffs']-prev['puffs']
  assert 0<=dm<=4 and 0<=dp<=12
  if not v['ground']:
    air+=1;assert not (dm or dp or v['squeal'] or v['scrub']), (path,v)
  if v['speed']>=25 and v['ground']:
   moving+=1
   sound=max(v['squeal'],v['scrub'])
   if v['slip']>=.48:
    strong+=1;high.append(sound)
    if not sound:mute+=1
   if i>=5 and all(s['slip']<.02 for s in a[i-5:i+1]):
    quiet.append(sound)
   if dm:mark+=1
   if dp:smoke+=1
   if v['slip']<.01 and prev['slip']<.01:assert not dm and not dp
 assert not mute,(path,mute)
 def mean(x):return f'{statistics.mean(x):.5f}' if x else ''
 return [path.name.split('_heat')[0],len(a),moving,air,strong,mark,smoke,a[-1]['marks']-a[0]['marks'],a[-1]['puffs']-a[0]['puffs'],f'{max(v["squeal"] for v in a):.5f}',f'{max(v["scrub"] for v in a):.5f}',mean(high),len(quiet),mean(quiet),mute]
assert sources,'No telemetry under '+str(folder)
rows=list(map(check,sources))
o=io.StringIO();w=csv.writer(o,lineterminator='\n');w.writerow('case frames moving airborne strong marking smoking segments puffs peak_shear peak_scrub strong_sound quiet_frames quiet_sound silent_strong'.split());w.writerows(rows)
if '--export' in sys.argv:
 (here/'response.csv').write_bytes(o.getvalue().encode())
elif '--lap' in sys.argv or '--preview' in sys.argv:print(o.getvalue()[:1300])
else:assert (here/'response.csv').read_text('utf8')==o.getvalue()
print('PASS',len(rows),'runs',*[str(sum(r[i] for r in rows))+' '+k for i,k in [(1,'frames'),(3,'airborne'),(4,'strong'),(7,'marks'),(8,'puffs'),(14,'silent')]])
