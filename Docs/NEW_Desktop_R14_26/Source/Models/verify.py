"""Read and check both installed R166 rival packs. Optional second argument: rebuilt directory."""
import hashlib,struct,sys
from pathlib import Path
import numpy as np
if not __debug__:sys.exit("Enable Python assertions")
root=Path(sys.argv[1])/'NEW_R10';res=root/'Resources'
for name,slot,width,length,radius,hubs in (
 ('R166PG86',9,.91,2.12,.32,[(.695,1.264),(.685,-1.133)]),
 ('R166S34',10,1.01,2.32,.34,[(.82,1.353),(.82,-1.311)])):
 file=name+'.bytes'
 raw=(res/file).read_bytes()
 print(name,'sha256',hashlib.sha256(raw).hexdigest(),'bytes',len(raw))
 if len(sys.argv)>2:
  assert raw==(Path(sys.argv[2])/file).read_bytes()
  print('Rebuild matches installed file byte for byte')
 for lod in (0,1):
  n,m=struct.unpack_from('<ii',raw)
  assert 3<n<65536 and 3<m<=400000 and m%3==0
  v=np.frombuffer(raw,'<f4',7*n,8).reshape(-1,7)
  tri=np.frombuffer(raw,'<i4',m,8+28*n).reshape(-1,3)
  raw=raw[8+n*28+m*4:]
  assert tri.min()>=0 and tri.max()<n and np.isfinite(v).all()
  assert np.max(np.abs(np.linalg.norm(v[:,3:6],axis=1)-1))<1e-5
  tags=v[:,6].astype(int)
  assert np.ptp(tags[tri],axis=1).max()==0
  assert set([0,1,3,4,5,6,8,9,*range(10,22)]).issubset(set(tags))
  xyz=v[:,:3]
  a,b,c=xyz[tri].transpose(1,0,2)
  assert np.linalg.norm(np.cross(b-a,c-a),axis=1).min()>1e-8
  assert abs(xyz[:,0]).max()<width and abs(xyz[:,2]).max()<length and abs(xyz[:,1].min())<.0001
  for j in range(4):
   x,z=hubs[j//2];hub=np.array([x*(1 if j%2 else -1),radius,z])
   wheel=xyz[tags==11+2*j]-hub
   radius_error=np.linalg.norm(wheel[:,1:],axis=1).max()-radius
   assert abs(radius_error)<.0002 and abs(wheel[:,1].min()+radius)<.0002
   for angle in np.linspace(0,np.pi*2,24,endpoint=False):
    y=wheel[:,1]*np.cos(angle)-wheel[:,2]*np.sin(angle)+radius
    assert y.min()>-.0002
  print('LOD',lod,'vertices',n,'faces',m//3,'min',xyz.min(0).round(4),'max',xyz.max(0).round(4))
 assert not raw
hashes=set()
for slot in (0,1,5,9,10):
 raw=(res/f'R158Voice{slot:02d}.bytes').read_bytes()
 assert raw[:4]==b'R19P'
 n=struct.unpack_from('<i',raw,4)[0]
 start=8+n*2
 length=struct.unpack_from('<i',raw,start)[0]
 clip=raw[start+4:start+4+length*2]
 sample=np.frombuffer(clip,'<i2').astype(float)/32768
 assert len(sample)==length and np.mean(sample**2)>1e-8
 h=hashlib.sha256(clip).hexdigest()
 hashes.add(h)
 print('loop slot',slot,'mono 24000 Hz',length,'samples rms',round(np.sqrt(np.mean(sample**2)),5),'sha256',h)
assert len(hashes)==5
rivals=(root/'Runtime/R163Models.cs').read_text('utf-8-sig')
sprint=(root/'Runtime/R162Sprint.cs').read_text('utf-8-sig')
assert 'Slots={0,1,5,9,10}' in rivals and 'new AudioSource[7]' in sprint and 'new AudioClip[5]' in sprint
assert 'rub.Play' not in sprint and 'R166Scuff(lit,i.p,i.n)' in (res/'R162Rival.shader').read_text('utf-8-sig')
finish=(root/'Runtime/R164Finish.cs').read_text('utf-8-sig')
assert 'new Vector4[7]' in finish and 'const int faces=7+21+2*6*6;' in finish
assert 'rank==7?7:127' in finish and 'i==5?23:-13.8f,0,i>=4?-10:0' in finish
assert sum(n.bit_count() for n in (109,125,7,127))==21
bounds=np.array([(23,0),(-23,0),(-13.8,0),(13.8,0),(-23,-10),(23,-10),(-13.8,-10)])
for j,(x,z) in enumerate(bounds):
 assert 7<abs(x)-3.57 and abs(x)+3.57<27.5 and z-4.1>-31.62 and z+4.1<11.37
 for a,b in bounds[:j]:
  assert abs(x-a)>7.14 or abs(z-b)>8.2
n,m=struct.unpack_from('<ii',(res/'R164FinishPier.bytes').read_bytes())
print('Arrival mesh with 100 additional faces:',n+400,'vertices',m//3+200,'triangles')
print('PASS: 2 packs, 4 meshes, 16 tyre groups, 5 distinct source loops, 7 side positions')


import re
pad=bounds
if Path(__file__).with_name('arrival.csv').exists():
    import csv
    scene=(root.parent/'Scenes/RaceTest_NewTrack_2500.unity').read_text('utf-8-sig')
    props=dict(re.findall(r'target: \{fileID: 670763187569312800, [^\n]+\}\s*propertyPath: (m_Local(?:Rotation|Position)\.\w)\s*value: ([-\.0-9]+)',scene))
    origin=np.array([float(props['m_LocalPosition.'+a]) for a in 'xz'])
    y,w=[float(props['m_LocalRotation.'+a]) for a in 'yw']
    C,S=1-2*y*y,2*y*w
    def stand(x,z):
        return np.array([[C,-S],[S,C]])@(np.array([x,z])-origin)-np.array([529.534,3899])
    for item in [Path(__file__).with_name('arrival.csv')]:
        record=Path(item)
        with record.open(encoding='utf-8-sig') as inp:
            for line in csv.DictReader(inp):last=line
        active=7
        assert int(last['segment'])==6 and int(last['visible'])==(1<<active)-1
        print('Final measured positions relative to player bay in metres',record.name)
        driver=stand(float(last['x']),float(last['z']))
        print('player',driver.round(4))
        assert abs(driver[0])<1.64 and abs(driver[1])<2.25
        for j in range(active):
            loc=stand(float(last['x'+str(j)]),float(last['z'+str(j)]))
            print('opponent',j,loc.round(4),'error',round(np.linalg.norm(loc-pad[j]),4))
            assert np.linalg.norm(loc-pad[j])<.03 and abs(float(last['v'+str(j)]))<.1
