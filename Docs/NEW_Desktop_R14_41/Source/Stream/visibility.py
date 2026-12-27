"""Compare R14.40 and R14.41 tile decisions along recorded paths. NumPy.
Usage: python -B visibility.py <Assets> <R14.40 VRwork/R14>"""
import sys,struct,csv
from pathlib import Path
import numpy as np
resources=Path(sys.argv[1])/'NEW_R10/Resources'
folder=Path(sys.argv[2])
chunks=[]
for source in ('R10Places','R160Highlands'):
    data=(resources/(source+'.bytes')).read_bytes()
    i=0
    while i<len(data):
        k,v,t=struct.unpack_from('<iii',data,i);i+=12
        verts=np.frombuffer(data,'<f4',count=7*v,offset=i).reshape(v,7)[:,:3]
        i+=28*v+4*t
        chunks.append((k,verts.min(axis=0),verts.max(axis=0)))
    assert i==len(data)
assert len(chunks)==365
k=np.array([a[0] for a in chunks])
lo=np.stack([a[1] for a in chunks]);hi=np.stack([a[2] for a in chunks])
F=np.float32
c=.5*(hi+lo)
sq=lambda v:np.sum(v*v,axis=-1)
reach=np.sqrt(sq((hi-lo)*F(.5)))
box=(k>=9)&(k<=12)
harbor=(k==2)|(k==3)
far=np.select([k==8,k==5,k==6,k==7,k==0],[930,181,298,234,212],default=520).astype('f4')
def ranges(tier):
    lim=0 if tier==0 else 1 if tier==1 else 2
    boxes=np.select([k==9,k==10,k==11],[(230,340,465)[lim],(145,219,322)[lim],(674,890,1120)[lim]],default=(93,147,214)[lim])
    return np.where(box,boxes,reach+far*F(.72 if tier==0 else 1)).astype('f4')
radii=[ranges(t) for t in range(4)]
hyster=(k>=5).astype('f4')*16
def check(points,stages,station,tiers,label):
    state=np.zeros(len(k),dtype=bool)
    key=None
    tests=refreshes=flips=0
    sets=[]
    for i,pos in enumerate(points):
        tier=tiers[i];inn=stages[i]==6
        r=radii[tier]
        delta=sq(c-pos)
        reload=key!=(tier,inn) or sq(pos-anchor)>=36**2
        if reload:
            refreshes+=1
            key=(tier,inn);anchor=pos
            span=r+np.where(box,reach,F(0))+37
            active=state|harbor|((not inn)&(delta<=span*span))
            count=active.sum()
            checks=np.count_nonzero(active&box) if not inn else 0
        closest=np.maximum(np.maximum(pos-hi,lo-pos),F(0))
        distance=np.where(box,sq(closest),delta)
        expected=harbor if inn else ((~harbor)&(distance<(r+hyster*state)**2))
        assert not np.any((expected!=state)&~active),(label,i,points[i])
        flips+=np.count_nonzero(expected!=state)
        state=expected
        tests+=1
        sets.append([count,checks,reload,int(not inn)*int(box.sum())])
    sets=np.array(sets)
    tags=(('all',np.ones(tests,dtype=bool)),('city',(stages==0)&(station<=180)),
          ('hill',(stages==1)&(station>=4490)&(station<=4590)))
    for tag,mask in tags:
        if not mask.any():continue
        total=int(mask.sum())
        rows.append([label,tag,total,total*len(k),*sets[mask].sum(axis=0),0])
rows=[]
for name in ('Night','Dry','Wild','RetryWild','RetryDry','RetryNight'):
    base='Perf180New'+name
    with (folder/(base+'.csv')).open() as f: metres={int(r['tick']):int(r['metres']) for r in csv.DictReader(f)}
    track=np.loadtxt(folder/(base+'_track.csv'),delimiter=',',skiprows=1,usecols=(0,1,4,5,6))
    pos=track[:,2:].astype('f4')
    stage=track[:,1].astype('i4')
    station=np.array([metres[int(i)] if i>=120 else 999 for i in track[:,0]])
    levels=np.ones(len(track),dtype=int)
    check(pos,stage,station,levels,name)
    if name=='Night':
        for t in (0,2,3):check(pos,stage,station,levels*t,'tier'+str(t))
        check(pos[::-1],stage[::-1],station[::-1],(np.arange(len(track))//17)%4,'reverse_switch')
# Sweep back and forth across every source threshold, including exact and
# near-exact ties. Force large teleports and harbour cutovers in both directions.
for level in range(4):
    pts=[]
    for i,r in enumerate(radii[level]):
        edge=c[i]+np.array([r+(hi[i,0]-c[i,0] if box[i] else 0),0,0],dtype='f4')
        for x in (40,4,.001,0,-.001,-18,0,14,15.99,16,16.01,45):
            pts.append(edge+np.array([x,0,0],dtype='f4'))
    cnt=np.arange(len(pts))
    check(pts,np.where(cnt%127<2,6,0),cnt*0+999,np.full(len(pts),level),'ties'+str(level))
with (Path(__file__).parent/'Visibility181.csv').open('w',encoding='utf8',newline='') as f:
    w=csv.writer(f,lineterminator='\n')
    w.writerow(['case','segment','samples','old_tests','shortlist_visits','box_distances','refreshes','old_box_checks','mismatches']);w.writerows(rows)
for seg in ('all','city','hill'):
    vals=np.array([r[2:] for r in rows if r[1]==seg and r[0] in ('Night','Dry','Wild','RetryWild','RetryDry','RetryNight')])
    print(seg,vals.sum(axis=0),'mean shortlist',vals[:,2].sum()/vals[:,0].sum(),'old box distance checks',vals[:,-2].sum())
print('total',np.array([r[2:] for r in rows if r[1]=='all']).sum(axis=0))
print('tile count',len(k),'native renderer enabled reads per old loop',len(k)+(k>=5).sum())
