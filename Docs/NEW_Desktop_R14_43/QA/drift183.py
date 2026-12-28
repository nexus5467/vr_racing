"""NEW R14.43. python -B drift183.py Raw183 destination"""
from pathlib import Path
import gzip,csv,sys,math,json,re
src=Path(sys.argv[1]);dst=Path(sys.argv[2])/'Reports';dst.mkdir(exist_ok=True,parents=True)
def read(stem):
 with gzip.open(src/(stem+'.csv.gz'),'rt',encoding='utf8') as f:
  return [{k:1 if v=='True' else 0 if v=='False' else float(v) for k,v in r.items()} for r in csv.DictReader(f)]
def write(name,rows):
 with (dst/(name+'.csv')).open('w',encoding='utf8',newline='') as f:
  w=csv.DictWriter(f,list(rows[0]),lineterminator='\n');w.writeheader();w.writerows(rows)
def log(n):return (src/(n+'.txt')).read_text('utf8')
keys=[];traces={};captures={}
def take(n):
 prefix,case,car=n.split('_');slot=int(car)
 hz=int(re.search(r'(\d+)$',case)[1])
 lines=log(n)
 assert f'KEYS DONE {case} slot={car} driver=True source=Keyboard' in lines,n
 assert 'KEYS CHECK same=True dev=True down=True' in lines
 data=[r for r in read(n) if 0<=r['age']<=hz]
 assert len(data)==hz+1 and all(r['age']==i and r['adapter']==1 for i,r in enumerate(data)),n
 def series(k):return [r.get(k,0) for r in data]
 def first(pred):return next((r['age'] for r in data if pred(r)),None)
 def peak(k):return max(map(abs,series(k)))
 def duration(i):return None if i==None else round(1000*i/hz,1)
 release=next((i for i in range(1,len(data)) if data[i-1]['hb'] and not data[i]['hb']),None)
 rear=first(lambda r:release!=None and r['age']>release and r['grip']>=.99 and r['entry']>0)
 if release==None or min(series('grip'))>.98:rear=None
 r=dict(version=prefix,op=case,slot=slot,hz=hz,start_kmh=data[0]['speed'],end_kmh=data[-1]['speed'],peak_deg=peak('angle'),min_grip=min(series('grip')),active_ms=duration(sum(series('active')[:-1])),entry=int(peak('entry')),transfers=int(peak('trans')),first_ms=duration(first(lambda r:r['active'])),release_ms=duration(release),recovery_ms=duration(rear-release if rear!=None else None),angle_at_1s=data[-1]['angle'],rear_at_1s=data[-1]['grip'],lateral_load=peak('weight'),pitch_load=peak('axle'),feedback=peak('wheel'),rack_min=min(series('rack')),comfort=int(peak('comfort')),dents=int(peak('impact')))
 if prefix!='Keys183BaseOld':
  assert r['rack_min']>=.8599 and r['feedback']<=(1.401 if 'Safe' in case else 12.001),n
  assert peak('voices')<=2,n
 if prefix=='Keys183Final' and case.startswith('Brake'):assert all(not a['entry'] for a in data if a['age']/hz<.26)
 if prefix=='Keys183Final' and case.startswith(('Opposite','Release','Base','Late')):assert not r['entry'],n
 if prefix=='Keys183Final' and case.startswith('Early'):
  assert r['entry']==1 and r['min_grip']<.95 and r['active_ms']>120,n
 if slot==0 and prefix!='Keys183New':
  traces[n]={'sample':r,'values':{k:series(k) for k in ('hb','req','steer','angle','grip','target','gas','speed','active','settling','weight','axle','wheel','rack')}}
 captures[prefix,case,slot]=data;keys.append(r)
for f in sorted(src.glob('Keys183*.csv.gz')):take(f.name[:-7])
assert len(keys)==87,len(keys)
for i in range(12):
 a,b=(captures[ver,'EarlyKeys120',i] for ver in ('Keys183New','Keys183Final'))
 assert all(abs(x['angle']-y['angle'])<.1 for x,y in zip(a,b)),i
for k in ['HoldKeys120','HoldRaw120','HoldDeck120']:
 a=captures['Keys183Final',k,0];b=captures['Keys183Final','HoldKeys120',0]
 for x,y in zip(a,b):assert x['angle']==y['angle'] and x['grip']==y['grip']
write('Keyboard183',keys)
print(len(keys),'keyboard runs. 120 Hz: entries, controlled transfers, minimum grip, steering motion')
for r in keys:
 if r['version']=='Keys183Final' and r['slot']==0:
  print(r['op'],r['peak_deg'],r['min_grip'],r['active_ms'],r['transfers'],r['recovery_ms'],r['feedback'])
skids=[]
for version in (182,183):
 for car in ('ReelSkidKeys812','SkidKeysNight812','SkidKeysCoast812','SkidKeysFlick812','SkidKeysFlickPG86','SkidKeysFlickGMS','SkidKeysPG86','SkidKeysS34','SkidKeysGMS'):
  n=f'Perf{version}'+('Reel' if version==182 and car=='SkidKeysFlickPG86' else '')+car
  drive=read(n+'_slide');tyre=read(n+'_heat');fx={int(r['tick']):r for r in tyre if r['id']==3}
  assert 'ROUND BENCH done=True turns=3' in log(n)
  proof=next(s for s in log(n).splitlines() if s.startswith('R169 FX '))
  assert 'broken=0' in proof and 'voices=2' in proof,n
  for i in range(1,4):
   a=[q for q in drive if q['turn']==i and q['age']<=30];first=int(a[0]['tick'])
   def when(pred):return next((int(q['age']*50) for q in a if pred(q)),None)
   def sample(q):return fx[int(q['tick'])]
   release=when(lambda q:q['hb']==0)
   regained=when(lambda q:q['age']*50>release and q['grip']>=.99)
   row=dict(version=version,case=car,turn=i,speed=a[0]['speed'],peak=max(abs(q['slip']) for q in a),above10_ms=sum(50 for q in a if abs(q['slip'])>10),release_ms=release,recover_ms=regained-release if regained else None,first_mark_ms=when(lambda q:sample(q)['marks']>fx[first]['marks']),first_smoke_ms=when(lambda q:sample(q)['puffs']>fx[first]['puffs']),sound90_ms=sum(50 for q in a if sample(q)['squeal']>.90),max_side=max(abs(q['side']) for q in drive),total_smoke=max(q['puffs'] for q in tyre),total_marks=max(q['marks'] for q in tyre),transfers=drive[-1]['transfer'])
   skids.append(row)
   if car=='ReelSkidKeys812':print('812',version,i,row['above10_ms'],row['recover_ms'],row['sound90_ms'],row['total_smoke'])
write('Skid183',skids)
(dist:=dst/'Drift183.json').write_bytes((json.dumps(dict(traces=traces,keys=keys,skids=skids),ensure_ascii=False,separators=(',',':'))+'\n').encode())
