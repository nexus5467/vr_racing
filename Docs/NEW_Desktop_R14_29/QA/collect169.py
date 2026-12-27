from pathlib import Path
import re, json, csv, sys, shutil, hashlib, gzip
d=Path('../../VR_Art/R14_29_NEW')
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
 if save:out(rep/(name+'.txt'),'\n'.join(x for x in t.splitlines() if x.startswith(('R169 ','R168 ','R167 ROAD','R167 TOW','R167 DAMAGE','R166 HIT','R165 ','R164 ','R163 PILOTS','R162 TRIP','R161 TRIP','R161 CROSS','R161 EVENT bridge.','R161 EVENT ocean.','R160 BENCH ','ROUND ','STAGE ','XRTEST ','R166 ENDTAKE','R166 ROLL'))))
 return t
def part(t,p):
 return dict(s.split('=',1) for s in next(l for l in t.splitlines() if l.startswith(p)).split() if '=' in s)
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
def thermal(n):
 t=log(n,True,False);r=part(t,'R169 TYRE ');e=part(t,'R169 FX ')
 assert int(e['draw'])<=2 and int(e['voices'])<=2 and not int(e['broken']),n
 return [r[k] for k in 'maxT maxD grip fade stops'.split()]+[e[k] for k in 'marks smoke sound draw voices air broken'.split()]
def track(n):
 with Path(n+'_heat.csv').open() as h:r=list(csv.DictReader(h))
 assert len(r)%4==0 and [v['id'] for v in r[:4]]==list("0123")
 return [r[i:i+4] for i in range(0,len(r),4)]
def export(name,records):out(rep/(name+'.json'),json.dumps(records,ensure_ascii=False,separators=(',',':'),allow_nan=False))
col=' maxT maxD grip fade stops marks smoke squeal draws voices air airborneMarks'
if 'lab' in sys.argv:
 trial=[];old=[]
 for i,name in enumerate(names):
  for mode in ('Flick','Keys','Coast','Power'):
   n=f'Run169Skid{mode}Car{i:02d}'
   t=log(n,True,False);a=part(t,'R168 SKID ')
   assert int(a['slot'])==i and int(a['m'])>=325 and a['turns']=='3',n
   sample=a['measures'].split(',')
   trial.append([i,name,mode,a['edge'],a['peak'],sample[0],sample[1],sample[4],*thermal(n)])
   if i in (9,11) and mode in ('Flick','Keys'):
    base=f'Old169Skid{mode}Car{i:02d}'
    for source in [base,n]:
     t=log(source);data=list(csv.DictReader(open(source+'_slide.csv')))
     a=part(t,'R168 SKID ')
     offsets=[max(abs(float(v['side'])) for v in data if v['turn']==turn) for turn in '123']
     old.append([source,i,mode,*offsets,a['edge'],a['peak'],a['measures'].split(',')[-1]])
     (q/(source+'_slide.csv.gz')).write_bytes(gzip.compress(Path(source+'_slide.csv').read_bytes(),mtime=0))
 table('Skid','slot model mode offset peakSlip entries catches transfers'+col,trial)
 table('Margins','run slot mode bend1 bend2 bend3 worst peakSlip transfer',old)
 for k in ('StandNose','StandShoulder','StandSill','StandArch','StandFront','RunFlank','RunScreen'):
  for i in ('Old','Run'):
   copyPhoto(i+'169FacetsCar00_'+k, i+k)
 brake=[]; plot=[]
 for i in (0,9,11):
  n=f'Heat169BrakeCar{i:02d}'
  t=log(n);data=track(n);row=thermal(n);assert row[4]=='7'
  samples=[];start=int(data[0][0]['tick'])
  for group in data:
   v=group[0]
   samples.append([round((int(v['tick'])-start)*.05,2),round(float(v['kmh']),1),*[round(float(x['disc']),2) for x in group],*[round(float(x['tyre']),2) for x in group],round(max(float(x['brake']) for x in group),3)])
  brake.append([i,names[i],len(data),*row]);plot.append(dict(name=names[i],samples=samples))
 table('Brake','slot name samples'+col,brake);export('Brake',plot)
 print('48 drift runs, 3 brake cycles of 7 hard stops, 14 photos')
 sys.exit()
if 'films' in sys.argv:
 clips=[]
 for ix,n in enumerate(['FinalReel169SkidPower','FinalReel169SkidFlick','FinalReel169SkidFlickPOV']):
  t=log(n);assert 'R166 ENDTAKE 360' in t
  samples=[];raw={int(group[0]['tick']):group for group in track(n)}
  with open(n+'_take/edit.csv') as f:
   for l in csv.reader(f):
    tick=int(l[2]);g=raw[tick];p=g[0]
    samples.append([round(float(p['kmh']),1),int(l[3]),int(p['marks']),int(p['puffs']),round(float(p['squeal']),3),round(float(p['scrub']),3),*[round(float(y[k]),2) for y in g for k in ['tyre','disc','slip']]])
  assert len(samples)==360
  clips.append(samples)
  copyPhoto(n+'_take/F0065','movie'+str(ix))
  (q/(n+'_heat.csv.gz')).write_bytes(gzip.compress(Path(n+'_heat.csv').read_bytes(),mtime=0))
  shutil.copyfile(n+'_take/edit.csv',q/(n+'_edit.csv'))
 export('Sync',clips);print('1080 synchronised frames');sys.exit()
if 'seats' in sys.argv:
 for k in [0,9,11]:
  n=f'Seat169_{k}';t=log(n,False)
  for l in ['XRTEST DONE errors=0','four cars switch once True','six cars after reselect True','door shut True','paint revision reflected True']:assert l in t,(n,l)
  for label in ['Ready','Wild','StereoGrid','Open']:shutil.copyfile(Path(n)/(label+'.jpg'),rep/(n+'_'+label+'.jpg'))
 print('3 showroom runs');sys.exit()
races=[race('Ship169'+n) for n in runs]
fleet=[]
for i in range(12):
 n=f'Full169Car{i:02d}Park';v=race(n);assert int(v[2])==i;fleet.append([*v,*thermal(n)])
header='case field slot level contact rank seconds parallel overlapSeconds repeat suppressed yields swept sides rears scrapes aiHits slides recovered impulses peakImpulse'
table('Race',header,races);table('Fleet',header+col,fleet)
for i in (3,4,5):copyPhoto('SightLine169Park_Road'+str(i),'Road'+str(i))
print(len(races),'races',sum(i[1]-1 for i in races),'opponents',len(fleet),'fleet')
