"""NEW R14.27. Read the embedded line and optional 5 Hz run log. Requires Python 3 and NumPy.
python verify.py PROJECT/Assets/NEW_R10/Resources/R164Line.bytes [run_track.csv[.gz] ...]
"""
import sys, struct, hashlib, re, csv, gzip
from pathlib import Path
import numpy as np
D=Path(__file__).resolve().parent
raw=Path(sys.argv[1]).read_bytes()
assert struct.unpack_from('<I',raw)[0]==0x34363152
src=np.frombuffer(raw,'<f4',offset=4).astype(float)
assert len(src)==11298*5+851*3 and np.isfinite(src).all()
line=src[:11298*5].reshape(-1,5);other=src[11298*5:].reshape(-1,3)
assert np.linalg.norm(other[0]-line[7338,:3])<.01 and np.linalg.norm(other[-1]-line[8188,:3])<.01
a=line[:,4]
assert np.max(abs(a))<.501 and np.max(abs(np.diff(a[612:])))<.025
print('route:',len(line),'alternate:',len(other),'steepest bank: %.2f degrees'%np.degrees(np.arcsin(max(abs(a)))))
print('cant sha256:',hashlib.sha256(a.astype('<f4').tobytes()).hexdigest())
print('course sha256:',hashlib.sha256(raw).hexdigest())
# Optional cross-check of the visible guard in the actual course FBX.
def bridge_edge(file):
    import zlib
    data=file.read_bytes()
    assert data.startswith(b'Kaydara FBX Binary')
    wide=struct.unpack_from('<I',data,23)[0]>=7500
    edges={}
    def node(k,geometry=b''):
        while True:
            end,count,size,n=struct.unpack_from('<QQQB' if wide else '<IIIB',data,k)
            if not end:return
            k+=25 if wide else 13
            name=data[k:k+n];k+=n
            if name==b'Geometry':
                geometry=data[k+14:k+14+struct.unpack_from('<I',data,k+10)[0]].split(b'\0')[0]
            if name==b'Vertices' and geometry in (b'Bridge_Deck',b'Bridge_Wall',b'Bridge_Fence'):
                num,compressed,length=struct.unpack_from('<III',data,k+1)
                a=data[k+13:k+13+length]
                v=np.frombuffer(zlib.decompress(a) if compressed else a,'<f8' if data[k]==100 else '<f4').reshape(-1,3)
                assert v.size==num
                q=v*np.array([-.01,.01,.01])-line[5410,:3]
                along=q@bridge_f
                lat=abs((q@bridge_r)[(along>100)&(along<2160)])
                edges[geometry]=float(lat.min())
                print('guard mesh',geometry.decode(),len(v),'vertices, inner offset %.3f m'%lat.min())
            if k+size<end:node(k+size,geometry)
            k=end
    node(27)
    return edges[b'Bridge_Wall']
bridge_f=line[6530,:3]-line[5410,:3]
bridge_f[1]=0
bridge_f/=np.linalg.norm(bridge_f)
bridge_r=np.cross([0,1,0],bridge_f)
fbx=Path(sys.argv[1]).resolve().parents[2]/'_Game/Environment/NewTrack/BridgeExt/FBX/bridge_preview.fbx'
wall=bridge_edge(fbx) if fbx.is_file() else None
def dot(a,b):return np.sum(a*b,axis=-1)
def norm(v):
    d=np.linalg.norm(v,axis=1,keepdims=True)
    # Ignore both zero movement and gate jumps. Interpolate headings
    # only for the auxiliary XY rectangle check, not the reported stations.
    t=np.arange(len(v));ok=(d[:,0]>.28)&(d[:,0]<22)
    if not np.any(ok):return np.tile([0.,1.],(len(v),1))
    q=v/np.maximum(d,.01)
    return np.column_stack([np.interp(t,t[ok],axis[ok]) for axis in q.T])
def hull(p,q,i,j,slot):
    f,g=norm(np.gradient(p,axis=0)),norm(np.gradient(q,axis=0))
    r,s=np.c_[-f[:,1],f[:,0]],np.c_[-g[:,1],g[:,0]]
    dims=[(2.382,1.065),(2.46,1.055),(2.247,1.05),(2.46,1.055),(2.247,1.05),(2.12,.91),(2.32,1.01),(2.382,1.065)]
    # Same conservative player half-extents as R166Traffic.
    if slot!=0:dims[7]=({9:2.12,10:2.32}.get(slot,2.52),1.12)
    l1,w1=dims[i];l2,w2=dims[j]
    def gap(t):
        return abs(dot(q-p,t))-l1*abs(dot(f,t))-l2*abs(dot(g,t))-w1*abs(dot(r,t))-w2*abs(dot(s,t))
    return np.maximum.reduce([gap(axis) for axis in (f,g,r,s)])
def surface(x,points,id,visible):
    # Compare recorded positions with the signed transverse road plane
    # before the final mesh blends in. Exclude the two portal mouths.
    valid=visible&(x>4)&(x<20080)&(abs(x-1224)>24)&(abs(x-18090)>150)
    if not np.any(valid):return
    u=x[valid]*.5
    t=line.copy()
    if id in [0,3,5]:t[7338:8189,:3]=other
    def point(y):
        return np.stack([np.interp(y,np.arange(len(t)),v) for v in t[:,:3].T],axis=1)
    f=point(u+1.5)-point(u-1.5)
    f/=np.maximum(1.e-10,np.linalg.norm(f,axis=1,keepdims=True))
    r=np.cross([0,1,0],f)
    r/=np.maximum(1.e-10,np.linalg.norm(r,axis=1,keepdims=True))
    n=np.cross(f,r)
    h=np.interp(u,np.arange(len(t)),t[:,4])/np.maximum(.2,n[:,1])
    right=r*np.sqrt(1-h*h)[:,None]+n*h[:,None]
    delta=points[valid]-point(u)
    error=abs(dot(np.cross(f,right),delta))
    print('car',id,'sampled road normal residual p99/max %.3f/%.3f m; lateral max %.3f m'%(np.percentile(error,99),max(error),max(abs(dot(right,delta)))))
def audit(filename):
    v=np.loadtxt(filename,skiprows=1,delimiter=',',ndmin=2)
    assert v.shape[1]>=45 and np.isfinite(v).all()
    seg,metres,rank,mask=v[:,1].astype(int),v[:,3],v[:,7].astype(int),v[:,8].astype(int)
    n=7 if mask.max()>31 else 5 if mask.max()>7 else 3
    pts=[v[:,16+3*i:19+3*i] for i in range(3)]+[v[:,29+3*i:32+3*i] for i in range(min(n-3,2))]+[v[:,39+3*i:42+3*i] for i in range(n-5)]+[v[:,4:7]]
    route=np.c_[v[:,10:13],v[:,25:27],v[:,35:37]][:,:n]
    speed=np.c_[v[:,13:16],v[:,27:29],v[:,37:39]][:,:n]
    before=v[:,2]==0
    tag=tags.get(Path(filename).name,Path(filename).name.split('_track.csv')[0])
    match=re.search(r'Car(\d+)',tag,re.I)
    slot=int(match[1]) if match else 0
    print('\n----',tag,'----')
    logfile=Path(filename).with_name(tag+'.log')
    if not logfile.is_file():logfile=logfile.with_suffix('.log.gz')
    if not logfile.is_file():logfile=D.parent.parent/"Reports"/(tag+".txt")
    if logfile.is_file():
        with (gzip.open if logfile.suffix=='.gz' else open)(logfile,'rt',encoding='utf-8',errors='replace') as f:entries=f.read().splitlines()
        for entry in entries:
            if entry.startswith('R167 CAR '):slot=int(entry.split()[2])
            if entry.startswith(('R167 PANEL ','R167 WAKE ')):continue
            if entry.startswith(('R167 ','R164 RESULT ','R162 TRIP ','R166 HIT ','R166 CUT ','R165 DATA ','ROUND BENCH ','R166 target')):
                print(entry)
    negatives=0;worst=999.;unstable=0;parked=0;gatecount=0
    print('Cars:',1+n,'player slot',slot,'stationary rows at countdown',int(sum(before)))
    if before.any():
        print('grid movement: max station range %.3f m, speed %.3f m/s, all enabled: %s'%(
            np.max(np.ptp(route[before],axis=0)),np.max(speed[before]),np.all(mask[before]==(1<<n)-1)))
    print(Path(filename).name,len(v),'records, player station %.1f .. %.1f, ranks'% (min(metres),max(metres)),np.unique(rank))
    gaps=route-metres[:,None]
    for k in np.unique(seg):
        rows=seg==k
        show=[int(np.sum(rows&((mask&(1<<i))>0))) for i in range(n)]
        near=np.any(np.abs(gaps[rows])<50,axis=1).mean()
        print('stage %d samples %d visible %s within_50m %.1f%% relative_at_exit %s'%(k,sum(rows),show,near*100,np.round(gaps[rows][-1],1).tolist()))
    # Track physical overtake candidates independently from the controller.
    # Use 5 m longitudinal clearance in both directions, ignore gate crossings.
    for i in range(n):
        for j in range(-1,n):
            if j==i:continue
            gap=route[:,i]-(metres if j<0 else route[:,j])
            crossings=np.flatnonzero((gap[:-1]<0)&(gap[1:]>=0))
            for k in crossings:
                if not 1400<route[k,i]<19200 or 14400<route[k,i]<16520:continue
                left=max(0,k-125);right=min(len(v),k+126)
                if np.any(np.abs(np.diff(gap[left:right]))>10):continue
                k0=np.flatnonzero(gap[left:k]<=-5.2)
                k1=np.flatnonzero(gap[k:right]>=5.2)
                if len(k0)==0 or len(k1)==0:continue
                begin=left+int(k0[-1]);end=k+int(k1[0])
                if np.any(gap[begin:k+1]>=0) or np.any(gap[k+1:end]<0):continue
                d=np.linalg.norm(pts[i][k]-pts[j][k])
                if d>8:continue
                print('observed pass %d over %d at s=%.2f, t=%.2f, centre %.2f, -5.2 to +5.2 took %.2f s'%(
                    i,j,route[k,i],v[k,2],d,v[end,2]-v[begin,2]))
    print('sample closest to the lip',gaps[np.argmin(abs(metres-21831.03))].round(2))
    for i in range(n):
        x=route[:,i];jump=np.diff(x)
        surface(x,pts[i],i,(mask&(1<<i))!=0)
        zone=(x>10920)&(x<13090)&((mask&(1<<i))!=0)
        if wall is not None and np.any(zone):
            side=np.max(abs((pts[i][zone]-line[5410,:3])@bridge_r))
            # Conservative dimensions and bounded yaw tangent including slip.
            print('car',i,'bridge max centre offset %.3f, visual wall reserve %.3f m'%(side,wall-side-1.065-2.46*(.12+.127)))
        local=(pts[i][-1]-line[9045,:3])
        b=np.deg2rad(-95.021377)
        local=local@np.array([[np.cos(b),0,np.sin(b)],[0,1,0],[-np.sin(b),0,np.cos(b)]])
        print('car',i,'last local',local.round(2).tolist(),'last m/s',speed[-1,i])
        bay=(529.534+[23,-23,-13.8,13.8,-23,23,-13.8][i],126.,3899. if i<4 else 3889.)
        parked+=int(np.linalg.norm(local-bay)<.025 and speed[-1,i]<.01)
        portals=((x[:-1]<=1218.1)&(x[1:]>=1235.9))|((x[:-1]<18058)&(x[1:]>18185))
        gatecount+=int(np.sum(portals))
        dt=np.diff(v[:,0])*.05
        accel=np.diff(speed[:,i])/np.maximum(.001,dt)
        use=(~portals)&(x[1:]>30)&(abs(x[1:]-1224)>45)&(abs(x[1:]-18090)>220)
        if np.any(use):
            sign=accel[(abs(accel)>3.5)&use]
            print('car',i,'sampled |acceleration| p95/p99 %.2f/%.2f m/s^2, strong sign changes %d'%(
                *np.percentile(abs(accel[use]),[95,99]),np.sum(np.diff(np.sign(sign))!=0)))
        # Distinguish expected hairpin braking from repeated pedal oscillation.
        moving=use&(x[1:]>1320)&(x[1:]<22094)
        ids=np.flatnonzero((abs(accel)>3.5)&moving)
        times=v[1:,0]*.05
        flips=ids[1:][(np.diff(np.sign(accel[ids]))!=0)&(np.diff(times[ids])<1.2)]
        unstable+=int(np.sum(np.diff(times[flips])<1.2))
        fast=flips[1:][np.diff(times[flips])<1.2]
        print('car',i,'quick reversals followed by another within 1.2s',len(fast),'at stations',x[fast].round(2).tolist())
        print('car',i,'portal count',sum(portals),'min step %.3f m, max ordinary step %.3f m'%(min(jump),max(jump[~portals])))
        for j in range(i+1,n+1):
            dr=np.linalg.norm(pts[i]-pts[j],axis=1)
            valid=((mask&(1<<i))!=0)&(abs(pts[i][:,1]-pts[j][:,1])<1.5)
            if j<n:valid&=(mask&(1<<j))!=0
            if not np.any(valid): continue
            mr=hull(pts[i][:,[0,2]],pts[j][:,[0,2]],i,7 if j==n else j,slot)
            if i==0 and j==3 and n>=5:
                bridge=valid&(metres>=10920)&(metres<=12970)
                if np.any(bridge):
                    k=np.argmin(np.where(bridge,mr,np.inf))
                    print('bridge 12/81: min centre %.3f m, box margin %.3f m at player %.2f'%(
                        dr[bridge].min(),mr[k],metres[k]))
                sea=valid&(route[:,0]>=14500)&(route[:,0]<=17895)&(route[:,3]>=14500)&(route[:,3]<=17895)
                if np.any(sea):
                    k=np.argmin(np.where(sea,mr,np.inf))
                    print('reef 12/81: min centre %.3f m, box margin %.3f m at s0 %.2f, s3 %.2f'%(
                        dr[sea].min(),mr[k],route[k,0],route[k,3]))
            at=np.argmin(np.where(valid,mr,np.inf))
            worst=min(worst,float(mr[at]))
            negatives+=int(np.sum(valid&(mr<0)))
            if mr[at]<0:
                rows=valid&(mr<0)
                if alerts:
                    for k in np.flatnonzero(rows):
                        fields=[tag,slot,int(v[k,0]),metres[k],i,7 if j==n else j,mr[k]]
                        for ix in (i,j):
                            xy=pts[ix][:,[0,2]]
                            fields.extend(xy[k]);fields.extend(norm(np.gradient(xy,axis=0))[k])
                        alerts.writerow(fields)
                print('WARNING',i,j,int(rows.sum()),'negative projected margins, first and last player stations',metres[rows][0],metres[rows][-1])
            print('pair %s/%s centre %.3f m, projected box margin %.3f m at player %.1f m'%(i,j,dr[valid].min(),mr[at],metres[at]))
    print('SUMMARY',tag,'opponents',n,'gates',gatecount,'stationary_in_final_5Hz_sample',parked,'oscillations',unstable,'negative pair samples',negatives,'worst margin %.3f m'%worst)
alerts=None
if '--alerts' in sys.argv:
    i=sys.argv.index('--alerts')
    out=open(sys.argv[i+1],'w',encoding='utf8',newline='')
    del sys.argv[i:i+2]
    alerts=csv.writer(out,lineterminator='\n')
    alerts.writerow('test slot tick metres i j margin x1 z1 fx1 fz1 x2 z2 fx2 fz2'.split())
tags={'Track0.csv':'ShipRun167EasyPark','Track1.csv':'ShipRun167Park','Track2.csv':'ShipRun167ProPark'}
if sys.argv[2:]==['--archive']:
    files=sorted((D.parent.parent/'QA').glob('*_track.csv*'))
    files.extend(D.parent.parent/'Reports'/name for name in tags)
    files.sort(key=lambda f:tags.get(f.name,f.name.split('_track.csv')[0]))
    assert len(files)==22, 'Expected 19 compressed tracks under QA and three course tracks under Reports'
else: files=sys.argv[2:]
for f in files:audit(f)
if alerts:out.close()
