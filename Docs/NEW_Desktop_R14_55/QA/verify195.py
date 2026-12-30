from pathlib import Path
import csv,hashlib,sys,re
d=Path(__file__).resolve().parents[1]
r=d/"Reports"
def read(p):return p.read_text("utf-8-sig")
def table(name):return list(csv.DictReader(read(r/name).splitlines()))
journey=table("Journey195.csv")
assert len(journey)==8 and all(int(q["failures"])==0 for q in journey)
modes={int(q['mode']) for q in journey if q['mode']}
assert modes=={0,1,2,3}
for q in journey:
 t=read(r/(q['case']+'.txt'))
 assert "JOURNEY complete=True" in t and t.count("JOURNEY check=True ")==int(q["checks"])
 if q['mode']:
  assert "JOURNEY check=True seven finish locked" in t and "valid=True practiced=False" in t
  assert "JOURNEY check=True returned to menu" in t
  assert int(q['field'])==(8 if q['mode']=='0' else 1)
  if q['mode']=='2':assert int(q['points'])>0 and q['best']=='True'
  assert 580<float(q['seconds'])<720
for i in (0,9,11):
 t=read(r/f'Seat195_{i}.txt')
 assert 'XRTEST DONE errors=0' in t
 for label in ('stereo menu','independent head pose','back to VR browsing'):
  assert 'XRTEST 195 '+label+' True' in t
a=table("Race.csv")
assert len(a)==11 and {x['field'] for x in a}=={'4','6','8'}
assert all(int(x['finished'])==int(x['field']) and x['slides']==x['recovered'] for x in a)
assert 'R195 menu ready' in read(r/'Launch195.txt') and 'R195 menu ready' in read(r/'VerifyExtract195.txt')
assert 'result=Succeeded, scenes=4' in read(r/'Build195.txt')
assert len(list((d/'Frames').glob('Car??.jpg')))==12
for img in (d/'Frames').glob('*.jpg'):
 assert img.stat().st_size>5000 and img.read_bytes().startswith(b'\xff\xd8')
if (d/'SHA256SUMS.txt').exists():
 for line in read(d/'SHA256SUMS.txt').splitlines():
  h,n=line.split('  ',1)
  assert hashlib.sha256((d/n).read_bytes()).hexdigest()==h,n
print('Verified',len(modes),'modes,',sum(int(q['checks']) for q in journey),'journey checks,',len(a),'competitive races,',sum(int(x['finished']) for x in a),'finishers and three simulated cockpits')
