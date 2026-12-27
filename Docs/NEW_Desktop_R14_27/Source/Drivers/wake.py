"""NEW R14.27. Cross-check logged slipstream transitions against 5 Hz measured positions.
python wake.py path/to/R164Line.bytes path/to/*Wake*_track.csv[.gz] ...
Look for the matching .log[.gz] beside each recording.
"""
from pathlib import Path
import gzip,sys,re
import numpy as np
route=np.fromfile(sys.argv[1],'<f4',count=11298*5,offset=4).reshape(-1,5)
def readlog(base):
    for ext in ('.log','.log.gz'):
        p=Path(str(base)+ext)
        if p.is_file():
            with (gzip.open if ext.endswith('gz') else open)(p,'rt',encoding='utf-8',errors='replace') as f:return f.read()
    report=Path(__file__).resolve().parents[2]/'Reports'/(base.name+'.txt')
    if report.is_file():return report.read_text(encoding='utf-8-sig')
    raise FileNotFoundError(base)
def inspect(path):
    base=Path(str(path).split('_track.csv')[0])
    text=readlog(base)
    v=np.loadtxt(path,skiprows=1,delimiter=',',ndmin=2)
    station=np.c_[v[:,10:13],v[:,25:27],v[:,35:37],v[:,3]]
    points=np.stack([v[:,i:i+3] for i in (16,19,22,29,32,39,42,4)],axis=1)
    print('\n',base.name,sep='')
    summary=re.findall(r'^R167 TOW [^\r\n]*',text,re.M)
    if summary:print(summary[-1])
    moving={}
    for line in text.splitlines():
        if not line.startswith('R167 WAKE '):continue
        r=dict(re.findall(r'(\w+)=([^ ]+)',line))
        tick,i,j,state=[int(r[x]) for x in ('t','i','target','state')]
        at=int(np.argmin(abs(v[:,0]-tick)))
        if state==0:
            if i in moving and 'out' in moving[i]:
                print('withdraw driver %d from %d near %.2f m'%(i,moving[i]['j'],station[at,i]))
            moving.pop(i,None)
        elif state==1:
            moving[i]={'begin':at,'j':j}
        elif state==2:
            if i in moving:moving[i].update(out=at,charge=float(r['tow']),gain=float(r['gain']))
        elif state==3:
            w=moving.pop(i,None)
            if not w or 'out' not in w:print('incomplete transition log',line);continue
            assert w['j']==j
            points3=points[:,i]
            ss=station[:,i]
            x=np.arange(len(route))*2.
            centre=np.stack([np.interp(ss,x,q) for q in route[:,:3].T],axis=1)
            tangent=np.stack([np.interp(ss+2,x,q)-np.interp(ss-2,x,q) for q in route[:,:3].T],axis=1)
            right=np.cross([0,1,0],tangent)
            right/=np.maximum(1e-8,np.linalg.norm(right,axis=1)[:,None])
            lateral=((points3-centre)*right).sum(1)
            lo=w['begin'];hi=w['out']
            interval=slice(hi,at+1)
            delta=ss-station[:,j]
            d=int(np.argmin(abs(delta[interval])))+hi
            ids=[lo,hi,d,at]
            print('confirmed %d over %d, charge %.3f, opening speed request +%.3f m/s, side-by-side centre distance %.2f m'%(
                   i,j,w['charge'],w['gain'],np.linalg.norm(points[d,i]-points[d,j])))
            print('  phase      time_s  station_m  gap_m  lane_m')
            for name,k in zip(('capture','release','abreast','clear'),ids):
                print('  %-9s %7.2f %10.2f %+6.2f %+6.2f'%(name,v[k,2],ss[k],delta[k],lateral[k]))
            assert delta[lo]<0 and delta[at]>0 and at>hi>=lo
files=sys.argv[2:]
if files==['--archive']:
    files=sorted((Path(__file__).resolve().parents[2]/'QA').glob('ShipRun167Wake*_track.csv.gz'))
    assert len(files)==2
for item in files:inspect(item)
