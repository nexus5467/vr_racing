from pathlib import Path
import re, json, csv, sys, shutil, hashlib, gzip
d=Path('../../VR_Art/R14_31_NEW')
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
 if save:out(rep/(name+'.txt'),'\n'.join(x for x in t.splitlines() if x.startswith(('R171 ','R170 ','R148 ignition','R148 ready','R169 ','R168 ','R167 ROAD','R167 TOW','R167 DAMAGE','R166 HIT','R165 ','R164 ','R163 PILOTS','R162 TRIP','R161 TRIP','R161 CROSS','R161 EVENT bridge.','R161 EVENT ocean.','R160 BENCH ','ROUND ','STAGE ','XRTEST ','R166 ENDTAKE','R166 ROLL'))))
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
  n=f'Seat171_{i}';t=log(n,False)
  for label in ['XRTEST DONE errors=0','four cars switch once True','six cars after reselect True','weather chord once 4 True','rain night lit True','wiper rig True','door shut True','paint revision reflected True']:assert label in t,(n,label)
  for key in ['Ready','Rain','Night','Open']:copyPhoto(n+'/'+key,n+'_'+key)
 print('3 simulated entries');sys.exit()
if 'films' in sys.argv:
 data=[]
 for key,n,car in [["Driver","Reel171NightSkidStreetPOV",""],["Wipers","Reel171NightSkidPOVPower","-r167car 9"],["Chase","Reel171NightSkidLowStreet",""],["Brake","Reel171NightDownpourFloodPOVCalmFour",""]]:
  t=log(n);a=weather(n)
  assert 'R166 ENDTAKE 360' in t
  tick={int(x['tick']):x for x in a}
  movie=Path(n+'_take')
  timeline=list(csv.reader((movie/'edit.csv').read_text().splitlines()))
  assert len(timeline)==360
  out(q/(key+'_telemetry.csv'),Path(n+'_weather.csv').read_text())
  out(q/(key+'_frames.csv'),(movie/'edit.csv').read_text())
  frameset=[]
  for frame,samples,step,hb,turn,gas in timeline:
   x=tick[int(step)]
   frameset.append([float(x[k]) for k in ['kph','lamps','cars','hydro','pulse','abs','skims','brake','water','phase','rev','drive','lip','refract','live','drain','dc0','dc1','dc2','dc3','night','pool']])
  data.append(frameset)
  for num in (16,101,265):copyPhoto(str(movie/('F%04d'%num)),key+str(num))
  print(key, len(frameset), [max(x[i] for x in frameset) for i in (0,1,2,3,4,9,10,11,12,13,14)])
 out(rep/'Sync.json',json.dumps(data,separators=(',',':')))
 print('1440 movie samples');sys.exit()
if 'glass' in sys.argv:
 rows=[]
 for i in range(12):
  n='Pane171FinalNight%02d'%i;t=log(n);a=weather(n)
  assert set(int(x['wiper']) for x in a)=={0,1,2,3,4}
  def peak(k):return max(float(x[k]) for x in a)
  assert peak('water')>.99 and peak('night')==1 and peak('lamps')>0
  assert all(x['phase']=='0.000' for x in a if 220<=int(x['tick'])<=254)
  assert peak('draws')<=3 and peak('halos')<=1 and peak('tris')>0
  assert peak('drive')>0 and peak('lip')>0 and peak('refract')==1,n
  v=part(t,'R170 DATA')
  assert int(v['slot'])==i
  rows.append([i,names[i],int(peak('blades')),int(peak('tris')),int(peak('rev')),int(peak('refract')),int(peak('lamps')),int(peak('cars')),peak('drive'),peak('lip'),int(peak('abs'))])
  copyPhoto(n+'_View132','Cabin%02d'%i)
  copyPhoto(n+'_View246','Film%02d'%i)
  if i:copyPhoto(n+'_Window','Window%02d'%i)
  (q/(n+'.csv.gz')).write_bytes(gzip.compress(Path(n+'_weather.csv').read_bytes(),mtime=0))
 table('Fleet','id name blades tris reversals opaque lights cars motor lip abs',rows)
 for k,n in [('Eco','Pane171EcoNight'),('Day','Pane171DayHeavy'),('Dry','Pane171DryS34')]:
  log(n)
  a=weather(n)
  if k=='Eco':assert peak('refract')==0 and peak('lamps')<=6
  if k=='Dry':assert peak('lamps')==peak('water')==0 and max(int(x['rev']) for x in a if x['wiper']=='0')==0 and peak('rev')>0
  if k=='Day':assert peak('lamps')==0 and peak('rev')>0
  copyPhoto(n+'_View132',k+'Wind')
  (q/(n+'.csv.gz')).write_bytes(gzip.compress(Path(n+'_weather.csv').read_bytes(),mtime=0))
 for src,dst in [('StreetCam171DayHeavy','Day'),('StreetCam171NitroNight','Night')]:
  log(src)
  for k in ['Low96','Low151','Nose179','Low222','Low292','Low375']:copyPhoto(src+'_'+k,dst+k)
 copyPhoto('Pane171FinalNight00_View347','Driver812')
 print('12 cabins with refraction, 5 wiper modes, eco fallback, dry and wet, night');sys.exit()
if 'races' in sys.argv:
 rows=[]
 for n in ["Tour171NightFourEasyCalmPark","Tour171NightSixParkRight","Tour171NightProWildParkLeft","Tour171NightPark","Tour171CycleWildRejoinRearPark","Tour171WildRearPark","Tour171WildCounterOuterSidePark","Tour171NightWildChainRearPark","Tour171LightPark","Tour171HeavyWildPark"]:
  t=log(n);a=part(t,'R164 RESULT');z=part(t,'R165 DATA');h=part(t,'R166 HIT');night=part(t,'R170 DATA')
  assert a['valid']==a['finished']==a['park']==a['hud']==a['locked']==a['isolated']=='True' and a['splits']=='7' and a['stageMask']=='127' and a['practice']=='False'
  assert z['field']==z['end'] and z['red']=='3' and z['green']=='1' and z['finish']=='1' and z['parked']=='True'
  assert h['slides']==h['recoveries']
  if 'Night' in n:
   checks=weather(n)
   assert night['mode']=='4' and max(float(q['night']) for q in checks)==1 and max(float(q['night']) for q in checks if q['stage']!='0' and int(q['m'])>100)==0
   assert any(0<float(q['night'])<1 for q in checks if q['stage']=='0')
  rows.append([n,int(z['field']),int(a['level']),int(h['mode']),int(night['mode']),int(a['P']),float(a['elapsed']),int(z['end']),*[int(h[q]) for q in ['sides','rears','rubs','carhits','slides','recoveries']]])
 table('Race','case field level contact weather rank seconds finished sides rears rubs aiHits slides recovered',rows)
 print('finished, impacts, slides, recovered:',[sum(x[k] for x in rows) for k in range(7,14)])
 sys.exit()
for n in ['Board171Verify','Board171Fast']:
 t=log(n)
 assert 'resources=6' in t and 'scenes=3' in t
 assert t.count('R170 STREAM scene=')==2 and t.count('R161 EVENT ocean.request')==1
 if n.endswith('Verify'):
  assert 'warm=True' in t and t.count('ignition=True')==2 and int(part(t,'R170 ENTER')['read'])>0 and t.index('scene=Ocean_Tunnel_Track')<t.index('R148 ready')
 else:assert 'quick=True' in t and 'drive=False' in t
print('boarding verified')
