"""NEW R14.27. Read the actual R10/R152/R16x vehicle packs, no editor needed."""
from pathlib import Path
import json, re, struct, sys, zlib
import numpy as np

root=Path(sys.argv[1])/'NEW_R10'
assets=root/'Resources'

def meshes(name):
    data=(assets/(name+'.bytes')).read_bytes()
    while data:
        n,m=struct.unpack_from('<ii',data)
        assert 3<=n<=65535 and m%3==0
        yield np.frombuffer(data,'<f4',n*7,offset=8).reshape(n,7).astype(float)
        data=data[8+n*28+m*4:]

def optics(front):
    data=(assets/('R152FrontOptics.bytes' if front else 'R152TailFit.bytes')).read_bytes()
    if front:
        data=zlib.decompress(data,-15)
        assert struct.unpack_from('<i',data)[0]==12
        data=data[4:]
    stride=9 if front else 20
    for slot in range(12):
        n,m=struct.unpack_from('<ii',data)
        p=np.ndarray((n,3),'<i2' if front else '<f4',data,offset=8,
                     strides=(stride,2 if front else 4))*(1.e-4 if front else 1.)
        yield slot,p
        data=data[8+n*stride+m*2:]
    assert not data

def affected(p,lamp,sign):
    d=p-lamp
    # Equivalent to the R167Cracked lens projection in body space.
    r2=((sign*(d[:,0]+.36*d[:,2])*2.6)**2+
        (d[:,1]*4.6)**2+(d[:,2]*1.93)**2)
    return np.count_nonzero(r2<.9),np.count_nonzero((r2<1)&(p[:,0]*lamp[0]<0))

def depth(p,side,centre):
    d=p-centre
    q=d[:,[2,1,0] if side else [0,1,2]]*[
        1/(.89 if side else 1.05),1/.51,1.83]
    t=np.clip(1-(q*q).sum(1),0,1)
    return t*t*(51 if side else 74)

# Parse the actual runtime lookup tables so a stale LOD, new lens position
# or a changed envelope fails before producing misleading numbers.
def vectors(src,n):
    return [np.array([float(x.strip().rstrip('f')) for x in m.split(',')])
            for m in re.findall(fr'new Vector{n}\(([^)]+)\)',src)]
runtime=(root/'Runtime/R167BodyDamage.cs').read_text()
models=(root/'Runtime/R163Models.cs').read_text()
tables=models.split('static readonly Vector4[] Front=')[1]
front_hubs=vectors(tables.split('};')[0],4)
envelopes=vectors(tables.split('static readonly Vector2[] Envelopes=')[1].split('};')[0],2)
packs=re.findall(r'"(\w+)"',models.split('static readonly string[] Packs=')[1].split('};')[0])
slots=[int(x) for x in models.split('static readonly int[] Slots={')[1].split('};')[0].split(',')]
assert len(envelopes)==len(front_hubs)==len(packs)==len(slots)==5
cars=[]
for pack,slot,axle,(width,length) in zip(packs,slots,front_hubs,envelopes):
    key=f'case {slot}:' if slot else 'default:'
    front,rear=vectors(runtime.split(key)[1].split(';')[0],3)
    cars.append((pack,width,length,axle[3],front,rear))

results={}
for name,width,length,lift,front,rear in cars:
    for level,a in enumerate(meshes(name)):
        a[:,1]+=lift
        body=a[a[:,6]==0,:3]
        lamps=a[(a[:,6]>=4)&(a[:,6]<=9),:3]
        for sign in (-1,1):
            optic=front if sign>0 else rear
            for side in (-1,1):
                lamp=np.array(optic)*[side,1,1]
                hits,cross=affected(lamps,lamp,sign)
                at=[side*.56,.56,sign*(length-.083-.11*.56)]
                mm=depth(body,False,at)
                door=depth(body,True,[(width-.087)*side,.56,0])
                key=f'{name}_LOD{level}_{"F" if sign>0 else "B"}{"L" if side<0 else "R"}'
                results[key]=[round(float(mm.max()),2),round(float(door.max()),2),hits,cross]
                assert hits>0 and cross==0 and 10<mm.max()<=74 and 10<door.max()<=51,(key,results[key])
assert len(results)==40
player={}
for front in (True,False):
    for slot,p in optics(front):
        box=(p.max(0)-p.min(0))/2
        for side in (-1,1):
            lens=(p.max(0)+p.min(0))/2
            lens[0]=.8*box[0]*side
            hits,cross=affected(p,lens,1 if front else -1)
            key=f'{slot:02d}_{"F" if front else "B"}{"L" if side<0 else "R"}'
            player[key]=[hits,cross]
            assert hits>0 and cross==0,(key,player[key])
assert len(player)==48
# The 812 player uses R10Kit with a shifted chassis origin.
kit=next(meshes('R10Kit'))[:,:3]
shell={}
for front in (True,False):
    _,optic=next(optics(front))
    optic=optic-np.array([-.006969452,.05169989,.016266823])
    length=np.max(abs(optic[:,2]))+.08
    for side in (-1,1):
        centre=[side*.56,.54,(1 if front else -1)*(length-.083-.11*.56)]
        bumper=depth(kit,False,centre)
        door=depth(kit,True,[.978*side,.54,0])
        assert 10<bumper.max()<=74 and 10<door.max()<=51
        shell[("F" if front else "B")+("R" if side>0 else "L")]=[
            round(float(bumper.max()),2),round(float(door.max()),2)]

# Numerical normal/gradient and invertibility check for a maximal hit.
rng=np.random.default_rng(167)
x=rng.uniform(-1,1,(20000,3))
inv=np.array([1/.89,1/.51,1.83])
w=np.clip(1-((x*inv)**2).sum(1),0,1)
def displacement(pos):
    return .078*np.clip(1-((pos*inv)**2).sum(1),0,1)**2
analytic=(-4*.078*w[:,None])*x*inv**2
numeric=np.column_stack([(displacement(x+t)-displacement(x-t))/(2.e-6)
                        for t in np.eye(3)*1.e-6])
gradient_error=float(np.max(abs(analytic-numeric)))
# Jacobian determinant for p' = p - [0,0,d(p)].
min_det=float(np.min(1-analytic[:,2]))
assert gradient_error<1.e-6 and min_det>.7
assert not np.any(displacement(x)[w==0])
ranges=np.array(list(results.values()))
summary=dict(ai_lens_checks=len(results),player_lens_checks=len(player),
             min_bumper_peak_mm=float(ranges[:,0].min()),max_bumper_peak_mm=float(ranges[:,0].max()),
             min_door_peak_mm=float(ranges[:,1].min()),max_door_peak_mm=float(ranges[:,1].max()),
             wrong_side_lamp_vertices=int(ranges[:,3].sum()+sum(i[1] for i in player.values())),
             gradient_samples=len(x),gradient_max_error=gradient_error,
             min_sampled_jacobian_determinant=min_det)
print(json.dumps({'summary':summary,
                  'rival_bumper_mm_door_mm_lens_vertices_wrong_side':results,
                  'player_lens_vertices_wrong_side':player,
                  'player_812_bumper_mm_door_mm':shell},indent=2,default=int))
