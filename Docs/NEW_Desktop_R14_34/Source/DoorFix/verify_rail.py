"""R14.34 moving 812 cap. Offline topology and projection tests in metres.
Replays the rounded panel dimensions. Existing donor geometry and contact
animation are outside this test. Run python -B verify_rail.py with NumPy.
"""
import numpy as np
def smooth(u):
    t=np.clip(u,0,1)
    return t*t*(3-2*t)
def rear(y):
    return -1.01+.17*np.clip(1-(y-.223)*2.25,0,1)+.048*np.clip((y-.844)/.206,0,1)
def mix(a,b,f):return a+(b-a)*f
v=[];f=[]
for i in range(25):
    u=i/24;end=smooth((u-.63)/.37)
    z=mix(-.977,-.627,u)
    inner=.708+.116*u-.017*u*u+.006*end
    top=.972-.059*u-.014*end
    outer=.866-.025*u
    low=.806+.015*u
    slope=.458-.19*u
    crest=top-(outer-inner)*slope-.013
    middle=mix(inner,outer,.57)
    shoulder=top-(middle-inner)*slope
    radius=min(.013,(outer-inner)*.22)
    pts=[(inner+.016,low+.012),(inner+.006,mix(low,top,.38)),(inner,top-.026),(inner,top-.011),
         (inner+.003,top-.005),(inner+.008,top-.004),(middle,shoulder-.004),
         (outer-radius,crest+.005),(outer-.002,crest),(outer,crest-.011),
         (outer-.004,low+.013),(outer-.012,low+.005)]
    for x,y in pts:v.append([-x,y,mix(rear(y)+.0036,z,smooth(5*u))])
    if i:
        for j in range(12):
            a,b=(i-1)*12+j,(i-1)*12+(j+1)%12
            f.extend([[a,b,a+12],[a+12,b,b+12]])
for k in range(2):
    o=k*288;centre=len(v);v.append(np.mean(v[o:o+12],axis=0))
    for j in range(12):
        a,b=o+j,o+(j+1)%12
        f.append([centre,a,b] if k else [centre,b,a])
v=np.array(v);f=np.array(f)
edge=np.vstack([f[:,[0,1]],f[:,[1,2]],f[:,[2,0]]])
a,b,c=v[f].transpose(1,0,2)
area=np.cross(b-a,c-a)
vol=(a*area).sum()/6
assert vol>0 and np.linalg.norm(area,axis=1).min()>1e-9
assert len(set(map(tuple,edge)))==len(edge)
assert set(map(tuple,edge))==set(map(tuple,edge[:,::-1]))
print('Cap vertices',len(v),'faces',len(f),'volume cm3',round(vol*1e6,2))
print('Minimum return to rear clip at sampled vertices, mm',round(np.min(v[:,2]-rear(v[:,1]))*1000,3))
assert np.min(v[:,2]-rear(v[:,1]))>.003
pivot=np.array([-.892,0,.304])
def spin(p,turn):
    s,c=np.sin(np.deg2rad(turn)),np.cos(np.deg2rad(turn))
    return (p-pivot)@np.array([[c,0,-s],[0,1,0],[s,0,c]])+pivot
for turn in range(64):
    moved=spin(v,turn)
    assert np.linalg.norm(spin(moved,-turn)-v,axis=1).max()<1e-12
def norm(v):return v/np.linalg.norm(v)
def project(p,entry):
    eye=np.array([-2.44,1.44,-1.83] if entry else [-2.,1.29,-1.71]);target=np.array([-.85,.66,-.18] if entry else [-.83,.59,-.45]);fov=54 if entry else 56
    front=norm(target-eye);right=norm(np.cross([0,1,0],front));up=np.cross(front,right)
    moved=spin(p,63)+[-.006969452,.05169989,.016266823]
    X,Y,D=((moved-eye)@np.stack([right,up,front],1)).T
    return np.c_[960+540/np.tan(np.deg2rad(fov/2))*X/D,540-540/np.tan(np.deg2rad(fov/2))*Y/D]
for entry in [False,True]:
    pts=project(v,entry)
    print('Entry' if entry else 'Door','upper lip pixels',pts[4:300:48].round(1).tolist())
    X,Y=pts.T
    p0,p1,p2=pts[f].transpose(1,0,2)
    ab=p1-p0;ac=p2-p0
    det=ab[:,0]*ac[:,1]-ab[:,1]*ac[:,0]
    samples=[(481,521),(508,522),(539,510)] if entry else [(104,440),(141,437),(179,426),(246,412)]
    for sample in samples:
        ax,ay=(sample-p0).T
        b=(ax*ac[:,1]-ay*ac[:,0])/det
        c=(ay*ab[:,0]-ax*ab[:,1])/det
        print(sample,'covered',bool(((b>=0)&(c>=0)&(b+c<=1)).any()))
