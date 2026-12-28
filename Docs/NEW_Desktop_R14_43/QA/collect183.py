from pathlib import Path
import re, json, csv, sys, shutil, hashlib, gzip
d=Path('../../VR_Art/R14_43_NEW')
frames=d/'Frames';rep=d/'Reports';q=d/'QA'
names=['812 GTS','V8 Fastback','Electric GT','Hypercar','Pocket Rocket','Rally Hatch','Targa','Track Day','Widebody','PG86','S34','GMS 4×4']

def out(file,s):
 file.write_bytes(('\n'.join(line.rstrip() for line in s.splitlines()).rstrip()+'\n').encode())
def table(tag,header,data):
 with (rep/(tag+'.csv')).open('w',encoding='utf8',newline='') as f:
  w=csv.writer(f,lineterminator='\n');w.writerow(header.split());w.writerows(data)
def log(name,done=True,save=True):
 t=Path(name+'.log').read_text('utf8',errors='replace')
 assert not re.search(r'Shader error|Exception:|^FAIL |^BLOCK ',t,re.M),name
 if done:assert 'ROUND BENCH done=True' in t,name
 if save:out(rep/(name+'.txt'),'\n'.join(x for x in t.splitlines() if x.startswith(('R183 ','R181 ','R179 ','R161 EVENT ridge.','R161 EVENT finale.','R178 ','R177 ','R176 ','R175 ','R174 ','R171 ','R170 ','R148 ignition','R148 ready','R169 ','R168 ','R167 ROAD','R167 TOW','R167 DAMAGE','R166 HIT','R165 ','R164 ','R163 PILOTS','R162 TRIP','R161 TRIP','R161 CROSS','R161 EVENT bridge.','R161 EVENT ocean.','R160 BENCH ','ROUND ','STAGE ','XRTEST ','R166 ENDTAKE','R166 ROLL'))))
 return t
def part(t,p):
 return dict(s.split('=',1) for s in next(l for l in t.splitlines() if l.startswith(p)).split() if '=' in s)
def copyPhoto(src,dst):
 f=Path(src+'.jpg')
 assert f.stat().st_size>12000 and f.read_bytes()[:2]==b'\xff\xd8',src
 shutil.copyfile(f,frames/(dst+'.jpg'))
def weather(name):return list(csv.DictReader(Path(name+'_weather.csv').read_text('utf8').splitlines()))
if 'seats' in sys.argv:
 for i in [0,9,11]:
  n=f'Seat183_{i}';t=log(n,False)
  for label in ['XRTEST DONE errors=0','VR survey disabled True','desktop ultra True','native initial True','quality restored True','night windows ready True','four cars switch once True','six cars after reselect True','weather chord once 4 True','rain night lit True','wiper rig True','door shut True','paint revision reflected True']:assert label in t,(n,label)
  for key in ['Ready','Rain','Night','Open']:copyPhoto(n+'/'+key,n+'_'+key)
 print('3 simulated entries');sys.exit()
def png(src,dst):
 p=Path(src+'.png')
 assert p.is_file() and p.stat().st_size>500,p
 shutil.copyfile(p,frames/(dst+'.png'))
if 'races' in sys.argv:
 rows=[]
 for n in ["Tour183NightFourEasyCalmPark","Tour183NightSixParkRight","Tour183NightProWildParkLeft","Tour183WildRearPark","Tour183HeavyWildPark"]:
  t=log(n);a=part(t,'R164 RESULT');z=part(t,'R165 DATA');h=part(t,'R166 HIT');night=part(t,'R170 DATA')
  assert a['valid']==a['finished']==a['park']==a['hud']==a['locked']==a['isolated']=='True' and a['splits']=='7' and a['stageMask']=='127' and a['practice']=='False'
  assert z['field']==z['end'] and z['red']=='3' and z['green']=='1' and z['finish']=='1' and z['parked']=='True'
  assert h['slides']==h['recoveries']
  if 'Night' in n:
   checks=weather(n)
   assert night['mode']=='4' and max(float(q['night']) for q in checks)==1 and max(float(q['night']) for q in checks if q['stage']!='0' and int(q['m'])>100)==0
   assert any(0<float(q['night'])<1 for q in checks if q['stage']=='0')
  ai=part(t,'R183 AI')
  assert int(ai['entries'])>0 and int(ai['exits'])<=int(ai['entries']) and int(ai['stages'])&~7==0
  rows.append([n,int(z['field']),int(a['level']),int(h['mode']),int(night['mode']),int(a['P']),float(a['elapsed']),int(z['end']),*[int(h[q]) for q in ['sides','rears','rubs','carhits','slides','recoveries']],*[ai[k] for k in ['entries','exits','drivers','stages','peak','puffs']]])
 table('Race','case field level contact weather rank seconds finished sides rears rubs aiHits slides recovered entries exits drivers stages peak puffs',rows)
 print('finished, impacts, slides, recovered:',[sum(x[k] for x in rows) for k in range(7,14)])
 sys.exit()
for n in ['Board183Verify','Board183Fast']:
 t=log(n)
 assert 'resources=6' in t and 'scenes=3' in t
 assert t.count('R170 STREAM scene=')==2 and t.count('R161 EVENT ocean.request')==1
 if n.endswith('Verify'):
  assert 'warm=True' in t and t.count('ignition=True')==2 and int(part(t,'R170 ENTER')['read'])>0 and t.index('scene=Ocean_Tunnel_Track')<t.index('R148 ready')
 else:assert 'quick=True' in t and 'drive=False' in t
print('boarding verified')
