"""VR Racing steering probes, including the peak during the first lock reversal."""
from pathlib import Path
from statistics import quantiles
import argparse
import csv
import re

source = Path(__file__).resolve().parent

def collect(folder, pattern, rev):
    cases = {}
    for path in sorted(folder.glob(pattern)):
        log = path.with_suffix('.log')
        if not log.is_file() or 'ROUND BENCH done=True' not in log.read_text(encoding='utf8', errors='replace'):
            continue
        with path.open(encoding='utf-8-sig',newline='') as fp:
            records = [r for r in csv.DictReader(fp) if int(r['age'])>=0]
        if len(records)<95:
            raise ValueError(f"Truncated {path}")
        name = re.sub(r"Fast\d+","Fast", path.stem.split('_',1)[1])
        if name in cases:
            raise ValueError(f"Use a more specific --pattern to avoid duplicate {name}")
        # Fixed step is 120 Hz even where per-render records were written at 90 Hz.
        stamp = [round(float(r['fixed'])*120) for r in records]
        yaw = [float(r['actualYaw']) for r in records]
        request = [float(r['req']) for r in records]
        sign = next(q for q in request if abs(q)>.5)
        rev_start = next((j for j,v in enumerate(request) if v*sign<0),None)
        zero = next((j for j,u in enumerate(yaw) if rev_start is not None and j>=rev_start and u*sign<=0),None)
        accel = {i:abs(yaw[i]-yaw[i-1])*120/(stamp[i]-stamp[i-1])
                 for i in range(1,len(yaw)) if stamp[i]>stamp[i-1]}
        # Counter acceleration covers the full interval through release. For a
        # two-sided flick, opposite yaw includes the deliberate second turn.
        last=records[-1]
        row=dict(rev=rev,test=name,file=path.name,samples=len(records),
                 startKmh=records[0]['speed'],
                 peakYaw_deg_s=round(max(map(abs,yaw)),3),
                 peakAccel_deg_s2=round(max(accel.values()),2),
                 p95Accel_deg_s2=round(quantiles(accel.values(),n=20)[-1],2),
                 counterPeak_deg_s2=round(max(a for i,a in accel.items() if i>=rev_start),2) if rev_start else '',
                 counterToZero_ms=round((stamp[zero]-stamp[rev_start])*1000/120,2) if zero else '',
                 oppositeYaw_deg_s=round(max(0,max(-v*sign for v in yaw[rev_start:])),3) if rev_start else '',
                 maxSlip_deg=round(max(abs(float(r['angle'])) for r in records),3),
                 endKmh=last['speed'],impacts=last['impact'],entries=last['entry'],catches=last['catch'],transfers=last['trans'])
        cases[name]=(row,records)
    if not cases:
        raise ValueError(f'No completed cases for {folder}/{pattern}')
    return cases

def main():
    ap=argparse.ArgumentParser(description=__doc__)
    ap.add_argument('--base',type=Path,default=Path('./R14_47_QA'))
    ap.add_argument('--new',type=Path)
    ap.add_argument('--pattern',default='Keys188Final*.csv')
    args=ap.parse_args()
    base=collect(args.base,'Keys187Final*.csv','R14.47')
    rows=[r for r,data in base.values()]
    if args.new:
        tests=collect(args.new,args.pattern,'R14.48')
        for name,(r,data) in tests.items():
            if name in base:
                prior,old=base[name]
                def fields(recs,columns):
                    return [tuple(x[k] for k in columns.split()) for x in recs]
                assert fields(data,'age req held gas')==fields(old,'age req held gas'),name
                assert prior['startKmh']==r['startKmh'],name
                if "Keys" in name:
                    assert fields(data,'age speed steer angle grip actualYaw heading roll')==fields(old,'age speed steer angle grip actualYaw heading roll'),name
                    print(name,'desktop equal',len(data))
                print(name,'peak',prior['peakAccel_deg_s2'],'->',r['peakAccel_deg_s2'],'counter',prior['counterPeak_deg_s2'],'->',r['counterPeak_deg_s2'],'lag ms',prior['counterToZero_ms'],'->',r['counterToZero_ms'],'opposite',prior['oppositeYaw_deg_s'],'->',r['oppositeYaw_deg_s'],'aim',r['entries'],r['catches'],r['transfers'],r['impacts'])
            else:
                print(name,'new test, no prior equivalent')
            rows.append(r)
    out=source/('Counter188.csv' if args.new else 'Baseline187.csv')
    with out.open('w',encoding='utf-8',newline='') as fp:
        writer=csv.DictWriter(fp,fieldnames=list(rows[0]))
        writer.writeheader()
        writer.writerows(rows)
    print(len(rows),'rows',out)
if __name__=='__main__':
    main()
