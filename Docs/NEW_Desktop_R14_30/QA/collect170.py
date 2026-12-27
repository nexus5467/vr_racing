from pathlib import Path
import re, json, csv, sys, shutil, hashlib, gzip
d=Path('../../VR_Art/R14_30_NEW')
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
 if save:out(rep/(name+'.txt'),'\n'.join(x for x in t.splitlines() if x.startswith(('R170 ','R148 ignition','R148 ready','R169 ','R168 ','R167 ROAD','R167 TOW','R167 DAMAGE','R166 HIT','R165 ','R164 ','R163 PILOTS','R162 TRIP','R161 TRIP','R161 CROSS','R161 EVENT bridge.','R161 EVENT ocean.','R160 BENCH ','ROUND ','STAGE ','XRTEST ','R166 ENDTAKE','R166 ROLL'))))
 return t
def part(t,p):
 return dict(s.split('=',1) for s in next(l for l in t.splitlines() if l.startswith(p)).split() if '=' in s)
def copyPhoto(src,dst):
 f=Path(src+'.jpg')
 assert f.stat().st_size>12000 and f.read_bytes()[:2]==b'\xff\xd8',src
 shutil.copyfile(f,frames/(dst+'.jpg'))
if 'seats' in sys.argv:
 for i in [0,9,11]:
  n=f'Seat170_{i}';t=log(n,False)
  for label in ['XRTEST DONE errors=0','four cars switch once True','six cars after reselect True','weather chord once 0 True','glass and film True','bridge and ocean loaded before launch True','door shut True','paint revision reflected True']:assert label in t,(n,label)
  for key in ['Ready','Rain','StereoGrid','Open']:copyPhoto(n+'/'+key,n+'_'+key)
 print('3 simulated entries');sys.exit()
def weather(name):return list(csv.DictReader(Path(name+'_weather.csv').read_text('utf8').splitlines()))
if 'films' in sys.argv:
 data=[]
 for key,n in [('Rain','Reel170HeavySkidStreetPOV'),('Light','Reel170LightSkidPOVPower'),('Wake','Reel170HeavySkidLowPower')]:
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
   j=int(step)
   while j not in tick:j-=1
   assert int(step)-j<=7
   x=tick[j]
   frameset.append([float(x[k]) for k in ['kph','rain','wet','pool','lat','long','drain','water','phase','sweeps','live','hiss']])
  data.append(frameset)
  for num in (36,119,241):
   copyPhoto(str(movie/('F%04d'%num)),key+str(num))
 out(rep/'Sync.json',json.dumps(data,separators=(',',':')))
 print('1080 movie samples');sys.exit()
if 'glass' in sys.argv:
 rows=[]
 for i in range(12):
  n='Pane170Heavy%02d'%i;t=log(n);a=weather(n)
  assert set(int(x['wiper']) for x in a)=={0,1,2,3,4}
  assert max(float(x['water']) for x in a)>.99
  assert all(x['phase']=='0.000' for x in a if 220<=int(x['tick'])<=254)
  assert max(int(x['draws']) for x in a)<=3
  v=part(t,'R170 DATA')
  assert int(v['slot'])==i
  rows.append([i,names[i],v['wipes'],v['sprays'],v['ai'],v['checks'],v['long'],v['drainage']])
  copyPhoto(n+'_View132','Cabin%02d'%i)
  if i:copyPhoto(n+'_Window','Window%02d'%i)
  (q/(n+'.csv.gz')).write_bytes(gzip.compress(Path(n+'_weather.csv').read_bytes(),mtime=0))
 table('Fleet','id name sweeps spray tail ai minLong drain',rows)
 for k in ['Dry','Light','Heavy']:
  n='Pane170'+k+'09'
  log(n)
  for z in ['View121','View172','View246','Window']:copyPhoto(n+'_'+z,k+z)
 print('all cabins and wiper modes');sys.exit()
for n in ['Board170Verify','Board170Fast']:
 t=log(n)
 assert 'resources=4' in t and 'scenes=3' in t
 assert t.count('R170 STREAM scene=')==2
 assert t.count('R161 EVENT ocean.request')==1
 if n.endswith('Verify'):
  assert 'warm=True' in t and t.count('ignition=True')==2 and int(part(t,'R170 ENTER')['read'])>0 and t.index('scene=Ocean_Tunnel_Track')<t.index('R148 ready')
 else:assert 'quick=True' in t and 'drive=False' in t
a=weather('Race170EightCycleProWildParkLeft')
series=[[float(x[k]) for k in ('time','rain','wet','lat','drain','water','sweeps','checks')] for x in a if 0<float(x['time'])<=164 and int(x['tick'])%8==0]
assert max(x[1] for x in series)>.99 and series[-1][1]==0
out(rep/'Cycle.json',json.dumps(series,separators=(',',':')))
print('preload and cycle timeline ready')
