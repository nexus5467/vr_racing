"""Verify R162Pack and the highland road merge envelope. Optionally audit pace.csv[.gz]."""
import csv,gzip,sys,struct,json,hashlib,collections
from pathlib import Path
import numpy as np
root=Path(__file__).resolve().parent
if len(sys.argv)<2: raise SystemExit('python verify.py PROJECT/Assets/NEW_R10/Resources [pace.csv[.gz]]')
raw=(Path(sys.argv[1])/'R162Pack.bytes').read_bytes()
spec=json.loads((root/'proxy.json').read_text())
assert hashlib.sha256(raw).hexdigest()==spec[-1]['sha256']
for level in spec[:-1]:
    n,m=struct.unpack_from('<ii',raw)
    v=np.frombuffer(raw,'<f4',7*n,8).reshape(-1,7)
    f=np.frombuffer(raw,'<i4',m,8+28*n).reshape(-1,3)
    raw=raw[8+28*n+4*m:]
    assert n==level['vertices']<65535 and m==level['triangles']*3
    assert f.min()>=0 and f.max()<n and np.isfinite(v).all()
    assert np.ptp(v[f,6],axis=1).max()==0
    assert np.min(np.linalg.norm(v[:,3:6],axis=1))>.98
    assert set(range(10,18)).issubset(set(v[:,6]))
    print('LOD',level['lod'],n,'vertices',m//3,'triangles, all tyre and rim tags present')
assert not raw
def ramp(z,a,b):
    t=np.clip((z-a)/(b-a),0,1)
    return t*t*(3-2*t)
def path(z):return 23*(ramp(z,2855,3050)-ramp(z,3130,3320))
def outer(z):
    # Later (left) opening is more conservative than the right.
    return 11+np.maximum(0,path(z)-5)*(ramp(z,2901.75,2948.75)-ramp(z,3229.3757,3277.3757))
z=np.linspace(2855,3320,46501)
r=path(z)+7.6-4.7*(ramp(z,2855,2920)-ramp(z,3260,3320))+.89*(ramp(z,2943,2998)-ramp(z,3205,3242))
clearance=outer(z)-r-.33
print('Both outer alignments, 1 cm steps, 0.33 m evasive allowance: min centre to nominal rail %.3f m'%min(clearance))
assert min(clearance)>1.8
if len(sys.argv)<3:sys.exit()
def box_margin(p,q):
    # Approximate yaw using the sample secant. At rest use the deck heading.
    def axis(v):
        d=np.gradient(v,axis=0)
        n=np.linalg.norm(d,axis=1,keepdims=True)
        return np.where(n<.01,[0.,1.],d/np.maximum(n,.01))
    f,g=axis(p),axis(q)
    h,k=np.c_[-f[:,1],f[:,0]],np.c_[-g[:,1],g[:,0]]
    def dot(a,b):return abs((a*b).sum(axis=1))
    def margin(a):return dot(q-p,a)-2.39*(dot(a,f)+dot(a,g))-1.07*(dot(a,h)+dot(a,k))
    return float(np.max([margin(a) for a in (f,g,h,k)],axis=0).min())
rows=collections.defaultdict(list)
with (gzip.open if sys.argv[2].endswith('.gz') else open)(sys.argv[2],'rt',encoding='utf-8-sig') as file:
    for a in csv.DictReader(file):
        rows[a['case'],int(a['slot']),int(a['index'])].append([float(a[k])for k in 'frame z x other_z other_x gap line'.split()]+[a['air']=='True' and a['flying']=='True'])
cases=collections.defaultdict(list)
for (case,slot,index),track in rows.items():
    frame,p,x,z,r,gap,side,air=np.array(track).T
    a=np.clip((2945-z)/90,0,1)
    centre=529.53394-a**3*(.212759+a*(7.298288-2.861115*a))
    block=(z>=2855)&(z<=3320)&(side!=0)
    rail=np.min((outer(z)-side*(r-centre))[block],initial=100.)
    # Same reference rectangle on both cars. The real twelve player models vary.
    box=box_margin(np.c_[x,p],np.c_[r,z])
    cases[case,slot].append((int(side[-1]),float(min(gap)),int(sum(air)),float(np.min(np.diff(z))),float(rail),box))
print('case,slot,lanes_by_index,nearest_m,paired_samples,min_delta_z_m,min_centre_to_outer_rail_m,box_model_margin_m')
for (case,slot),cars in cases.items():
    line,g,air,dz,wall,box=zip(*cars)
    print('%s,%d,%s,%.3f,%d,%.3f,%.3f,%.3f'%(case,slot,'/'.join(map(str,line)),min(g),sum(air),min(dz),min(wall),min(box)))
