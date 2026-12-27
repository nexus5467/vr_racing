from pathlib import Path
import re, json, csv, sys, shutil, hashlib, gzip
d=Path('../../VR_Art/R14_28_NEW')
frames=d/'Frames';rep=d/'Reports';q=d/'QA'
names=['812 GTS','V8 Fastback','Electric GT','Hypercar','Pocket Rocket','Rally Hatch','Targa','Track Day','Widebody','PG86','S34','GMS 4×4']
runs=["SixPark","FourPark","WildCounterOuterSidePark","WildSidePark","WildRearPark","WildChainRearPark","WildRejoinRearPark","WildChainOuterSidePark","EasyPark","Park","ProPark","WildPark","CalmPark","SoftPark","AltParkLeft","WildParkRight","WildOuterSidePark","WakePark"]
def out(file,s):
 file.write_bytes(('\n'.join(line.rstrip() for line in s.splitlines()).rstrip()+'\n').encode())
def table(tag,header,data):
 with (rep/(tag+'.csv')).open('w',encoding='utf8',newline='') as f:
  w=csv.writer(f,lineterminator='\n');w.writerow(header.split());w.writerows(data)
def log(name,done=True,save=True):
 t=Path(name+'.log').read_text('utf8',errors='replace')
 assert not re.search(r'Shader error|Exception:|^FAIL |^BLOCK ',t,re.M),name
 if done:assert 'ROUND BENCH done=True' in t,name
 if save:out(rep/(name+'.txt'),'\n'.join(x for x in t.splitlines() if x.startswith(('R168 ','R167 ROAD','R167 TOW','R167 DAMAGE','R166 HIT','R165 ','R164 ','R163 PILOTS','R162 TRIP','R161 TRIP','R161 CROSS','R161 EVENT bridge.','R161 EVENT ocean.','R160 BENCH ','ROUND ','STAGE ','XRTEST ','R166 ENDTAKE','R166 ROLL'))))
 return t
def part(t,p):
 return dict(s.split('=',1) for s in next(l for l in t.splitlines() if l.startswith(p)).split() if '=' in s)
def sample(name,k):
 t=log(name,True,False)
 assert f'R167 CAR {k} expected={k} ' in t,name
 r=part(t,'R168 SKID ')
 a=list(csv.DictReader(open(name+'_slide.csv')))
 e=[v for v in a if v['turn']=='1' and 0<=int(v['age'])<=32]
 assert int(r['turns'])==3 and len(e)==33 and int(r['m'])>=325
 return [round(abs(float(e[9]['slip'])),3),float(r['peak']),float(r['edge']),int(a[-1]['entry']),int(a[-1]['catch']),int(a[-1]['transfer'])],[[float(v[x]) for x in ['slip','speed','pedal','steer','grip']] for v in e]
def copyPhoto(src,dst):
 f=Path(src+'.jpg')
 assert f.stat().st_size>12000 and f.read_bytes()[:2]==b'\xff\xd8',src
 shutil.copyfile(f,frames/(dst+'.jpg'))
def race(name):
 t=log(name)
 a=part(t,'R164 RESULT ');z=part(t,'R165 DATA ');h=part(t,'R166 HIT ');v=part(t,'R168 CLOSE ')
 size=int(z['field'])
 assert all(a[i]=='True' for i in ['valid','finished','park','hud','locked','isolated']) and a['splits']=='7' and a['stageMask']=='127',name
 assert int(z['end'])==size and int(z['bays'])==size-1 and int(a['gates'])==2*(size-1) and a['crossings']=='2'
 assert z['duration']=='3.000' and float(z['creep'])<=.01 and z['red']=='3' and z['green']==z['finish']=='1'
 assert z['parked']=='True' and 'stable=0.000000' in t and h['slides']==h['recoveries'],name
 assert len([l for l in t.splitlines() if l.startswith('R165 TABLE')])==size
 if z['safe']=='True':assert int(z['pushes'])==0
 return [name,size,a['slot'],a['level'],h['mode'],a['P'],a['elapsed'],v['parallel'],v['seconds'],v['repeats'],v['blocked'],v['yields'],v['swept']]+[h[k] for k in 'sides rears rubs carhits slides recoveries pushes peak'.split()]
if 'frames' in sys.argv:
 for k in range(12):
  for phase,base in [('old','Old168'),('new','Run168')]:
   if base=='Run168' and k in [0,5,10]:base='Last168'
   stem=base+'FacetsCar%02d'%k
   t=log(stem,True,False)
   for key,suf in [('front','StandFront'),('flank','RunFlank'),('arch','StandArch'),('screen','StandScreen')]:
    copyPhoto(stem+'_'+suf,f'{phase}{k}_{key}')
   copyPhoto(base+f'GlazingCar{k:02d}_View76',f'{phase}{k}_cab')
 print('120 A/B images')
 sys.exit()
if 'seats' in sys.argv:
 for k in [0,5,10]:
  n=f'Seat168_{k}'
  s=log(n,False)
  for l in ['XRTEST DONE errors=0','four cars switch once True','six cars after reselect True','paint revision reflected True','door shut True']:
   assert l in s,(n,l)
  for label in ['Ready','Wild','StereoGrid','Open']:
   shutil.copyfile(Path(n)/(label+'.jpg'),rep/(n+'_'+label+'.jpg'))
 print('3 poses')
 sys.exit()
if 'skid' in sys.argv:
 data=[];tr=[];surface=[]
 for i,name in enumerate(names):
  c={'name':name,'slot':i}
  for p,m in [('Old','Power'),('Old','Coast'),('Run','Power'),('Run','Coast'),('Run','Keys'),('Run','Flick')]:
   n=f'{"Last" if p=="Run" else p}168Skid{m}Car{i:02d}'
   a,b=sample(n,i)
   c[p+m]=dict(summary=a,trace=b)
   tr.append([i,name,p,m,*a])
  t=log(f'Run168FacetsCar{i:02d}',True,False)
  if i:
   a=part(t,f'R168 SURFACE slot={i} ')
   assert int(a['verifiedOrAdjusted'])>=1,(i,a)
   surface.append([i,name,a['panels'],a['verifiedOrAdjusted'],a['clones']])
  data.append(c)
 table('Drift','slot model version mode absSlipAtRelease peakSlip maxOffset entries catches transfers',tr)
 table('Surface','slot model panels matched clones',surface)
 out(rep/'Cars.json',json.dumps(data,ensure_ascii=False,separators=(',',':')))
 print('72 skid trials, 11 surface bindings')
 sys.exit()
races=[race("Ship168"+n) for n in runs]; fleet=[race(('Last' if i==11 else '')+f'Full168Car{i:02d}Park') for i in range(12)]
for i,r in enumerate(fleet):assert int(r[2])==i and r[1]==8
header='case field slot level contact rank seconds parallel overlapSeconds repeat suppressed yields swept sides rears scrapes aiHits slides recovered impulses peakImpulse'
table('Race',header,races);table('Fleet',header,fleet)
for k in ['LastReel168SkidPower','Reel168SkidKeysPOV','Reel168SkidFlick']:
 assert 'R166 ENDTAKE 360' in log(k)
print(len(races),'races',sum(i[1]-1 for i in races),'rivals',len(fleet),'fleet')
