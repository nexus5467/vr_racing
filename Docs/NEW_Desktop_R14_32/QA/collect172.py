from pathlib import Path
import re, json, csv, sys, shutil, hashlib, gzip
d=Path('../../VR_Art/R14_32_NEW')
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
 if save:out(rep/(name+'.txt'),'\n'.join(x for x in t.splitlines() if x.startswith(('R172 ','R171 ','R170 ','R148 ignition','R148 ready','R169 ','R168 ','R167 ROAD','R167 TOW','R167 DAMAGE','R166 HIT','R165 ','R164 ','R163 PILOTS','R162 TRIP','R161 TRIP','R161 CROSS','R161 EVENT bridge.','R161 EVENT ocean.','R160 BENCH ','ROUND ','STAGE ','XRTEST ','R166 ENDTAKE','R166 ROLL'))))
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
  n=f'Seat172_{i}';t=log(n,False)
  for label in ['XRTEST DONE errors=0','desktop ultra True','native initial True','quality restored True','night windows ready True','four cars switch once True','six cars after reselect True','weather chord once 4 True','rain night lit True','wiper rig True','door shut True','paint revision reflected True']:assert label in t,(n,label)
  for key in ['Ready','Rain','Night','Open']:copyPhoto(n+'/'+key,n+'_'+key)
 print('3 simulated entries');sys.exit()
def png(src,dst):
 p=Path(src+'.png')
 assert p.is_file() and p.stat().st_size>500,p
 shutil.copyfile(p,frames/(dst+'.png'))
if 'screens' in sys.argv:
 import numpy as np
 from PIL import Image
 views=[64,118,132,175,240,320,416,498]
 for k in ['Native','DQuality','DBalance','DSpeed']:
  name='Panel172CheckNight'+k
  t=log(name)
  if k!='Native':assert 'R172 NGX valid=True' in t and 'R172 DLSS fallback' not in t
  for f in views:png(name+'_Frame'+str(f),k+str(f))
  assert int(part(t,'R172 SUMMARY')['captures'])>0
 n='Panel172CheckNightNative'
 for j in [132,175,240,320]:
  for kind in ['Road','Mirror']:
   png(n+'_'+kind+str(j),kind+str(j))
 for n in ['StreetCam172ArcDay','StreetCam172ArcNightShopPhoto']:
  log(n)
  for j in ['Coat78','Lamp150','Tail150','Coat358','Lamp302','Nose179','Low375']:
   copyPhoto(n+'_'+j,('Day' if 'Day' in n else 'Wet')+j)
  if 'NightShop' in n:
   for j in (0,2):copyPhoto(n+'_Aisle'+str(j),'Shop'+str(j))
 log('StreetCam172FinalBlindNight')
 rows=[]
 for j in (96,123,151,179,222,292,375):
  name='StreetCam172FinalBlindNight_'
  def load(k):return np.asarray(Image.open(name+k+str(j)+'.png'),dtype='i2')
  err=abs(load('On')-load('Off')).max(axis=2)
  if j in (96,151,179,375):
   for key in ('On','Off','Fleet'):png(name+key+str(j),key+str(j))
  rows.append([j,int((err>4).sum()),int((err>15).sum()),err.max(),int((err[:385]>4).sum())])
 table('ReflectionDelta','tick above4 above15 max skyAbove4',rows)
 assert min(r[1] for r in rows[:4])>10000
 rows=[]
 for i,n in enumerate(['Panel172NightEco','Panel172NightBalanced','Panel172NightHigh','Panel172CheckNightNative','Panel172Clear']):
  t=log(n);x=part(t,'R172 SUMMARY')
  a=list(csv.DictReader(Path(n+'_view.csv').open()))
  rec=[int(x[k]) for k in ('tier','bodies','rear','heads','tail'+'s','roadFrames','mirrors','sources','captures','upper','shops','trim','ridge')]
  assert rec[0]==min(3,i) and rec[-4:]==[486,216,14040,10752],n
  if i<4:assert rec[1]>0 and rec[1]<=[2,4,4,7][i] and rec[2]>0
  else:assert rec[1]==0
  assert (rec[8]>0)==(i>=3)
  rows.append([n,*rec,max(int(v['roadWidth']) for v in a)])
  (q/(n+'.csv.gz')).write_bytes(gzip.compress(Path(n+'_view.csv').read_bytes(),mtime=0))
  if i<3:png(n+'_Frame175','Tier'+str(i))
 table('Tiers','case tier bodies rear heads tails wetFrames mirrorFrames lightSources captures upper shops trim ridge width',rows)
 print('4 quality tiers, dry suppression, 32 matched frames, 7 reflection trials');sys.exit()
if 'films' in sys.argv:
 data=[]
 for key,n,car in [["Cockpit","Reel172NightSkidStreetPOVDQuality",""],["Chase","Reel172NightSkidLowStreet",""],["Day","Reel172SkidLowStreet",""]]:
  t=log(n)
  if 'DQuality' in n:assert 'R172 NGX valid=True mode=1' in t
  tick={int(x['tick']):x for x in weather(n)}
  movie=Path(n+'_take')
  timeline=list(csv.reader((movie/'edit.csv').read_text().splitlines()))
  assert len(timeline)==360 and 'R166 ENDTAKE 360' in t
  frameset=[]
  for frame,samples,step,hb,turn,gas in timeline:
   x=tick[int(step)]
   frameset.append([float(x[k]) for k in ['kph','cars','lamps','live','drain','wet','phase','sweeps','time']])
  data.append(frameset)
  out(q/(key+'_frames.csv'),(movie/'edit.csv').read_text())
 out(rep/'Sync.json',json.dumps(data,separators=(',',':')))
 print('1080 movie samples');sys.exit()
if 'races' in sys.argv:
 rows=[]
 for n in ["Tour172NightFourEasyCalmPark","Tour172NightSixParkRight","Tour172NightProWildParkLeft","Tour172NightPark","Tour172CycleWildRejoinRearPark","Tour172WildRearPark","Tour172WildCounterOuterSidePark","Tour172NightWildChainRearPark","Tour172LightPark","Tour172HeavyWildPark"]:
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
for n in ['Board172Verify','Board172Fast']:
 t=log(n)
 assert 'resources=6' in t and 'scenes=3' in t
 assert t.count('R170 STREAM scene=')==2 and t.count('R161 EVENT ocean.request')==1
 if n.endswith('Verify'):
  assert 'warm=True' in t and t.count('ignition=True')==2 and int(part(t,'R170 ENTER')['read'])>0 and t.index('scene=Ocean_Tunnel_Track')<t.index('R148 ready')
 else:assert 'quick=True' in t and 'drive=False' in t
print('boarding verified')
