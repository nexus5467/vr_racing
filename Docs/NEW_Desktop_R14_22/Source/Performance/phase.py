"""Summarize the standalone timing probe, independent of official timing runs.
No options reads the packaged numeric file. To package an additional capture,
pass the main CSV and the matching _detail.csv with --pair.
"""
from pathlib import Path
import argparse, csv, gzip, io, statistics, math
root=Path(__file__).resolve().parent
p=argparse.ArgumentParser(description=__doc__)
p.add_argument('--pair',type=Path,nargs=2)
p.add_argument('--name',default='Probe162')
args=p.parse_args()
file=root/(args.name+'.csv.gz')
if args.pair:
    with args.pair[0].open(encoding='utf-8-sig') as f:
        samples=[(int(r['tick']),int(r['stage']),int(r['frame'])) for r in csv.DictReader(f)]
    with args.pair[1].open(encoding='utf-8-sig') as f:
        raw=csv.DictReader(f)
        keys=[k for k in raw.fieldnames if k!='frame']
        assert all(k.isidentifier() for k in keys)
        timing={int(r['frame']):[float(r[k]) for k in keys] for r in raw}
    clean=io.StringIO()
    w=csv.writer(clean,lineterminator='\n')
    w.writerow(['tick','stage','frame']+keys)
    for tick,s,frame in samples:
        if tick<120:continue
        assert frame in timing
        values=timing[frame]
        assert all(math.isfinite(v) and v>=0 for v in values)
        w.writerow([tick,s,frame]+values)
    file.write_bytes(gzip.compress(clean.getvalue().encode('ascii'),mtime=0))
with gzip.open(file,'rt',encoding='ascii',newline='') as f:
    raw=csv.DictReader(f)
    keys=raw.fieldnames[3:]
    rows=list(raw)
with (root/(args.name+'_Stages.csv')).open('w',encoding='utf-8',newline='') as out:
    w=csv.writer(out,lineterminator='\n')
    w.writerow(['stage','frames','phase','mean_ms','median_ms','max_ms'])
    for i,label in enumerate(['City','Spiral','Stone','Exit','Bridge','Ocean','Finale']):
        section=[r for r in rows if int(r['stage'])==i]
        assert section
        for key in keys:
            t=[float(r[key]) for r in section]
            w.writerow([label,len(t),key]+[round(v,5) for v in (statistics.mean(t),statistics.median(t),max(t))])
print('OK',args.name,len(rows),'samples',len(keys),'phases')
