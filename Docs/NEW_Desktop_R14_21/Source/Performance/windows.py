"""Compare F9-independent, complete route playback captures with Python 3.
Usage: python windows.py <run1.csv> <run2.csv.gz> [...] [--out output_folder]
Each input is a full, numeric probe file. A .log alongside it, if present,
must show a completed run. Log contents are never copied to the output.
"""
import argparse, csv, gzip, math
from pathlib import Path

ranges=[
    ('City',0,0,None),
    ('CityGate',0,1190,None),
    ('SpiralLanding',1,0,140),
    ('Exit',3,0,None),
    ('Bridge',4,0,None),
    ('BridgeLoad',4,0,800),
    ('BridgeLater',4,800,None),
    ('Ocean',5,0,None),
]
def value(s,q):
    p=q*(len(s)-1)
    i=int(p)
    return s[i]+(s[min(i+1,len(s)-1)]-s[i])*(p-i)
def read(path):
    stem=path.name.split('.csv')[0]
    log=path.with_name(stem+'.log')
    if log.is_file() and 'ROUND BENCH done=True' not in log.read_text(encoding='utf-8',errors='replace'):
        raise ValueError(stem+' missing finish marker')
    opener=gzip.open if path.suffix=='.gz' else open
    with opener(path,'rt',encoding='utf-8-sig',newline='') as f:
        rows=list(csv.DictReader(f))
    if not rows or int(rows[-1]['stage'])!=6 or int(rows[-1]['metres'])<4430:
        raise ValueError(stem+' incomplete route')
    for i,row in enumerate(rows):
        for key in ('tick','stage','metres','gc0','mirror_frames'):
            row[key]=int(row[key])
        for key in ('kmh','wall_ms'):
            row[key]=float(row[key])
        if row['tick']!=i or row['wall_ms']<=0 or not math.isfinite(row['wall_ms']):
            raise ValueError((stem,i))
    return stem,rows
def calculate(path):
    name,rows=read(path)
    for area,stage,start,end in ranges:
        window=[r for r in rows[120:] if r['stage']==stage and r['metres']>=start and (end is None or r['metres']<end)]
        if not window:raise ValueError(name+' missing '+area)
        times=sorted(r['wall_ms'] for r in window)
        peak=max(window,key=lambda r:r['wall_ms'])
        t=peak['tick'];prev=rows[t-1]
        yield [name,area,len(window),round(value(times,.5),4),round(value(times,.95),4),
               round(value(times,.99),4),sum(x>11 for x in times),sum(x>16 for x in times),
               round(times[-1],4),t,peak['metres'],prev['kmh'],peak['kmh'],
               peak['mirror_frames']-prev['mirror_frames'],peak['gc0']-prev['gc0']]
if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument('captures',type=Path,nargs='+')
    p.add_argument('--out',type=Path,default=Path(__file__).resolve().parent)
    opts=p.parse_args()
    result=[row for path in opts.captures for row in calculate(path)]
    opts.out.mkdir(parents=True,exist_ok=True)
    with (opts.out/'HitchWindows.csv').open('w',encoding='utf8',newline='') as output:
        writer=csv.writer(output,lineterminator='\n')
        writer.writerow(('run window frames median_ms p95_ms p99_ms over11 over16 max_ms peak_tick peak_m '
                         'prev_kmh peak_kmh mirrors_delta gc0_delta').split())
        writer.writerows(result)
    print(len(result),'complete run/windows')
