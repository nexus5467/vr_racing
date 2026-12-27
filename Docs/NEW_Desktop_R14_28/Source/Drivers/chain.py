"""Replay the two actual contacts in the archived pursuit without starting the editor."""
import gzip,csv,re,math
from pathlib import Path
base=Path(__file__).resolve().parent/'Raw'
name='Ship168WildChainRearPark'
text=(base/(name+'.txt')).read_text('utf8')
def fields(row):
    return dict(re.findall(r'(\w+)=([^\s]+)',row))
events=[fields(t) for t in text.splitlines() if t.startswith('R166 CUT ')]
counts=fields(next(t for t in text.splitlines() if t.startswith('R168 CLOSE ')))
assert len(events)>=2 and int(counts['repeats'])>0 and int(counts['blocked'])>0
first,second=events[:2]
i=int(first['driver'])
assert int(second['driver'])==i and first['kind']=='2' and second['kind']=='1'
t0,t1=int(first['n']),int(second['n'])
dt=(t1-t0)*.05
assert .58<dt<=3
frames={}
with gzip.open(base/(name+'_pose.csv.gz'),'rt',encoding='utf8') as f:
    for row in csv.DictReader(f):
        t=int(row['tick']);index=int(row['id'])
        if t0<=t<=t1 and index in [i,7]:frames.setdefault(t,{})[index]=row
assert sorted(frames)==list(range(t0,t1+1))
def gap(t):
    a=frames[t][i];p=frames[t][7]
    dx,dz=(float(a[k])-float(p[k]) for k in ['x','z'])
    fx,fz=(float(p[k]) for k in ['fx','fz'])
    d=math.hypot(fx,fz)
    return (dx*fx+dz*fz)/d,(dx*fz-dz*fx)/d
approach,depart=gap(t0)
forward,side=gap(t1)
assert approach>4 and abs(depart)<1.5
assert abs(forward)<2.5 and abs(side)>1.95
# Isolate excursions past three metres. During a true second strike
# the two cars have left each other's broadside before touching again.
between=[t for t in frames if abs(gap(t)[1])>3]
assert len(between)>=3
print('Impact spacing %.2f s, %d control frames; %d samples farther than 3m sideways'%(dt,t1-t0,len(between)))
for event in [first,second]:
    t=int(event['n'])
    print('tick %d at %s m, %s km/h, AI index %d, kind %s, forward %+.3f m, right %+.3f m'%(
        t,event['metres'],event['speed'],i,event['kind'],*gap(t)))
print('PASS. The side contact followed a measured separation, with %s repeat and %s duplicate suppression.'%(counts['repeats'],counts['blocked']))
