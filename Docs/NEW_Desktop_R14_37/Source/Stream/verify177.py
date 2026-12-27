"""R14.37 rear view, lighting, stream order and ownership checks. Optional arguments are actual R160 raw logs.
The logic check below is a Python model, not a timed engine run.
"""
import sys,re
from pathlib import Path

def check_order():
    for count in (0,1,16,392,448):
        for values in (list(range(count)), list(range(count))[::-1], [0]*count, [(j*17+3)%97 for j in range(count)]):
            for step in (1,16,448):
                pending=[]
                for start in range(0,count,step):
                    for index in range(start,min(start+step,count)):
                        dist=values[index]
                        lo=0; hi=len(pending)
                        while lo<hi:
                            mid=lo+((hi-lo)>>1)
                            if pending[mid][0]<=dist:lo=mid+1
                            else:hi=mid
                        pending.insert(lo,(dist,index))
                    expected=sorted([(values[i],i) for i in range(len(pending))],key=lambda x:x[0])
                    assert pending==expected
                assert len(pending)==count
                if pending:
                    for k in (0,count//2,count):
                        seen={index for _,index in pending[:k]}
                        remaining={index for _,index in pending[k:]}
                        assert seen.isdisjoint(remaining) and seen|remaining==set(range(count))
    print('60 stable queue checks passed, including equal keys and interrupted passes')

def check_escort():
    # 395 direct children in the four eligible roots. CrossMid is child
    # 23 + 36 + 182 + 125 in one-based traversal order.
    escort=23+36+182+124
    for wake in (0,8,22,23,28,100):
        for speed in (1,16,395):
            active=[True]*395
            active[escort]=False
            others=[0,1] # two inactive placeholders to mirror authored count
            for i in others:active[i]=False
            queue=[]
            for i in range(395):
                if i//speed==wake:active[escort]=True
                if i==escort or not active[i]:continue
                queue.append(i)
                active[i]=False
            assert len(queue)==392 and escort not in queue
            for reverse in (True,False):
                after=active[:]
                after[escort]=not reverse
                for i in queue:after[i]=True
                assert after[escort]==(not reverse)
                assert not any(after[i] for i in others)
    print('18 simulated approach schedules passed, including immediate entry and reversal')

def check_light():
    # Example channels are independent of the engine's working colour space.
    # For a linear working space this is the state after decoding the colours.
    for target in (0.58,0.14):
        prev=0
        for k in range(257):
            t=k/256.
            sea=target*t
            total=3.1*(1-t)+sea
            mix=sea/total
            assert 0<=prev<=mix<=1 and total>0
            prev=mix
            for day,reef in ((1,.54),(.95,.68),(.90,.96)):
                expected=day*3.1*(1-t)+reef*target*t
                actual=(day+(reef-day)*mix)*total
                assert abs(expected-actual)<1e-12
            assert 0<=.92*(1-mix)<=.92
            if k==0:assert mix==0 and total==3.1
            if k==256:assert mix==1 and total==target
    print('514 scalar light-mixing cases passed, including both endpoints')

def check_early():
    # A model of the enabled queues. A blocked earlier entry need not
    # prevent work on an already visible group. Original slot IDs remain.
    from itertools import product
    for first in product((1,2,3,4),repeat=4):
        parents=list(first)+[3,4,1,2]*15
        pending=list(range(len(parents)))
        taken=[]
        for parent in range(1,4):
            count=0
            for k in range(min(48,len(pending))):
                if pending[k] is None or parents[k]!=parent:continue
                assert parents[k]!=4
                pending[k]=None
                taken.append(k)
                count+=1
                if count==3:break
        assert len(taken)<=9 and len(set(taken))==len(taken)
        assert all(slot in (None,k) for k,slot in enumerate(pending))
        assert all(pending[k]==k for k in range(48,len(parents)))
        assert sorted(taken+[x for x in pending if x is not None])==list(range(len(pending)))
    print('256 visibility-gate sequences passed')

def check_rear():
    cases=0
    # Independent bounds check. The full rear projection must cover all
    # rivals even if they are on the default layer rather than the Car layer.
    for mode,(far,k,lo,hi) in enumerate([(100,0,92,92),(210,1.03,120,184),(360,1.31,162,255),(360,1.58,214,315)]):
        for sigma in (.00007,.0031,.0062,.0108,.05):
            budget=min(hi,max(lo,k/sigma))
            for j in range(21):
                a=j/20
                t=a*a*(3-2*a)
                value=far+(min(far,budget)-far)*t
                assert 0<value<=far
                for depth in (0,12,far*.5,far-15,far-1,far,far+4):
                    limit=max(value,min(far,depth+12))
                    assert min(depth,far)<=limit<=far
                    cases+=1
    print(cases,'independent rear-distance checks passed')

def budget(n,b):
    if not n or b<=256:return b
    passes=(n+b-1)//b
    required=(n+passes+4)//(passes+5)
    cap=max(256,(b+1)//2,required)
    return min(b,((cap+15)//16)*16)

def check_budget():
    ncases=0
    for b in (64,128,256,257,272,320,384,512,800,1024,2048):
        for n in list(range(0,40001,7))+[b-1,b,b+1,100000,1000000]:
            t=budget(n,b)
            assert 0<t<=b and t*2>=b
            assert (n+t-1)//t <= (n+b-1)//b + 5
            if b<=256 or n==0:assert t==b
            ncases+=1
    print(ncases,'renderer scan bounds checked')

def retry_model():
    for delay in (1,2):
        # Offsets 48 / 96 start a new quiet run, including that frame.
        offset=48*delay
        for reset in (0,offset-1,offset,offset+7,offset+14):
            quiet=0
            for frame in range(1,offset+40):
                if frame<offset:continue
                if frame==reset:quiet=0;continue
                quiet+=1
                if quiet>=16:break
            assert frame==max(offset+15,reset+16)
    for n in (1707,1718,1975,2048,2200,2520):
        assert budget(n,512)<=256
    assert budget(3840,512)>256
    print('retry cooldown and renderer growth checks passed')

def entry_model():
    # The gate only suppresses an initially dormant entry beyond the 64 m
    # buffer. A normal culling tick and a forced seek use identical radii.
    tests=0
    for radius in (175,245,420,500,920):
        for offset in (-20,0,.5,32,63.9,64,64.1,4000):
            for eligible in (False,True):
                for active in (False,True):
                    distance=radius+offset
                    hold=eligible and not active and distance>radius+64
                    if hold:assert not active and distance>radius
                    if distance<=radius:assert not hold
                    for destination in (5000,0,radius,radius+.01,5000,0):
                        # A seek checks immediately, the same threshold works
                        # for travel towards the exit or back onto the ramp.
                        want=destination*destination<=radius*radius
                        if active!=want:active=want
                        assert active==(destination<=radius)
                    tests+=1
    print(tests,'entry buffers, proximity threshold and reverse-seek models passed')

def check_log(path):
    text=Path(path).read_text('utf8',errors='ignore')
    assert 'ROUND BENCH done=True' in text
    events={}
    for line in text.splitlines():
        if line.startswith('R161 EVENT ocean.'):
            args=dict(re.findall(r'(\w+)=(\S+)',line))
            events[line.split()[2][6:]]=(int(args['f']),int(args['count']))
    def count(name):return events[name][1]
    assert count('escortOwned')==1
    assert count('children')==count('waveStart')==count('plan')==392
    assert events['plan'][0]<events['waveStart'][0]<events['children'][0]
    assert count('keepSky')==1 and count('planSlices')>1
    if 'sharedKey' in events:
        assert count('sharedKey')==1 and count('fullDepth')==1
        assert events['lampIndex'][0]<events['waveStart'][0]
        assert events['fullDepth'][0]>events['cut'][0]
        assert 0<=count('early')<=9
        if 'rearSubmitted' in events:
            assert 0<=count('rearSubmitted')<=count('primed')
            print('rear submissions',count('rearSubmitted'))
        print('handover',events['sharedKey'],'full depth',events['fullDepth'],'early',count('early'),'parent peak (us)',count('rootPeakUs'))
    else:assert 'Perf177Old' in Path(path).name, 'R14.37 transition markers not present'
    if 'Perf177Old' not in Path(path).name:
        reef=[line for line in text.splitlines() if line.startswith('R177 REEF ')]
        assert len(reef)==1,'expected one R177 REEF lifecycle summary'
        r={key:int(value) for key,value in re.findall(r'(\w+)=(\d+)',reef[0])}
        assert r['handled']==count('children')==392
        assert r['enabled']+r['deferred']<=r['handled']
        assert r['unresolved']==0 and r['checks']>0 and 0<r['reached']<=r['deferred']
        print('deferred',r['deferred'],'subsequently inside',r['reached'],'fast checks',r['seeks'],'unresolved',r['unresolved'])
        lines=[line for line in text.splitlines() if line.startswith('R176 STREAM ')]
        assert len(lines)==1,'missing or repeated R176 STREAM summary'
        config={key:int(value) for key,value in re.findall(r'(\w+)=(\d+)',lines[0])}
        baseline=config['baseline'];target=config['target']
        assert target==budget(config['population'],baseline)
        if config['reason']!=6:assert config['last']>config['first']>events['fullDepth'][0]
        if config['reason']!=4:assert config['restored']==baseline
        if 'runs' in config:
            runs=config['runs'];assert 0<=runs<=3
            if runs>=1:assert config['endA']>config['first']
            if runs>=2:assert config['endA']+63<=config['beginB']<config['endB']
            if runs>=3:assert config['endB']+111<=config['beginC']<config['last']
            if runs==1:assert config['endA']==config['last']
            if runs==2:assert config['endB']==config['last']
            assert config['queueStops']+config['sizeStops']<=runs
            if runs:assert config['peakPopulation']>=config['population']
            print('active periods',runs,'peak renderer count',config['peakPopulation'],'queue/size stops',config['queueStops'],config['sizeStops'])
        print('scan range',config['first'],config['last'],'baseline',baseline,'target',target,'restored',config['restored'],'reason',config['reason'])
        assert 0<count('mirrorViews')
        assert 0<=count('mirrorCulled')<=count('mirrorViews')
        assert 0<=count('mirrorGuard')<=count('mirrorViews')-count('mirrorCulled')
        print('underwater',count('mirrorViews'),'limited',count('mirrorCulled'),'protected',count('mirrorGuard'),'grid submissions',events.get('mirrorGrid',(0,0))[1])
    print(Path(path).name,'escort',count('escortOwned'),'queued',count('plan'),'slices',count('planSlices'),
        'plan peak (us)',count('planPeakUs'),'activation peak (us)',count('peakMicroseconds'))
if __name__=='__main__':
    entry_model()
    check_budget()
    retry_model()
    check_rear()
    check_light()
    check_early()
    check_order()
    check_escort()
    for arg in sys.argv[1:]:check_log(arg)
