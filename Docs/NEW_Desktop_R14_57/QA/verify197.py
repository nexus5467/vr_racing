from pathlib import Path
import csv, hashlib, json, math, statistics, re
d=Path(__file__).resolve().parents[1]
r=d/'Reports'
def text(tag):return (r/(tag+'.txt')).read_text('utf8')
def rows(tag):return list(csv.DictReader((r/(tag+'.csv')).read_text('utf-8-sig').splitlines()))
def valid(s):return not re.search(r'Exception:|Shader error|error CS[0-9]|^FAIL |^BLOCK |JOURNEY check=False',s,re.M)
m=d/'SHA256SUMS.txt'
if m.is_file():
 for line in m.read_text('utf8').splitlines():
  expected,path=line.split('  ',1)
  f=(d/path).resolve()
  assert f.is_relative_to(d) and hashlib.sha256(f.read_bytes()).hexdigest()==expected,path
checks=rows('Journey197')
assert len(checks)==9
for j in checks:
 name=j['case'];s=text(name)
 assert valid(s) and int(j['failed'])==0 and 'JOURNEY complete=True' in s,name
 assert s.count('JOURNEY check=True ')==int(j['checks']),name
t=text('Wheel197C')
for v in ['generic joystick ignored','paddle held single step','garage cancel and return','conflict swapped','binding saved and reloaded','G923 pedals handbrake boost','menu hold does not start drift','handbrake works on fresh press','unplug cancels capture','wheel releases keyboard remap']:
 assert 'JOURNEY check=True '+v in t,v
assert 'wheel-only showroom loop' in text('WheelTour197C')
assert 'wheel teleports to mountains' in text('WheelTour197C')
for name in ('Full197TrialWetB','Full197RaceB'):
 assert 'formal warp locked' in text(name)
warps=rows('Transfer197')
assert set(int(m['actual']) for m in warps if m['ready']=='True')==set(range(7))
assert any(m['ready']=='False' and m['actual']==m['from'] for m in warps)
assert all(m['actual']==m['target'] and m['grounded']=='True' for m in warps if m['ready']=='True')
t=text('Warp197B')
assert t.count('contacts=4')==7 and 'retry unlocked' in t and 'no warp mileage or rewards' in t
trajectories=rows('Trajectories197')
assert len(trajectories)==3 and set((j['car'],j['weather']) for j in trajectories)=={('0','0'),('9','1')}
for rec in trajectories:
 assert int(rec['bytes'])==32+36*int(rec['samples']) and len(rec['sha256'])==64
s=(d/'Splits.js').read_text('utf8').strip()
assert s.startswith('const splits197=') and s.endswith(';')
pairs=json.loads(s.split('=',1)[1][:-1])
assert [x['saved'] for x in pairs]==[False,True]
for pair in pairs:
 t=text(pair['test'])
 lines=[x for x in rows('Splits197') if x['case']==pair['test']]
 assert len(lines)==8 and (pair['delta']<0)==pair['saved']
 assert 'mask=127 mismatch=0' in t and 'no ghost colliders' in t and 'pause freezes recording' in t
 assert t.count('check=True split minimum')==7 and 'fastest retained on disk' in t
 if pair['saved']:assert 'backup=True' in t and 'damaged active file recovered from backup' in t
 for key in ('first','second'):
  data=pair[key];assert len(data)==8 and abs(sum(data[:7])-data[7])<.002
 for x,a,b in zip(lines,pair['first'],pair['second']):
  assert abs(a-float(x['first_s']))<.000002 and abs(b-float(x['second_s']))<.000002
  assert abs(b-a-float(x['delta_s']))<.000002 and abs(min(a,b)-float(x['best_s']))<.000002
 assert abs(pair['delta']-float(lines[7]['delta_s']))<.001
 best=float(next(y['seconds'] for y in trajectories if y['case']==pair['test']))
 assert abs(best-float(lines[7]['best_s']))<.001
for i in (0,9,11):
 s=text('Seat195_'+str(i))
 assert s.count('XRTEST 197 ')==5 and 'XRTEST DONE errors=0' in s and '197 stereo records True' in s
ai=rows('Race')
assert len(ai)==11 and {x['field'] for x in ai}=={'4','6','8'}
for x in ai:
 assert x['field']==x['finished'] and x['slides']==x['recovered'] and 'ROUND BENCH done=True' in text(x['case'])
 assert int(x['entries'])>0
assert all('ROUND BENCH done=True' in text(n) for n in ('Board194Fast','Board194Verify','Contact194RearWildChasePark'))
ms=[float(x['ms']) for x in rows('City197')]
assert len(ms)==900 and all(0<x<3000 for x in ms)
for name in ('Build197','Bench197_MainB','Bench197_MainC','Launch197','VerifyExtract197'):
 t=text(name)
 assert valid(t)
 if 'Launch' in name or 'Extract' in name:assert 'R147 showroom ready exhibits=12' in t and 'R195 menu ready mode=' in t
 else:assert 'Build Finished, Result: Success.' in t
print('verified checks',sum(int(i['checks']) for i in checks),'races',len(ai),'places',sum(int(x['finished']) for x in ai))
print('ghost deltas', [p['delta'] for p in pairs], 'warp destinations 7, recovery after blocked route OK')
print('desktop frames',len(ms),'fps',round(1000/statistics.mean(ms),2),'p95',round(sorted(ms)[854],3),'above 33.33ms',sum(v>33.33 for v in ms))
