"""Read real rim and glass data, test coverage bounds in closed-form.
Usage: python verify182.py path/to/project/Assets [path/to/overlay/Assets]
Writes Surface182.json in current directory. No Tuanjie or third party package.
"""
from pathlib import Path
import math as m
import json,struct,sys,re,hashlib
base=Path(sys.argv[1])
overlay=Path(sys.argv[2]) if len(sys.argv)>2 else base
res=base/'NEW_R10/Resources'
source=(base/'NEW_R10/Runtime/R155Wheels.cs').read_text(encoding='utf-8-sig')
def values(name):
    return list(map(int,re.search(name+r'=\{([\d,]+)\}',source).group(1).split(',')))
D=values('Discs');F=values('Flanges')
assert len(D)==len(F)==12
out={'units':'mm'}
def readbin(name):return (res/(name+'.bytes')).read_bytes()
for name in ('R155RimData','R174Rims'):
    data=readbin(name)
    for record in range(0,24,2 if name=='R155RimData' else 1):
        style=record//2 if name=='R155RimData' else record%12
        lod=0 if name=='R155RimData' else 1+record//12
        off,end=struct.unpack_from('<2i',data,4+record*4)
        n,tri=struct.unpack_from('<2i',data,off)
        assert end-off==8+15*n+2*tri
        verts=memoryview(data)[off+8:off+8+15*n]
        r={3:[],4:[],5:[]}
        for x,y,z,kind in struct.iter_unpack('<hhh7xBx',verts):
            if kind in r:r[kind].append(m.hypot(y,z)*.01)
        # Mesh samples are in 10 um increments. Fit annular radii, NOT AABB extents.
        inner,outer=min(r[5]),max(r[5])
        err=max(abs(inner-D[style]*.59),abs(outer-D[style]+3))
        assert err<.01 and min(r[3])<F[style]<300<max(r[3])
        assert max(r[4])>324.8
        sweep=D[style]*.41-3
        lines=[D[style]*.59+sweep*u for u in (.075,.367,.752,.942)]
        assert inner<lines[0]<lines[1]<lines[2]<lines[3]<outer
        assert min(b-a for a,b in zip(lines,lines[1:]))>6
        out.setdefault('rims',[]).append(dict(style=style,lod=lod,
            radiusNominal=D[style],innerMeasured=round(inner,5),outerMeasured=round(outer,5),
            maxError=round(err,6),radii182=[round(z,5) for z in lines]))
assert len(out['rims'])==36
out['maxRadialError']=max(v['maxError'] for v in out['rims'])
out['rims'].sort(key=lambda x:(x['style'],x['lod']))
sides=readbin('R144Sides')
cursor=0
panes={}
for slot in range(20):
    n,t=struct.unpack_from('<ii',sides,cursor);cursor+=8
    if n:
        sets={-1:[],0:[],1:[]}
        for edge,sign in struct.iter_unpack('<20xff',memoryview(sides)[cursor:cursor+28*n]):
            assert edge>=0 and m.isfinite(edge)
            sets[int(sign)].append(edge)
        assert all(min(s)<.001 and max(s)>.075 for s in sets.values())
        panes[slot]=[len(sets[k]) for k in (-1,0,1)]
    cursor+=28*n+2*t
assert cursor==len(sides)
assert set(panes)=={1,3,4,6,7,9,10,12,13,15,17}
out['sideWindscreenSide']=panes
# In the 84 mm topcoat patch, even a maximum radial offset cannot
# carry the wider trail across a cell boundary before its fade completes.
out['minCellClearance']=round(42-(8.5+27+.88+1.90+.18+.76*1.6),4)
assert out['minCellClearance']>0
out['trailPeakProfile']={}
for pixel in (0,.18,.5,.8,1.2,1.6,2.4):
    s=max(0,min(1,(pixel*pixel-.25)/(2.56-.25)))
    out['trailPeakProfile'][str(pixel)]=round(.18/(.18+.76*pixel)*(1-s*s*(3-2*s)),6)
assert out['trailPeakProfile']['1.6']==out['trailPeakProfile']['2.4']==0
# One dye, one glass and side screen shader per active path. Do not
# count transport, procedural or helper calls as GPU timing measurements.
out['files']={}
for name in ('R10Enamel.shader','R147Finish.shader','R156Paint.cginc','R155Rim.shader',
             'R13Screen.shader','R156Glass.shader','R175Crystal.shader','R08Windscreen.shader'):
    rel=Path('NEW_R08_Race/Materials' if name=='R08Windscreen.shader' else 'NEW_R10/Resources')/name
    raw=(overlay/rel).read_text(encoding='utf-8-sig')
    code='\n'.join(line.rstrip() for line in raw.splitlines()).rstrip()+'\n'
    assert '182' in code and code.count('{')==code.count('}')
    effect=re.sub(r'//[^\n]*','',code)
    out['files'][name]=dict(normalizedSHA256=hashlib.sha256(code.encode()).hexdigest(),
        routeHelpers=effect.count('R10Env('),galleryHelpers=effect.count('R176Room('),
        directSamples=effect.count('SAMPLE_TEXTURE'),programs=effect.count('HLSLPROGRAM'))
    if name.endswith('shader'):
        assert 'UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX' in effect
        if '#pragma vertex R10Vert' in effect:
            assert 'UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO' in (base/'NEW_R10/Shaders/Light.hlsl').read_text(encoding='utf-8-sig')
        else:
            assert 'UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO' in effect
        assert effect.count('HLSLPROGRAM')==(2 if name=='R10Enamel.shader' else 1)
    if name in ('R10Enamel.shader','R147Finish.shader'):
        assert 'R182Polish(' in effect
    if name in ('R13Screen.shader','R08Windscreen.shader','R156Glass.shader','R10Enamel.shader','R155Rim.shader'):
        assert effect.count('R10Env(')==1
    if name=='R147Finish.shader':
        assert effect.count('R176Room(')==2
Path('Surface182.json').write_text(json.dumps(out,indent=2)+'\n',encoding='utf8')
print('rims',len(out['rims']),'radial mismatch (mm)',out['maxRadialError'],
      'panes',len(panes)*3,'trail cell clearance (mm)',out['minCellClearance'],
      'trail profile',out['trailPeakProfile'])
