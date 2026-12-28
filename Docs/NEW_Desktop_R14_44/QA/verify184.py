"""Read-only replication from archived CSV, Python 3.10+. No engine required."""
from pathlib import Path
import gzip,csv,statistics as st,itertools,io
from itertools import groupby
raw=Path(__file__).resolve().parent/'Raw184'
rep=raw.parent.parent/'Reports'
def load_rows(p):
 return list(csv.DictReader(gzip.decompress(p.read_bytes()).decode('utf-8-sig').splitlines()))
def verify(name,data):
 expected=[r for r in csv.reader((rep/name).read_text('utf-8-sig').splitlines())][1:]
 actual=sorted([str(v) for v in r] for r in data)
 assert sorted(expected)==actual,name
 print(name,len(data),'rows match')
data=[]
for f in sorted(raw.glob('Keys184*.csv.gz')):
 r=[x for x in load_rows(f) if float(x['age'])>=0]
 deg=[float(x['actualYaw']) for x in r]
 slip=[abs(float(x['angle'])) for x in r]
 t=[float(x['fixed']) for x in r]
 a=[abs((v-u)/round((s-z)*120)*120) for u,v,z,s in zip(deg,deg[1:],t,t[1:]) if s-z>.004]
 rec=[Path(f.stem).stem,len(r),round(max(map(abs,deg)),2),round(max(a),2),round(st.quantiles(a,n=20)[-1],2),max(slip),round(float(r[-1]['speed']),2),r[-1]['impact'],r[-1]['entry']]
 data.append(rec)
verify('Driver184.csv',data)
data=[]
for f in sorted(raw.glob('*184*_view.csv.gz')):
 label=Path(f.stem).stem[:-5]
 r=[{k:float(v) for k,v in x.items()} for x in load_rows(f) if x['stage']=='1']
 if not r:continue
 def ratio(k):return round(100*sum(x[k]>0 for x in r)/len(r),1)
 def blank(k):return round(.2*max([len(list(g)) for b,g in groupby(r,lambda x:x[k]==0) if b] or [0]),1)
 rec=[label,len(r),ratio('active'),ratio('near'),ratio('front'),blank('near'),blank('front'),round(st.median(x['closest'] for x in r),1),round(r[-1]['delta'],1),next((round(x['m']) for x in r if x['front']),'-')]
 data.append(rec)
verify('Mountain184.csv',data)
def stages(path):
 data=load_rows(path)
 path=Path(path.stem)
 names=['市区','盘山','石林','山口','大桥','海底','终章']
 n=3 if "Four" in path.name else 5 if "Six" in path.name else 7
 for segment in range(1,6):
  rows=[x for x in data if int(x['segment'])==segment]
  if not rows:continue
  def gaps(x):return [float(x[f's{i}'])-float(x['p']) for i in range(n) if int(x['visible'])&(1<<i)]
  g=[gaps(x) for x in rows]
  near=[any(abs(y)<=80 for y in r) for r in g]
  front=[any(0<y<=80 for y in r) for r in g]
  yield [path.stem[:-6],names[segment],len(g),*(round(sum(a)*100/len(g),1) for a in [[bool(r) for r in g],near,front]),round(max([len(list(x)) for tf,x in itertools.groupby(near) if not tf] or [0])*.2,1)]
verify('Route184.csv',[row for p in raw.glob('Tour*_track.csv.gz') for row in stages(p)])
data=[]
for p in raw.glob('Tour184*Park*.csv.gz'):
 if '_' in p.name:continue
 t=[float(x['wall_ms']) for x in load_rows(p)]
 data.append([Path(p.stem).stem,len(t),f'{st.median(t):.3f}',f'{st.quantiles(t,n=100)[98]:.3f}'])
verify('TestLoop184.csv',data)
