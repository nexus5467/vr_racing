"""python -B Racecraft186.py R164Line.bytes Tour*_track.csv
Track rows must carry station, world position, and the actual active mask.
Run each release in a separate directory. No Unity or Python packages needed.
"""
from pathlib import Path
from math import dist
from statistics import median
import csv, glob, sys, struct, re

def branches(file):
    with Path(file).open('rb') as f:
        assert f.read(4)==b'R164'
        left=[struct.unpack('<5f',f.read(20))[:3] for _ in range(11298)]
        right=[struct.unpack('<3f',f.read(12)) for _ in range(851)]
    def fork(s,p):
        if not 14676<=s<16376:return 0
        j=round(s*.5)
        cost1=dist(p,left[j]);cost2=dist(p,right[j-7338])
        if abs(cost1-cost2)<12:return 0
        return 1 if cost1<cost2 else 2
    return fork

def stable(rows,i):
    # Longest continuous stretch near this rival with <2 m of gap variation.
    # Require actual visibility + world distance, exclude loading and finish.
    best=0; window=[]
    for r in rows:
        t=float(r['seconds']);p=float(r['p']);q=str(i)
        if not (2000<p<17000 and int(r['visible'])&(1<<i)) or \
           sum((float(r[c])-float(r[c+q]))**2 for c in 'xyz')>80**2:
            window.clear();continue
        if window and t>window[-1][0]+.45:window.clear()
        gap=float(r['s'+q])-p
        while window and (max(x[1] for x in window)>=gap+2 or min(x[1] for x in window)<=gap-2):
            window.pop(0)
        window.append((t,gap));best=max(best,t-window[0][0])
    return round(best,2)

def counters(file):
    log=Path(str(file).replace('_track.csv','.log'))
    if not log.exists():return ['']*8
    data=log.read_text(errors='replace',encoding='utf-8')
    assert 'ROUND BENCH done=True' in data
    vals=re.findall(r'\bchallenges=(\d+) passes=(\d+) defense=(\d+) chase=(\d+)',data)
    summary=re.findall(r'\bpowered=(\d+) aborted=(\d+) gains=(\d+) chaseGain=([\d.]+)',data)
    return (list(map(int,vals[-1])) if vals else ['']*4)+(list(summary[-1]) if summary else ['']*4)

def check(file,fork):
    with open(file,encoding='utf-8-sig') as fp:
        rows=list(csv.DictReader(fp))
    n=int(rows[0]['visible']).bit_length()
    assert n in (3,5,7)
    pos=lambda r,k:tuple(float(r[axis+k]) for axis in 'xyz')
    sea=[x for x in rows if int(x['segment'])==5]
    assert len(sea)>=50
    seconds=[float(x['seconds']) for x in sea]
    dt=median([b-a for a,b in zip(seconds,seconds[1:])])
    assert 0<dt<1
    measures=[]
    for r in sea:
        s=float(r['p']); eye=pos(r,'')
        active=int(r['visible']); lane=fork(s,eye)
        local=[];station=[];left=[];right=[];split=[]
        for i in range(n):
            world=pos(r,str(i)); at=float(r['s'+str(i)])
            true_gap=dist(eye,world);delta=abs(s-at)
            if active&(1<<i):
                laneAI=fork(at,world)
                if delta<=80:station.append(delta)
                if delta<=80 and lane*laneAI==2:split.append(true_gap)
                if true_gap<=80 and lane*laneAI!=2:local.append(true_gap)
                if true_gap<=80 and lane==laneAI==1:left.append(true_gap)
                if true_gap<=80 and lane==laneAI==2:right.append(true_gap)
        measures.append((lane,bool(local),bool(station),max(split,default=0),bool(left),bool(right)))
    gap=0;maximum=0
    for index,item in enumerate(measures):
        gap=gap+(seconds[index]-seconds[index-1] if index else dt) if not item[1] else 0
        maximum=max(gap,maximum)
    def pct(i,lane=None):
        values=[item[i] for item in measures if lane is None or lane==item[0]]
        return round(100*sum(values)/len(values),1) if values else ''
    return [Path(file).name,len(sea),round(dt,3),pct(2),pct(1),round(maximum,1),pct(4,1),pct(5,2),round(max(item[3] for item in measures),1),stable(rows,0),stable(rows,1)]+counters(file)
if __name__=="__main__":
    branch=branches(sys.argv[1])
    writer=csv.writer(sys.stdout,lineterminator='\n')
    writer.writerow(['run','samples','seconds_per_sample','station80_pct','world80_pct','longestEmpty_seconds','leftNear_pct','rightNear_pct','wrongForkMax_metres','stable0_seconds','stable1_seconds','challenges','passes','defense','chase','powered','aborted','gains','chaseGain_m'])
    for pattern in sys.argv[2:]:
        for path in sorted(glob.glob(pattern)):
            writer.writerow(check(path,branch))
