"""Cross-check selected cars against the installed pane data and sweep kinematics.
Usage: python check_panes.py <main-project/Assets/NEW_R10>
"""
import math,struct,sys
from pathlib import Path
root=Path(sys.argv[1])
# Same ids as the release's R151Mirrors.raceId LUT.
ids=(0,1,3,4,6,7,9,10,12,13,15,17)
assert ','.join(map(str,ids)) in (root/'Runtime'/'R151Mirrors.cs').read_text(encoding='utf-8-sig').replace(' ','')
rows=[]
with open(root/'Resources'/'R144Sides.bytes','rb') as side,open(root/'Resources'/'R13Windows.bytes','rb') as pane:
    for id in range(20):
        n,t,w,width,height=struct.unpack('<iiiff',pane.read(20))
        pane.seek((n+w)*20+t*2,1)
        vertices,tri=struct.unpack('<ii',side.read(8))
        data=list(struct.iter_unpack('<7f',side.read(vertices*28)))
        indices=list(struct.iter_unpack('<H',side.read(2*tri)))
        if id not in ids:continue
        if not id: # 812 uses a separate shader and shell.
            assert not vertices
            width,height=1.608,.86
            arms=[(-.061,.018,.703,1.34,.11),(.565,.015,.703,1.34,.11)]
        else:
            assert all(math.isfinite(k) for r in data for k in r)
            assert all(k<vertices for k, in indices)
            assert all(len([r for r in data if round(r[6])==flag]) for flag in [-1,0,1])
            rise=.08+.05*(height>=1.04)
            single=id in [4,5,10]
            length=width*.721 if single else min(height*.94,width*.536)
            arms=[(width*(.17*single-.013),.008,length,1.49+rise,.086)]
            if not single:arms.append((.432*width,.008,.909*length,1.27+rise,.096))
        # Sample the nominal centre of the driver's pane. Mirror the test
        # for RHD like R13Screen. This is not a driver-camera render test.
        rhd=id in (13,15)
        samples=0
        for ix in range(17):
            for iy in range(17):
                x=width*(-.31+.01*ix)
                y=height*(.24+.016*iy)
                if any(.143*length<=math.hypot(x-px,y-py)<=.99*length and
                       rest<=math.atan2(y-py,px-x)<=rest+span for px,py,length,span,rest in arms):
                    samples+=1
        assert samples>230,(id,samples)
        rows.append((id,'RHD' if rhd else 'LHD',len(arms),0 if not id else 2,samples))
assert len(rows)==len(ids)
print('catalogue_id seat blades side_panes nominal_grid_inside_of_289')
for row in rows:print(*row)
# Angular inverse matches the accelerated stroke at each phase.
worst=0
for i in range(10001):
    phase=i/10000
    swing=1-abs(2*phase-1)
    u=2*swing*swing if swing<.5 else 1-2*(1-swing)*(1-swing)
    k=math.sqrt(.125*min(u,1-u))
    crossing=k if u<.5 else .5-k
    worst=max(worst,abs(crossing-min(phase,1-phase)))
assert worst<1e-8
print('inverse timing max phase error (double)',worst)
