# Run with Python 3.10+ from the checkout or extracted review folder.
from pathlib import Path
import csv, hashlib, re, json, statistics, math
d=Path(__file__).resolve().parents[1]
r=d/'Reports'
def rows(name):
 return list(csv.DictReader((r/(name+'.csv')).read_text('utf-8-sig').splitlines()))
def text(tag):
 return (r/(tag+'.txt')).read_text('utf8')
def chk(s):return not re.search(r'Exception:|Shader error|error CS[0-9]|^FAIL |^BLOCK |JOURNEY check=False',s,re.M)
manifest=d/'SHA256SUMS.txt'
if manifest.exists():
 for item in manifest.read_text('utf8').splitlines():
  expected,path=item.split('  ',1)
  f=(d/path).resolve()
  assert f.is_relative_to(d) and hashlib.sha256(f.read_bytes()).hexdigest()==expected,path
p=rows('Practice196')
assert set(int(i['leg']) for i in p)==set(range(7)) and len(p)==8
for m in p:
 assert abs(float(m['start_m'])-float(m['startActual_m']))<2
 assert 0<=float(m['endActual_m'])-float(m['end_m'])<=10
 t=text(m['case'])
 assert all(k in t for k in ['legacy city opponents inactive','no full race finish or parking','continuous drive, no jumps or resets','practice map','JOURNEY complete=True'])
 assert t.count('unchanged record mode ')==(6 if m['leg']=='0' else 3)
 if int(m['leg'])>=5:assert 'check=True local map on split' in t
j=rows('Journey196')
for i in j:
 t=text(i['case'])
 assert chk(t) and 'JOURNEY complete=True' in t
 assert int(i['failed'])==0 and t.count('JOURNEY check=True ')==int(i['checks'])
 if i['mode']:
  assert 'seven finish locked' in t and 'returned to menu' in t
  assert float(i['km'])>=17 and float(i['peak_kmh'])>80
  assert (int(i['badge_mask'])>0)==(i['mode']!='3')
  if i['mode']=='2':assert int(i['drift'])>0 and 'banked drift' in t
assert sorted(i['mode'] for i in j if i['mode'])==list('0123')
assert 'display rollback' in text('Options196D') and 'settings reloaded' in text('Options196D')
assert 'backup=True' in text('RestoreBackup196D')
assert 'disk restart settings + task' in text('LoadOptions196D')
assert 'paused channel restored' in text('Shell196AutoD')
ai=rows('Race')
assert len(ai)==11 and {x['field'] for x in ai}=={'4','6','8'}
for x in ai:
 assert x['field']==x['finished'] and x['slides']==x['recovered'] and 'ROUND BENCH done=True' in text(x['case'])
 assert int(x['entries'])>0
assert all('ROUND BENCH done=True' in text(n) for n in ('Board194Fast','Board194Verify','Contact194RearWildChasePark'))
for id in [0,9,11]:
 t=text('Seat195_'+str(id))
 assert 'XRTEST DONE errors=0' in t
 for key in ('pointer route hit','pointer miss','XR display guard','XR track selection','XR task selection'):
  assert 'XRTEST 196 '+key+' True' in t
s,b,a=json.loads((r/'Projection.json').read_text('utf8'))
assert abs(s['progress'][0]-100*(22094.41-18090)/(22594-18090))<.001 and s['progress'][1]==100
for i,chart in enumerate([b,a]):
 station,x,y=chart['dots'][(s['peak']-14676)//2]
 assert station==15492 and abs(math.dist(x,y)-s['separation'][i])<.001
assert (d/'Projection.js').read_text('utf8').strip()=='const projection='+(r/'Projection.json').read_text('utf8').strip()+';'
ms=[float(i['ms']) for i in rows('City196')]
assert len(ms)==900 and all(0<x<3000 for x in ms)
for name in ('Build196','Bench196_MainD','Bench196_MainE','Launch196','VerifyExtract196'):
 t=text(name)
 assert chk(t)
 if 'Launch' in name or 'Extract' in name:assert 'R147 showroom ready exhibits=12' in t and 'R195 menu ready mode=' in t
 else:assert 'Build Finished, Result: Success.' in t
print('Journey',len(j),'checks',sum(int(i['checks']) for i in j),'stages',len(p),'races',len(ai),'places',sum(int(x['finished']) for x in ai))
print('Desktop sample n',len(ms),'avg ms',round(statistics.mean(ms),3),'p95 ms',round(sorted(ms)[854],3),'above 33.33',sum(v>33.33 for v in ms))
print('Projection ratio',s['ratio'],'seats 3 OK')
