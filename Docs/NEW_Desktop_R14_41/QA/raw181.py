from pathlib import Path
import csv,json,shutil,sys,hashlib,gzip
d=Path('../../VR_Art/R14_41_NEW')
q=d/'QA'/'Raw181'
q.mkdir(exist_ok=True)
def save(p):
 o=q/p
 o.parent.mkdir(exist_ok=True)
 if p.suffix=='.log':
  text=p.read_text('utf8',errors='replace')
  assert not ('Exception:' in text or 'Shader error' in text or 'FAIL ' in text)
  lines=[t for t in text.splitlines() if t.startswith(('R160 BENCH ','ROUND BENCH ','R164 RESULT ','R165 DATA ','R166 HIT ','R173 CLOCK ','R174 TIER ','R181 ','R179 surveys ','R161 EVENT ','R178 ROAD ','STAGE '))]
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
     save(Path('Perf181'+v+t+k+ext))
 print('12 offscreen races')
if 'meter' in sys.argv:
 for v in ['Old','New']:
  for tag in ['Meter','Bands','BandsSpin']:
   for ext in ['_gpu.csv','_clock.csv','.log']:
    save(Path('Screen181'+v+tag+'QHDNightNative'+ext))
 print('6 instrumented runs')
if 'inputs' in sys.argv:
 for k in ['R147Runner.cs','R147Check.cs','R162Probe.cs','R162Builder.cs','R162Timings.cs','Diagnostic181.txt','changes181.txt','collect181.py','photos181.py','raw181.py']:
  shutil.copyfile(k,q.parent/(k+'.txt' if k.endswith('.cs') else k))
 for k in ['right.csv','routeL.csv']:save(Path(k))
 from difflib import unified_diff
 patch=list(unified_diff(Path('CorrectedR10FleetOriginal.txt').read_text('utf-8-sig').splitlines(),Path('FleetBenchCorrected.txt').read_text('utf-8-sig').splitlines(),fromfile='R10Fleet.cs',tofile='Timed_R10Fleet.cs',lineterm=''))
 (q.parent/'RearTiming.txt').write_bytes(('\n'.join(patch)+'\n').encode())

 for cls in ['R172Optics','R171Wipers','R172Reflections']:
  changes=list(unified_diff(Path('Corrected'+cls+'Original.txt').read_text('utf-8-sig').splitlines(),Path('Corrected'+cls+'Meter.txt').read_text('utf-8-sig').splitlines(),fromfile=cls+'.cs',tofile='Timed_'+cls+'.cs',lineterm=''))
  (q.parent/(cls+'Timing.txt')).write_bytes(('\n'.join(changes)+'\n').encode())
if 'cross' in sys.argv:
 for p in sorted(Path('.').glob('Screen181Cross*Native.log')):
  save(p);save(p.with_name(p.stem+'_clock.csv'))
 print('saved',len(list(q.glob('Screen181Cross*Native.txt'))),'interleaved runs')
