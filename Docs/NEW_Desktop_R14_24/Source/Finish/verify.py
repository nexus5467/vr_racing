"""Check the real Road_0001 projection and the arrival geometry. Python + NumPy."""
from pathlib import Path
import sys,re,hashlib,struct
import numpy as np
if not __debug__:sys.exit('Enable Python assertions.')
assets=Path(sys.argv[1])
raw=(assets/'NEW_R06/Geometry/Road.asset').read_text('utf-8-sig')
v=np.frombuffer(bytes.fromhex(re.search('_typelessdata: ([0-9a-fA-F]+)',raw)[1]),'<f4').reshape(-1,6)[:,:3]
t=np.frombuffer(bytes.fromhex(re.search('m_IndexBuffer: ([0-9a-fA-F]+)',raw)[1]),'<i4' if 'm_IndexFormat: 1' in raw else '<u2').reshape(-1,3)
assert len(v)==13508
a=v[t]
finish=v[12000:12002]
assert np.max(np.abs(finish-np.array([[518.534,126,3345.376],[540.534,126,3345.376]])))<.001
print('Road_0001 finish centre',finish.mean(0).round(4))
print('Last eight vertices of the actual finish apron:')
print(v[-8:].round(4))
# Locate carriageway triangles beneath a 5.6 m wide central path and
# across a 9.6 x 12.8 metre envelope around the receiving bay.
a=a[(a[:,:,1].min(1)>125.99)&(a[:,:,2].max(1)>3344)]
a=a[:,:,[0,2]].astype(float)
base=a[:,0];u=a[:,1]-base;v=a[:,2]-base
def cross(p,q):return p[...,0]*q[...,1]-p[...,1]*q[...,0]
area=cross(u,v)
good=abs(area)>1e-9
u,v,base,area=u[good],v[good],base[good],area[good]
def surface(x,z):
    samples=np.stack(np.meshgrid(x+529.534,z),axis=-1).reshape(-1,2)
    for k in range(0,len(samples),96):
        q=samples[k:k+96,None]-base
        s=cross(q,v)/area;r=cross(u,q)/area
        assert ((s>=-1e-6)&(r>=-1e-6)&(s+r<=1.000001)).any(1).all()
    return len(samples)
print('supported path and bay samples',surface(np.linspace(-2.8,2.8,5),np.linspace(3345.376,3899,1110)),surface(np.linspace(-4.8,4.8,21),np.linspace(3892.6,3905.4,30)))
source=assets/'NEW_R10/Resources/R164FinishPier.bytes'
payload=source.read_bytes()
if len(sys.argv)>2:assert Path(sys.argv[2]).read_bytes()==payload
print('pier sha256',hashlib.sha256(payload).hexdigest())
n,count=struct.unpack_from('<ii',payload)
v=np.frombuffer(payload,'<f4',count=7*n,offset=8).reshape(-1,7)
t=np.frombuffer(payload,'<i4',count=count,offset=8+28*n).reshape(-1,3)
assert len(payload)==8+n*28+count*4 and n<65536 and t.min()>=0 and t.max()<n
assert np.allclose(np.linalg.norm(v[:,3:6],axis=1),1) and np.isfinite(v).all()
q=v[t,:3];a,b,c=q.transpose(1,0,2)
assert np.linalg.norm(np.cross(b-a,c-a),axis=1).min()>1e-7
assert not ((q[:,:,2].min(1)<18)&(q[:,:,1].max(1)>.09)&(q[:,:,1].min(1)<3.6)&(q[:,:,0].max(1)>-10)&(q[:,:,0].min(1)<10)).any()
# Arrival floor is lowered in the vertex stage to keep tyre contact shadows visible.
shader=(assets/'NEW_R10/Resources/R164Finish.shader').read_text('utf-8-sig')
assert 'i.p.y*=.31' in shader and 'i.p.x*=.978' in shader
pad=v[np.floor(v[:,6])==8,:3].copy()
pad[:,1]*=.31
assert 0<pad[:,1].min()<pad[:,1].max()<.019
print('v2 pad top (m)',round(float(pad[:,1].max()),6),'contact layer (m)',.019)
print('single mesh',n,'vertices',len(t),'faces. 20 m central envelope clear, road paint below 9 cm.')
if len(sys.argv)>3:
    from csv import DictReader
    folder=Path(sys.argv[3])
    with (folder/'case.csv').open(encoding='utf-8-sig') as f:rows=list(DictReader(f))
    assert [int(row['slot']) for row in rows]==list(range(12))
    for row in rows:
        assert row['result']==row['showcase']==row['restore']=='True'
        assert row['crossings']==row['parkings']==row['bay']=='1'
        assert abs(float(row['stop_dx']))<1.64 and abs(float(row['stop_dz']))<2.25
        assert float(row['stop_kmh'])<1.32 and float(row['hold_seconds'])>=.87
        for key in ('bay','show'):
            assert (folder/(key+row['slot'].zfill(2)+'.jpg')).stat().st_size>4000
    for k in ['seconds','stop_dx','stop_dz','stop_kmh','hold_seconds']:
        a=np.array([float(row[k]) for row in rows])
        print(k,'min',a.min(),'max',a.max())
    for slot in [0,1,5,9,11]:
        for name in ['drive','enter','seat']:
            assert (folder/(name+str(slot).zfill(2)+'.jpg')).stat().st_size>4000
    print('15 cockpit frames found')
    print('Twelve bay arrivals, handbrakes and view switches verified.')
