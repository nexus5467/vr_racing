"""Check repeatability using a second launch of the same executable."""
from pathlib import Path
import numpy as np
import csv,io,gzip
import sys
cwd=Path(__file__).resolve().parent
live=cwd.name=='R14'
d=Path('../../VR_Art/R14_20_NEW') if live else cwd.parent
directory=d/'QA'/'PerformanceRaw'
dest=d/'Reports'/'Repeat.csv'
with dest.open('w',newline='') as o:
 w=csv.writer(o,lineterminator='\n')
 w.writerow(['version','run','frames','median_ms','p95_ms','p99_ms','top_ms','city_1212m_ms','exit_668m_ms','over_100ms','mirror_count','valid_gpu'])
 for ver,src in [('Previous','BeforeReal160'),('Previous','WarmOld160'),('New','BalancedReal160'),('New','WarmNew160')]:
    mode='Repeat' if src.startswith('Warm') else 'First'
    f=directory/(src+'.csv.gz')
    if live and mode=='Repeat':
        assert 'ROUND BENCH done=True' in Path(src+'.log').read_text(encoding='utf8',errors='ignore')
        rows=list(csv.reader(open(src+'.csv')))
        a=int(rows[1][10])
        pack=io.StringIO()
        out=csv.writer(pack,lineterminator='\n');out.writerow(rows[0])
        stamps=[int(r[10]) for r in rows[1:] if int(r[10])>0]
        for r in rows[1:]:
            if int(r[10])>0:r[10]=str(int(r[10])-stamps[0]+1)
            out.writerow(r)
        f.write_bytes(gzip.compress(pack.getvalue().encode(),mtime=0))
    x=np.loadtxt(f,delimiter=',',skiprows=1)
    mirrors=int(x[-1,12]-x[119,12])
    x=x[120:]
    ms=x[:,4]
    assert x[-1,2]>=4430 and x[-1,1]==6 and x[-1,12]>100 and np.count_nonzero(x[:,6])>len(x)*.6
    def area(stage,m):
        keep=(x[:,1]==stage)&(abs(x[:,2]-m)<=12)
        return np.max(ms[keep])
    w.writerow([ver,mode,len(ms),*[f'{v:.3f}' for v in [*np.percentile(ms,[50,95,99]),max(ms),area(0,1212),area(3,668)]],int((ms>100).sum()),mirrors,int((x[:,6]>0).sum())])
print(dest.read_text())
