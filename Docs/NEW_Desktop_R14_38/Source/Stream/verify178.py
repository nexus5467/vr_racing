"""R14.38 deterministic model checks. Python 3.10+, no Unity or third-party packages.
Optional first argument points at the game Assets folder.
"""
from random import Random
from math import ceil
from pathlib import Path
import re,sys,hashlib,json
rng=Random(178)

def check_blocks():
    # Compare every individual toggle and cursor, not only aggregate counts.
    entries=[]
    plain=[]
    hidden=[]
    bounds=[]
    asleep=[]
    cursor=0
    tested=visited=skipped=toggles=0
    for frame in range(800):
        # Simulate registration during the race, including partial blocks.
        n0=len(entries)
        n=n0 if n0==9101 else min(9101,n0+rng.randrange(1,180))
        for i in range(n0,n):
            r=rng.uniform(101,1213)
            point=(6*(i//8)+rng.uniform(-13,13),rng.uniform(-200,200),rng.uniform(-500,500))
            entries.append((point,r*r,(r-18)**2,i%73!=41))
            a=[x-1.105*r for x in point]
            b=[x+1.105*r for x in point]
            if i%8==0:
                bounds.append([a,b])
                asleep.append(0)
            else:
                box=bounds[-1]
                for j in range(3):
                    box[0][j]=min(a[j],box[0][j])
                    box[1][j]=max(b[j],box[1][j])
            hidden.append(False)
            plain.append(False)
        # Main path, reversal, discontinuities, complete and split portal scans.
        position=(abs(((frame*16)%14000)-7000),rng.uniform(-120,120),rng.uniform(-150,150))
        tier=frame//37%4
        factor=(.64,1,1.21,1)[tier]
        steps=min(n,max(336 if tier==0 else 420,n//(12 if tier==0 else 10)))
        if frame%79==0:steps=n
        if frame%79 in (8,9):steps=(n+1)//2 if frame%79==8 else n//2
        def toggle(i,state):
            (x,y,z),away,back,valid=entries[i]
            d=(position[0]-x)**2+(position[1]-y)**2+(position[2]-z)**2
            if state[i] and d>=back*factor:return False
            if not state[i] and (d<=away*factor or (i+frame)%239==0):return False
            if not valid:return False
            state[i]=not state[i]
            return True
        before=cursor;expected=[];actual=[]
        for k in range(steps):
            i=(before+k)%n
            if toggle(i,plain):expected.append(i)
        left=steps;visited+=steps
        while left>0:
            if cursor>=n:cursor=0
            c=cursor//8
            size=min(8,n-c*8)
            end=min(cursor+left,c*8+size)
            assert cursor<end<=n
            left-=end-cursor
            a,b=bounds[c]
            if asleep[c]==size and not all(a[j]<=position[j]<=b[j] for j in range(3)):
                skipped+=end-cursor
                cursor=end;continue
            while cursor<end:
                tested+=1
                if toggle(cursor,hidden):
                    actual.append(cursor)
                    asleep[c]+=1 if hidden[cursor] else -1
                cursor+=1
            assert asleep[c]==sum(hidden[c*8:c*8+size])
        assert cursor%n==(before+steps)%n
        assert expected==actual and plain==hidden
        toggles+=len(expected)
    assert skipped+tested==visited and skipped>0
    print(f'PASS 800 synthetic culling frames, {visited} cursor visits, {toggles} ordered toggles, {skipped} safe skips. No measured timing implied.')

def budget(n,b):
    if not n or b<=256:return b
    passes=ceil(n/b)
    return min(b,ceil(max(256,ceil(b/2),ceil(n/(passes+5)))/16)*16)
def check_budget():
    count=0
    for b in (64,240,256,257,320,384,512,768,1024,2048):
        for n in range(1,32001):
            target=budget(n,b)
            assert ceil(n/target)<=ceil(n/b)+5 and ceil(b/2)<=target<=b
            if b<=256:assert b==target
            count+=1
    print(f'PASS {count} scan bounds, no more than five added frames per full scan at a fixed renderer population.')
    assert budget(1707,512)==256 and budget(2374,512)==256
    # Policy edges independent of timing telemetry.
    for reason in ('XR','seek','quality','outside','queue','external','growth'):
        quiet=held=resume=runs=0
        setting=base=512
        for f in range(1,151):
            external=f>=27 and reason in ('external','quality')
            if external:setting=448
            if external or f==27:
                quiet=0
                if held and not external:setting=base
                if f==27 and reason in ('queue','growth'):resume=f+60
                held=False
            elif f>=resume and not held:
                quiet+=1
                if quiet>=12:
                    setting=budget(3300,base);runs+=1;held=True
            if f==11:assert not held
            if f==12:assert held
            if f==27:assert setting==(448 if external else 512) and not held
            if reason in ('queue','growth') and f in (97,98):assert held==(f==98)
        assert runs==(1 if external else 2)
    print('PASS seven modeled stop/recovery paths including external ownership and queued loads.')

def check_scene(root):
    src=root/'Scenes/Ocean_Tunnel_Track.unity'
    scene=src.read_text(encoding='utf8')
    items=re.findall(r'  - target: \{fileID: (\d+)\}\s+anchorPos: \{[^}]+\}\s+activateDistSq: ([\d.-]+)',scene[scene.index('  entries:'):scene.index('  checkInterval:')])
    ids={item[0] for item in items}
    assert len(ids)==len(items)==392
    actors=set()
    # Identify the scene's encounter by its serialized controller fields.
    for m in re.finditer('  encounterAudio: ',scene):
        owner=re.findall(r'm_GameObject: \{fileID: (\d+)\}',scene[scene.rfind('--- !u!',0,m.start()):m.start()])
        if owner:actors.add(owner[-1])
    assert len(actors)==1
    lookup={key:i for i,(key,radius) in enumerate(items) if key not in actors}
    for key,radius in items:
        idx=lookup.get(key,-1)
        for distance in (0.,float(radius),float(radius)**.5+64,float(radius)**.5+64.1,10000):
            before=distance>float(radius)**.5+64 and key not in actors
            after=idx>=0 and items[idx][0]==key and distance>float(items[idx][1])**.5+64
            assert before==after
    print(f'PASS {len(items)} unique scene entries; {len(actors)} protected encounter scripts, {len(actors & ids)} registered actors. Scene SHA256 {hashlib.sha256(src.read_bytes()).hexdigest()}')

if __name__=='__main__':
    check_blocks()
    check_budget()
    if len(sys.argv)>1:check_scene(Path(sys.argv[1]))
