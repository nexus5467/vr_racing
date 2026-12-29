from pathlib import Path
import math, csv, io, gzip, struct, sys, itertools, statistics
qa=Path(__file__).resolve().parent
root=qa.parent
raw=qa/'Raw190'
rep=root/'Reports'
def table(name,header,data):
 rows=[header.split()]+[[str(v) for v in r] for r in data]
 if '--emit' in sys.argv:
  with (rep/name).open('w',encoding='utf8',newline='') as f:csv.writer(f,lineterminator='\n').writerows(rows)
 else:
  saved=list(csv.reader((rep/name).read_text(encoding='utf-8-sig').splitlines()))
  assert rows==saved, name
 print(name,len(rows)-1)
def read(f):return list(csv.DictReader(gzip.decompress(f.read_bytes()).decode('utf-8-sig').splitlines()))
def longest(vals):
 return round(.2*max([len(list(g)) for k,g in itertools.groupby(vals) if not k] or [0]),1)
def pct(flags):
 return round(100*sum(flags)/len(flags),1) if flags else ''
def trackpos(q,i):return tuple(float(q[k+i]) for k in 'xyz')
source=gzip.decompress((raw/'R164Line.bytes.gz').read_bytes())
file=io.BytesIO(source)
assert file.read(4)==b'R164'
left=[struct.unpack('<5f',file.read(20))[:3] for _ in range(11298)]
right=[struct.unpack('<3f',file.read(12)) for _ in range(851)]
def branch(s,pos):
 if not 14676<=s<16376:return 0
 j=round(s*.5)
 a=math.dist(pos,left[j]);b=math.dist(pos,right[j-7338])
 return 0 if abs(a-b)<12 else 1 if a<b else 2
def points(f):
 for q in read(f):
  if q['segment']!='5':continue
  s=float(q['p']); eye=trackpos(q,'')
  lane=branch(s,eye)
  nearest=99999;integral=99999;other=0;peer=99999
  for i in range(7):
   if not int(q['visible'])&(1<<i):continue
   at=float(q['s'+str(i)]);pos=trackpos(q,str(i))
   gap=math.dist(eye,pos); part=branch(at,pos); integral=min(integral,abs(s-at))
   if lane*part==2:
    if abs(s-at)<=80:other=max(other,gap)
   else:
    nearest=min(nearest,gap)
    if part==lane:peer=min(peer,gap)
  yield (round(s,1),round(nearest,2),round(integral,2),lane,round(other,2),round(peer,2))
tours=[]
for f in sorted(raw.glob('Tour*_track.csv.gz')):
 rows=list(points(f));assert len(rows)>500
 forletter=lambda lane:[r[5]<=80 for r in rows if r[3]==lane]
 flags=[r[1]<=80 for r in rows]; station=[r[2]<=80 for r in rows]
 tours.append([f.name.split('_track')[0],len(rows),pct(station),pct(flags),longest(station),longest(flags),pct(forletter(1)),pct(forletter(2)),round(max(r[4] for r in rows),1)])
table('Ocean190.csv','run samples station80_pct world80_pct emptyStation_s emptyWorld_s left80_pct right80_pct otherBranch_m',tours)
controls=[]
for f in sorted(raw.glob('Tour190*_observe.csv.gz')):
 q=read(f)
 peak=lambda k:round(max(abs(float(row[k])) for row in q),6)
 low=lambda k:round(min(float(row[k]) for row in q),4)
 high=lambda k:round(max(float(row[k]) for row in q),4)
 n=f.name.split('_observe')[0]
 steer=sum(float(r['level'])>0 for r in q)
 assert q[0]['protected'] in ('True','False')
 controls.append([n,len(q),q[-1]['protected'],peak('cabinX'),peak('cabinZ'),peak('rack'),max(peak('shearL'),peak('shearR')),int(peak('calls')),low('bearing'),high('bearing'),peak('level'),steer])
table('Motion190.csv','run samples protection inertiaSide_m inertiaLong_m rack_deg frontShear_m calls minBearing maxBearing maxVolume activeSoundSamples',controls)
loops=[]
for f in sorted(raw.glob('Tour190*Park*.csv.gz')):
 if '_' in f.name: continue
 values=[float(r['wall_ms']) for r in read(f)]
 loops.append([f.name[:-7],len(values),f'{statistics.median(values):.3f}',f'{statistics.quantiles(values,n=100)[98]:.3f}'])
table('TestLoop190.csv','run samples median_ms p99_ms',loops)
