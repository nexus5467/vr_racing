from pathlib import Path
import csv,sys,hashlib,gzip,shutil
d=Path('../../VR_Art/R14_43_NEW');q=d/'QA'/'Raw183'
q.mkdir(exist_ok=True)
def save(p,dst=None):
 o=q/(dst or p.name)
 if p.suffix=='.log':
  text=p.read_text('utf8',errors='replace')
  assert not any(k in text for k in ['Exception:','Shader error','FAIL ','BLOCK ']),p
  assert 'ROUND BENCH done=True' in text,p
  lines=[t for t in text.splitlines() if t.startswith(('R172 ACTIVE ','R160 BENCH ','ROUND BENCH ','R164 RESULT ','R165 DATA ','R166 HIT ','R173 CLOCK ','R174 TIER ','R181 ','R179 surveys ','R161 EVENT ','R178 ROAD ','STAGE ','KEYS ','R183 ','R168 SKID','R169 TYRE','R169 FX','R166 ENDTAKE','R167 CAR'))]
  o.with_suffix('.txt').write_bytes(('\n'.join(lines)+'\n').encode())
 else:
  a=p.read_bytes();o=o.with_suffix('.csv.gz');o.write_bytes(gzip.compress(a,mtime=0,compresslevel=3))
  assert gzip.decompress(o.read_bytes())==a
def group(stem,suffixes):
 for p in sorted(Path('.').glob(stem+'.log')):
  save(p)
  for suffix in suffixes:save(p.with_name(p.stem+suffix+'.csv'))
if 'city' in sys.argv:group('PerfCity183P[0-9]*',['','_detail'])
if 'gpu' in sys.argv:group('Screen183Visual*Native',['_clock','_weather'])
if 'drift' in sys.argv:
 for k in ['Keys183BaseOld_*','Keys183New_*','Keys183Final_*']:group(k,[''])
 for v,base in [('42',Path('../../../R14_42/VRwork/R14')),('43',Path('.'))]:
  for name in ['ReelSkidKeys812','SkidKeysNight812','SkidKeysCoast812','SkidKeysFlick812','SkidKeysFlickPG86','SkidKeysFlickGMS','SkidKeysPG86','SkidKeysS34','SkidKeysGMS']:
   if v=='42' and name=='SkidKeysFlickPG86':name='Reel'+name
   stem='Perf1'+('82' if v=='42' else '83')+name
   for ext in ['.log','_heat.csv','_slide.csv']:
    p=base/(stem+ext);save(p)
for k in ('right.csv','routeL.csv'):save(Path(k))
print(len(list(q.iterdir())))
