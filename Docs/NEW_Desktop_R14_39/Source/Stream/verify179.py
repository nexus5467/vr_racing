"""Regression-only historical checks, in memory. No R14.39 timings generated."""
from pathlib import Path
from unittest.mock import patch
from contextlib import redirect_stdout
import csv,io,re,sys
here=Path(__file__).resolve().parent
old=here.parents[2]/'R14_38'
qa=old/'VR_Art/R14_38_NEW/QA'
reports=qa.parent/'Reports'
source=old/'VRwork/R14'
outputs={}
class Capture(io.StringIO):
    def __init__(self,name):
        super().__init__()
        self.name=name
    def close(self):
        outputs[self.name]=self.getvalue()
        super().close()
def old_path(p):
    return Path(str(p).replace('Perf179','Perf178').replace('Raw179','Raw178'))
read=Path.open
def fake_open(p,mode='r',*a,**kw):
    if mode.startswith('w'):
        return Capture(p.name)
    assert mode.startswith('r')
    old=old_path(p)
    if old.suffix=='.log':
        doc=old.read_text('utf8',errors='replace') if old!=p else None
        if doc is not None:
            doc=doc.replace('Perf178','Perf179')
            if inject:
                doc=emulate(doc)
            return io.BytesIO(doc.encode()) if 'b' in mode else io.StringIO(doc)
    return read(old,mode,*a,**kw)
def emulate(doc):
    # Artificial times relative to the historical mark, purely to exercise
    # the decomposition. Keep every original interval separate.
    if 'Perf179Old' in doc:return doc
    hit=re.search(r'R161 EVENT ocean\.waveStart f=(\d+) real=([.\d]+)',doc)
    f,t=hit.groups()
    for name,offset in zip(('Gate','Root','Yield','Late','Draw'),(-.020,.040,.050,.060,.180)):
        doc+=f'\nR161 EVENT ocean.wave{name} f={f} real={float(t)+offset/1000:.6f} ms=0.012 count=1\n'
    return doc
def capture_bytes(p,b):
    outputs[p.name]=b.decode('utf8')
    return len(b)
def run(name,*args):
    global inject
    inject=name=='Wave'
    script=here/(name+'179.py')
    text=script.read_text(encoding='utf8')
    argv=[str(script),*map(str,args)]
    existing=Path.is_file
    exists=Path.exists
    glob=Path.glob
    with patch.object(sys,'argv',argv),patch.object(Path,'mkdir',lambda *a,**kw:None),patch.object(Path,'open',fake_open),patch.object(Path,'write_bytes',capture_bytes),patch.object(Path,'is_file',lambda p:existing(old_path(p))),patch.object(Path,'exists',lambda p:exists(old_path(p))),patch.object(Path,'glob',lambda p,pat:(Path(str(a).replace('Perf178','Perf179')) for a in glob(p,pat.replace('Perf179','Perf178')))),redirect_stdout(io.StringIO()):
        exec(compile(text,str(script),'exec'),{'__name__':'__main__','__file__':str(script)})
def check(folder):
    count=0
    for name,value in outputs.items():
        if not name.endswith('.csv'):continue
        prev=(folder/name.replace('179','178')).read_text(encoding='utf8').replace('Perf178','Perf179').replace('R14.38','R14.39').replace('R14.37','R14.38')
        assert value.splitlines()==prev.splitlines(),name
        count+=len(value.splitlines())-1
    print(f'{len(outputs)} files collected in memory, {count} CSV rows identical except labels.')
    outputs.clear()
run('frames','--inputs',source)
check(reports)
run('frames','--inputs',source,'--retry')
check(reports/'Retry')
run('roads','--qa',qa,'--out',here)
check(reports/'Road')
run('repeat','--qa',qa)
check(reports)
run('Wave',source)
got=list(csv.DictReader(io.StringIO(outputs['Wave179.csv'])))
expected=list(csv.DictReader((reports/'Wave178.csv').read_text(encoding='utf8').replace('Perf178','Perf179').splitlines()))
assert len(got)==len(expected)==12
for g,e in zip(got,expected):
    assert all(e[k]==g[k] for k in e)
    if 'Old' in g['case']:
        assert not g['reserved']
    else:
        assert [float(g[k]) for k in list(g)[16:]]==[1,.020,.040,.012,.010,.010,.120,.180]
print('12 historical wave bounds identical, 6 simulated event decompositions pass. No new benchmark data written.')
