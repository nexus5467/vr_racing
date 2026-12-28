from pathlib import Path
import csv,json,shutil,sys,hashlib,gzip
d=Path('../../VR_Art/R14_42_NEW')
q=d/'QA'/'Raw182'
q.mkdir(exist_ok=True)
def save(p):
 o=q/p
 o.parent.mkdir(exist_ok=True)
 if p.suffix=='.log':
  text=p.read_text('utf8',errors='replace')
  assert not ('Exception:' in text or 'Shader error' in text or 'FAIL ' in text)
  lines=[t for t in text.splitlines() if t.startswith(('R172 ACTIVE ','R160 BENCH ','ROUND BENCH ','R164 RESULT ','R165 DATA ','R166 HIT ','R173 CLOCK ','R174 TIER ','R181 ','R179 surveys ','R161 EVENT ','R178 ROAD ','STAGE '))]
  assert len(lines)>3
  o.with_suffix('.txt').write_bytes(('\n'.join(lines)+'\n').encode())
 else:
  a=p.read_bytes()
  o=o.with_suffix('.csv.gz');o.write_bytes(gzip.compress(a,mtime=0,compresslevel=3))
  assert gzip.decompress(o.read_bytes())==a
if 'runs' in sys.argv:
 for v in ['Old','New']:
  for k in ['Night','Dry','Wild']:
   for t in ['','Retry']:
    for ext in ['.csv','_detail.csv','.log']:
     save(Path('Perf182'+v+t+k+ext))
 print('12 offscreen races')
if 'cross' in sys.argv:
 for p in sorted(Path('.').glob('Screen182Visual*Native.log')):
  save(p);save(p.with_name(p.stem+'_clock.csv'))
 print('saved',len(list(q.glob('Screen182Visual*Native.txt'))),'interleaved runs')
