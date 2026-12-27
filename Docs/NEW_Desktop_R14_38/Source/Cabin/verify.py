"""CAB3 check against the source and the merged NEW_R10. Read only."""
from pathlib import Path
import sys, re, hashlib
import numpy as np
from contacts import parts,check,cars
before,after=map(Path,sys.argv[1:3])
def source(f): return (after/f).read_text(encoding='utf-8-sig')
def cab(path): return (path/'Resources/R12Cabins.bytes').read_bytes()
origin,generated=map(cab,(before,after))
check(origin,generated)
starts=list(map(int,re.search(r'RimStart=\{([^}]+)',source('Runtime/R12Coach.cs')).group(1).split(',')))
assert hashlib.sha256(origin).hexdigest()=='f9e85ef36365d9e3cfbbdfce25fec1720baf4fa30585a27624e20de3e2966bd6'
vertices=triangles=0
channels={}
for i,w,v,f in parts(generated):
    assert f.max()<len(v) and np.isfinite(v['p']).all()
    vertices+=len(v);triangles+=len(f)
    channels[i]=channels.get(i,0)|sum(1<<int(x) for x in np.unique(v['ch']) if 0<x<15)
    # AO never carries into a neighbour's mechanical channel, including max 255.
    encoded=v['ch'].astype('f4')+v['ao']/np.float32(256)
    assert np.array_equal(encoded.astype('u1'),v['ch'])
    if not w:continue
    a=starts[i]
    grip=slice(a,a+8192)
    assert np.all(v['tag'][grip]==1) and np.all(v['ch'][grip]==0)
    x=v['tag'].astype('f4')
    gap=np.abs(np.arange(8192)%32-22)
    x[grip]+=.40625-.03125*np.minimum(12,np.minimum(gap,32-gap))
    assert np.array_equal(np.rint(x),v['tag']) and np.array_equal(np.rint(32+x),32+v['tag'])
    assert not np.any(np.ptp(v['tag'][f],axis=1))
    print('id',i,'grip',a,'to',a+8191,'mechanical channel mask',channels[i])
print('CAB3 12 kits:',vertices,'vertices',triangles,'triangles',len(generated),'bytes')
print('before',hashlib.sha256(origin).hexdigest())
print('after ',hashlib.sha256(generated).hexdigest())
r=source('Runtime/R11Cabins.cs')
ids=[i-1 for i in cars if 1<=i<=12]
for no,j in enumerate(ids,1):
    block=r.split(f'case {j}:',1)[1].split('break;',1)[0]
    knobs=block.count('Knob(')
    dials=block.count('Dial(')
    screens=block.count('Pod(')+block.count('Panel(')+block.count('Part(')+sum(1 for x in block.splitlines() if 'parts.Add(' in x and 'Face.Fascia' not in x)
    # old knob/dial = 3 radial loops times 2 triangles times 24 samples
    # new knob = 6*2*48, new dial = 5*2*36, new flat display = 5*2*16
    extra=knobs*(576-144)+dials*(360-144)+screens*(160-96)+(72 if j==1 else 0)
    print('bay',no,'knobs',knobs,'dials',dials,'flat screens',screens,'delta triangles',extra)
for token in ('R178Binding','R178Cabin.cginc','-.59*saturate(i.uv.y)','2.31*hideMap.b'):
    assert token in source('Resources/R147Finish.shader')
for token in ('R178Binding','R178Cabin.cginc','R13Cabin(i.ws,n,view,ao)'):
    assert token in source('Resources/R12Finish.shader')
print('PASS')
