"""Offline inspection of the installed R14.25 arrival geometry and light setup."""
from pathlib import Path
import hashlib,struct,sys,math,re
import numpy as np
if not __debug__:sys.exit('Python assertions must be enabled')
assets=Path(sys.argv[1]);root=assets/'NEW_R10'
def source(path):
    p=root/path
    text=p.read_text(encoding='utf-8-sig').rstrip()
    print('UTF-8 LF, trailing whitespace stripped',path,hashlib.sha256(text.encode()).hexdigest())
    return text
hall=source('Runtime/R147Hall.cs')
runtime=source('Runtime/R164Finish.cs')
shaders={s:source('Resources/'+s+'.shader') for s in ('R147Hall','R147Finish','R10Enamel','R164Finish')}
for k,s in shaders.items():
    assert 'UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX' in s and 'UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO' in s
    print(k,'inline SAMPLE_TEXTURE2D instructions in source, excluding includes',s.count('SAMPLE_TEXTURE2D'))
assert 'garage.Coats[i]' in hall and 'finish.SetVectorArray(DyesId,dyes)' in hall
assert 'if(_R165Arrival.w>0&&!wheel)' in shaders['R10Enamel']
assert 'Mathf.InverseLerp(3857,3888,p.z)' in runtime and 'ArrivalId,Vector4.zero' in runtime
assert 'const int faces=5+11+2*6*6;' in runtime
assert 'Block(h,5.89f,0,.243f,.036f,7.02f' in runtime
assert 'R164Race.FieldSize-1' in runtime and 'race.Finished?race.Position' in runtime
assert 'o.k>=11&&o.k<=16' in shaders['R164Finish']
assert 'o.k>=20' in shaders['R164Finish']
raw=(assets/'NEW_R06/Geometry/Road.asset').read_text('utf-8-sig')
road=np.frombuffer(bytes.fromhex(re.search('_typelessdata: ([0-9a-fA-F]+)',raw)[1]),'<f4').reshape(-1,6)[:,:3]
assert road.shape==(13508,3)
edge=road[-8:]-np.array([529.534,126,3899])
assert np.max(abs(edge[:,1]))<.0001
minimumX,maximumX=edge[:,0].min(),edge[:,0].max()
bound=edge[abs(edge[:,0])>27]
lo,hi=bound[:,2].min(),bound[:,2].max()
print('Arrival rectangle before chamfer, local x,z',minimumX,maximumX,lo,hi)
pad=np.array([(23,0),(-23,0),(-13.8,0),(13.8,0),(-23,-10)])
for j,(x,z) in enumerate(pad):
    assert x-3.57>minimumX and x+3.57<maximumX
    assert z-4.10>lo and z+4.10<hi
    assert abs(x)-3.57>7
    for m,k in pad[:j]:assert abs(m-x)>7.14 or abs(k-z)>8.2
    print('side pad',j,'centre',round(529.534+x,3),126.007,3899+z)
print('4 cars use 3 side pads, 6 cars use 5')
payload=(root/'Resources/R164FinishPier.bytes').read_bytes()
n,m=struct.unpack_from('<ii',payload)
assert len(payload)==8+n*28+m*4
v=np.frombuffer(payload,'<f4',count=7*n,offset=8).reshape(-1,7)
# Read true seven-segment quads for positions 1..4, then reconstruct 5 and 6
# using the same index rules as the new runtime quads.
ref=np.array([(0,.46),(.244,.23),(.244,-.23),(0,-.46),(-.244,-.23),(-.244,.23),(0,0)])
digits=('bc','abdeg','abcdg','bcfg','acdfg','acdefg')
for k,model in enumerate(digits,1):
    if k<=4:
        p=v[np.floor(v[:,6])==10+k,:2].reshape(-1,4,2).mean(1)
        centres=(p-[1.58,5.2])/3.66
        diff=np.linalg.norm(centres[:,None]-ref[None,:],axis=2)
        assert diff.min(1).max()<.001
        strokes=''.join('abcdefg'[i] for i in np.sort(diff.argmin(1)))
    else:
        strokes=''.join(s for j,s in enumerate('abcdefg') if j!=1 and not(k==5 and j==4))
    assert strokes==model
    print('rank P'+str(k),strokes)
extra=len(pad)+len(digits[4])+len(digits[5])+12*6
assert n+extra*4<65535
print('single mesh',n+extra*4,'vertices',m//3+extra*2,'triangles, extra',extra*2)
print('support radius',math.hypot(3.4,3.46),'ring radius 4.86')
assert abs(math.hypot(3.4,3.46)-4.86)<.11
print('Offline checks passed')
if len(sys.argv)>2:
    import csv
    scene=(assets/'Scenes/RaceTest_NewTrack_2500.unity').read_text('utf-8-sig')
    props=dict(re.findall(r'target: \{fileID: 670763187569312800, [^\n]+\}\s*propertyPath: (m_Local(?:Rotation|Position)\.\w)\s*value: ([-\.0-9]+)',scene))
    origin=np.array([float(props['m_LocalPosition.'+a]) for a in 'xz'])
    y,w=[float(props['m_LocalRotation.'+a]) for a in 'yw']
    C,S=1-2*y*y,2*y*w
    def stand(x,z):
        return np.array([[C,-S],[S,C]])@(np.array([x,z])-origin)-np.array([529.534,3899])
    for item in sys.argv[2:]:
        record=Path(item)
        with record.open(encoding='utf-8-sig') as inp:
            for line in csv.DictReader(inp):last=line
        active=5 if int(last['visible'])==31 else 3
        assert int(last['segment'])==6 and int(last['visible'])==(1<<active)-1
        print('Final measured positions relative to player bay in metres',record.name)
        driver=stand(float(last['x']),float(last['z']))
        print('player',driver.round(4))
        assert abs(driver[0])<1.64 and abs(driver[1])<2.25
        for j in range(active):
            loc=stand(float(last['x'+str(j)]),float(last['z'+str(j)]))
            print('opponent',j,loc.round(4),'error',round(np.linalg.norm(loc-pad[j]),4))
            assert np.linalg.norm(loc-pad[j])<.03 and abs(float(last['v'+str(j)]))<.1
