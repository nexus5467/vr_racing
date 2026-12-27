"""NEW R14.28. Extract run information and the optional 5 Hz movement comparison.
python close.py --out PATH LOG_track.csv[.gz] ...
"""
import argparse, csv, gzip, re
from pathlib import Path
import numpy as np
here=Path(__file__).resolve().parent
ap=argparse.ArgumentParser(description=__doc__)
ap.add_argument('--out',type=Path,default=Path.cwd())
ap.add_argument('--archive',action='store_true')
ap.add_argument('tracks',nargs='*',type=Path)
args=ap.parse_args()
tracks=sorted((here/'Raw').glob('*_track.csv*')) if args.archive else args.tracks
assert tracks
args.out.mkdir(parents=True,exist_ok=True)
def extract(track):
    name=track.name.split('_track.csv')[0]
    for log in (track.with_name(name+'.log'),track.with_name(name+'.txt'),here.parent.parent/'Reports'/(name+'.txt')):
        if log.exists():break
    text=log.read_text(encoding='utf-8-sig',errors='replace')
    def read(label):
        pat=re.search('^'+label+' (.*)$',text,re.M)
        assert pat,(name,label)
        return dict(re.findall(r'(\w+)=([^ \n]+)',pat[1]))
    c=read('R168 CLOSE');s=read('R164 RESULT');h=read('R166 HIT');b=read('R165 DATA');w=read('R167 TOW')
    assert 'ROUND BENCH done=True' in text and s['finished']=='True' and s['valid']=='True'
    n=int(b['field'])-1
    assert int(b['end'])==n+1 and int(s['gates'])==2*n
    if b['safe']=='True':assert int(h['pushes'])==0
    assert int(w['drafts'])>=int(w['pulls'])>=int(w['passes'])
    assert int(h['slides'])==int(h['recoveries'])
    data=np.loadtxt(track,delimiter=',',skiprows=1)
    assert np.isfinite(data).all() and data.shape[1]>=45
    station=data[:,[10,11,12,25,26,35,36][:n]]
    speed=data[:,[13,14,15,27,28,37,38][:n]]
    ms=data[:,0]*.05
    moves=[]
    for i in range(n):
        x=station[:,i]
        v=speed[:,i]
        gate=((x[:-1]<=1218.1)&(x[1:]>=1235.9))|((x[:-1]<18058)&(x[1:]>18185))
        assert sum(gate)==2
        # Same reference definition as 14.27. Two reversals between
        # strong throttle and brake requests within two successive 1.2 s windows.
        acc=np.diff(v)/np.maximum(.001,np.diff(ms))
        keep=(~gate)&(abs(x[1:]-18090)>220)&(x[1:]>1320)&(x[1:]<22094)&(abs(acc)>3.5)
        ids=np.flatnonzero(keep)
        flips=ids[1:][(np.diff(np.sign(acc[ids]))!=0)&(np.diff(ms[1:][ids])<1.2)]
        seq=flips[1:][np.diff(ms[1:][flips])<1.2]
        moves.extend([f'{i}@{x[r]:.2f}' for r in seq])
    return [name,s['slot'],n+1,s['level'],h['mode'],b['safe'],s['gates'],b['end'],s['park'],len(data),
            *[c[key] for key in 'parallel seconds repeats blocked yields swept'.split()],
            *[h[key] for key in 'sides rears rubs carhits slides recoveries pushes peak'.split()],
            *[w[key] for key in 'drafts pulls passes abort'.split()],len(moves),' '.join(moves)]
with (args.out/'races.csv').open('w',encoding='utf8',newline='') as f:
    out=csv.writer(f,lineterminator='\n')
    out.writerow('test slot cars level intensity protected gates finishers parked samples_5hz parallel seconds repeats suppressed yields swept sides rears rubs ai_hits slides recoveries pushes peak drafts pulls passes abort quick_reversals where'.split())
    for t in tracks:
        r=extract(t)
        out.writerow(r)
        print(r[0], 'parallel',*r[10:12],'chain',*r[12:14],'adjustments',*r[14:16], 'contacts',*r[16:20],'tow',r[-4],'flips',r[-2],r[-1])
