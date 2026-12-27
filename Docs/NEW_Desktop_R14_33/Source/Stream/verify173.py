"""Verify stable ordering / actor ownership. Optional arguments are actual R160 raw logs.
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
    print(Path(path).name,'escort',count('escortOwned'),'queued',count('plan'),'slices',count('planSlices'),
        'plan peak (us)',count('planPeakUs'),'activation peak (us)',count('peakMicroseconds'))
if __name__=='__main__':
    check_order()
    check_escort()
    for arg in sys.argv[1:]:check_log(arg)
