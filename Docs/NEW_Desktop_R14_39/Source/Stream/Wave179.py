"""Use the common realtime clock of R161Trace and R162Probe to bound the
delay between the waveStart timestamp and the start of DrawFrame.
Use nearby markers dispatched from OceanTunnelStreamer.LateUpdate only.
No assumption about which script or piece of OS work occupied that delay.
"""
from pathlib import Path
import re,csv,math,gzip,argparse
parser=argparse.ArgumentParser(description=__doc__)
parser.add_argument('base',type=Path,help='Folder with twelve raw runs or QA containing Raw179 and Repeats')
parser.add_argument('--out',type=Path,default=Path(__file__).resolve().parent,help='Output folder, defaults to script directory')
args=parser.parse_args()
base=args.base;out=args.out
out.mkdir(parents=True,exist_ok=True)
cases=[]
raw=sorted(base.glob('Perf179*.log'))
if not raw:
    raw=sorted((base/'Raw179').glob('Perf179*.txt'))+sorted((base/'Repeats').glob('Perf179*.txt'))
for p in raw:
    stem=p.stem
    if not re.fullmatch('Perf179(?:Old|New|OldRetry|Retry)(?:Night|Dry|Wild)',stem):continue
    def first(suffix):
        target=p.with_name(stem+suffix)
        if target.exists():return target.open(encoding='utf-8-sig')
        return gzip.open(str(target)+'.gz','rt',encoding='utf-8-sig')
    lines=p.read_text(encoding='utf-8-sig',errors='replace')
    events={event:(int(frame),float(t)*1000,int(n)) for event,frame,t,n in re.findall(r'R161 EVENT ocean\.(\w+) f=(\d+) real=([.\d]+) ms=[.\d]+ count=(\d+)',lines)}
    target,time,n=events['waveStart']
    with first('.csv') as f:
        rows={int(r['frame']):r for r in csv.DictReader(f) if abs(int(r['frame'])-target)<300}
    with first('_detail.csv') as f:
        detail={int(r['frame']):r for r in csv.DictReader(f) if abs(int(r['frame'])-target)<300}
    def draw(i):return float(rows[i]['draw_ms'])
    def wall(i):return float(rows[i]['wall_ms'])
    def late(i):return float(detail[i]['ScriptRunBehaviourLateUpdate'])
    limits=[]
    for name in ('plan','lampIndex','sharedKey','waterline','keepSky','cut','fullDepth'):
        f,t,count=events[name]
        # t is before the same-frame DrawFrame and after LateUpdate begins.
        # H(f) is the sample right after DrawFrame, H(target) is unknown.
        # draw(f) <= H(f) - t <= late(f).
        delta=math.fsum(wall(j) for j in range(min(f,target)+1,max(f,target)+1))
        if f<target:delta=-delta
        d=t-time-delta-draw(target)
        # Pad both ends for logged precision and independent clock reads.
        error=.01+.000005*abs(f-target)
        limits.append((d+draw(f)-error,d+late(f)+error,name))
    lo=max(i[0] for i in limits);hi=min(i[1] for i in limits)
    if hi<lo:raise RuntimeError((stem,limits))
    # Independently, even without knowing LateUpdate duration, by nonnegative
    # marker-to-sample delay and frame ordering, H(f-1) <= t <= H(f).
    lower=[];upper=[]
    for name in ('plan','lampIndex','sharedKey','waterline','keepSky','cut','fullDepth'):
        f,t,count=events[name]
        d=(t-time)-draw(target)
        if f>=target:d-=math.fsum(wall(j) for j in range(target+1,f+1))
        else:d+=math.fsum(wall(j) for j in range(f+1,target+1))
        lower.append(d-.02);upper.append(d+wall(f)+.02)
    if not max(lower)<=lo<=hi<=min(upper):raise ValueError(stem)
    got=rows[target]
    cases.append(dict(case=stem,frame=target,metres=got['metres'],waveReal=time,wall=wall(target),previous=wall(target-1),
                      next=wall(target+1),late=late(target),draw=draw(target),rootPeakUs=events['rootPeakUs'][2],
                      prevPresent=detail[target-1]['PresentAfterDraw'],scan=detail[target]['UpdateTextureStreamingManager'],
                      minPostMark=round(lo,5),maxPostMark=round(hi,5),simpleLower=round(max(lower),5),simpleUpper=round(min(upper),5)))
    # real is the event timestamp in seconds, stored to six decimals.
    # ms is the elapsed duration of a named region. Root cost is a subset
    # of markToRootMs, not a separate part to add to the interval.
    phases=('waveGate','waveStart','waveRoot','waveYield','waveLate','waveDraw')
    extras=('reserved','gateToMarkMs','markToRootMs','firstRootMs','rootToYieldMs',
            'yieldToLateMs','lateToDrawMs','postMarkToDrawMs')
    cases[-1].update(dict.fromkeys(extras,''))
    if 'Old' not in stem:
        if any(events.get(k,(None,))[0]!=target for k in phases):
            raise ValueError(stem+' missing or off-frame wave marker')
        stamps=[events[k][1] for k in phases]
        if stamps!=sorted(stamps):raise ValueError(stem+' out-of-order wave markers')
        gate,mark,root,yld,end,before=stamps
        rootMs=float(re.search(r'R161 EVENT ocean\.waveRoot f=\d+ real=[.\d]+ ms=([.\d]+)',lines).group(1))
        cases[-1].update(dict(zip(extras,(events['waveGate'][2],*[round(x,3) for x in
            (mark-gate,root-mark,rootMs,yld-root,end-yld,before-end,before-mark)]))))
        print(stem,'frame',target,'reserved',events['waveGate'][2],'mark to draw (ms)',round(before-mark,3))
    if stem=='Perf179NewWild':
        print('Estimated marker to draw interval bounds (ms)',limits)
        for name in ['lampIndex','sharedKey','waterline']:
            f,t,count=events[name];print(name, f, t-time, math.fsum(wall(j) for j in range(min(f,target)+1,max(f,target)+1)),late(f),draw(f))
if len(cases)!=12 or len({c['case'] for c in cases})!=12:raise RuntimeError('incomplete')
with (out/'Wave179.csv').open('w',encoding='utf8',newline='') as f:
    w=csv.DictWriter(f,fieldnames=list(cases[0]));w.writeheader();w.writerows(cases)
