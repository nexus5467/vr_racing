"""R14.17 812 body and light assemblies, offline Python 3 + numpy + scipy.
Usage: python body157.py original_R14_16_resources_directory output_directory
Input files: R10Kit.bytes, R152FrontOptics.bytes, R152TailFit.bytes.
Only the 812 changes. R152 is in stand space. R10Kit is in chassis space.
"""
from pathlib import Path
from hashlib import sha256
import struct,argparse,zlib
import numpy as np
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components
from scipy.interpolate import PchipInterpolator
OFFSET=np.array([-6.969452,51.69989,16.266823])
X,Y,Z=np.eye(3)
def dot(a,b):return (a*b).sum(-1)
def length(a):return np.sqrt(dot(a,a))
def unit(a):return a/np.maximum(length(a)[...,None],1e-15)
def ramp(x,a,b):
    t=((x-a)/(b-a)).clip(0,1)
    return t*t*(3-2*t)
def faces(p,t):return np.cross(p[t[:,1]]-p[t[:,0]],p[t[:,2]]-p[t[:,0]])
def labels(t,count):
    return connected_components(coo_matrix((np.ones(t.size),(t.ravel(),np.roll(t,-1,axis=1).ravel())),shape=(count,count)),directed=False)[1]
def read(d):
    n,m=struct.unpack_from('<ii',d)
    a=np.frombuffer(d,'<f4',n*7,8).reshape(-1,7).astype(float)
    t=np.frombuffer(d,'<i4',m,8+n*28).reshape(-1,3).copy()
    return a,t,d[8+n*28+4*m:]
def pack(a,t):
    assert len(a)<65536 and t.size<400000 and np.isfinite(a).all() and t.min()>=0 and t.max()<len(a)
    assert abs(length(a[:,3:6])-1).max()<2e-5
    return struct.pack('<ii',len(a),t.size)+a.astype('<f4').tobytes()+t.astype('<i4').tobytes()
def trim(a,t):
    idx,i=np.unique(t,return_inverse=True)
    return pack(a[idx],i.reshape(-1,3))
def section(p):
    y,z=p[:,1]-.3319,p[:,2]+1.3535
    return np.hypot(y,z),np.arctan2(z,y)

def split(a,t):
    # Split only selected shared edges, preserving winding and split normals.
    p=a[:,:3]
    edge=np.stack([t,np.roll(t,-1,1)],2).reshape(-1,2)
    e,k=np.unique(np.sort(edge,1),axis=0,return_inverse=True)
    i,j=e.T
    center=.5*(p[i]+p[j])
    r,ang=section(center)
    dist=length(p[i]-p[j])
    yaw=abs(section(p[i])[1]-section(p[j])[1])
    select=(r>.345)&(r<.445)&(abs(center[:,0])>.878)&(abs(ang)<1.79)&(dist>.020)&(yaw>.076)
    v=a[e[select]].mean(1)
    v[:,3:6]=unit(v[:,3:6])
    tag=np.full(len(e),-1)
    tag[select]=len(a)+np.arange(len(v))
    ids=tag[k.ravel()].reshape(-1,3);out=[]
    for z in range(8):
        keep=((ids>=0)@[1,2,4])==z
        if not np.any(keep):continue
        if z==0:out.append(t[keep]);continue
        rot={1:0,2:1,4:2,3:0,6:1,5:2,7:0}[z]
        u,v0,w=np.roll(t[keep],-rot,axis=1).T;A,B,C=np.roll(ids[keep],-rot,axis=1).T
        if z==7:out.extend([np.c_[u,A,C],np.c_[A,v0,B],np.c_[C,B,w],np.c_[A,B,C]])
        elif z in (1,2,4):out.extend([np.c_[u,A,w],np.c_[A,v0,w]])
        else:out.extend([np.c_[u,A,w],np.c_[v0,B,A],np.c_[A,B,w]])
    return np.vstack([a,v]),np.vstack(out)

def shoulder(p):
    # Coax the 19 mm shelf below the belt into a rising tangent. Preserve
    # lateral dimensions, glass mount, door hinge and shader cut coordinates.
    x,y,z=p.T
    shift=(x>0)*.016
    u=abs(x)-.892-.017*(x>0)
    mid=.831-.097*(z+shift-.291)
    return -.00285*np.tanh(u/.011)*ramp(abs(u),.043,.019)*ramp(abs(y-mid),.038,.012)*ramp(z+shift,.102,.23)*ramp(z+shift,.435,.344)
def shell(a,t):
    ref=a.copy()
    for k in range(4):a,t=split(a,t)
    p=a[:,:3].copy();n=a[:,3:6].copy()
    lab=labels(t,len(p))
    _,m=np.unique(p,axis=0,return_inverse=True);m=m.ravel()
    r,q=section(p)
    delta=np.zeros_like(p)
    for side,main,fold in [(-1,[2,5],[4,6]),(1,[149,210],[197,237])]:
        sel=np.isin(lab,main)&np.isin(m,m[np.isin(lab,fold)])
        ids=np.flatnonzero(sel)
        # Exclude duplicate samples at the bumper fold. Follow each
        # handed perimeter independently in the measured axle frame.
        ids=ids[q[ids].argsort()]
        ids=ids[np.r_[True,np.diff(q[ids])>.00025]]
        assert len(ids)>36
        ok=(abs(q)<1.85)&(p[:,0]*side>.725)&(r<.583)
        u=q[ok]
        old=np.interp(u,q[ids],r[ids])
        target=.405+.0035*np.sin(u)**2
        fall=ramp(abs(u),1.841,1.43)*ramp(p[ok,0]*side,.727,.857)*ramp(r[ok]-old,.132,.003)
        delta[ok,1:]=((target-old)*fall)[:,None]*np.c_[np.cos(u),np.sin(u)]
        print('rear arch',side,len(ids),'rim samples')
    change=shoulder(p)
    delta[:,1]+=change
    grad=np.column_stack([(shoulder(p+axis*.00001)-shoulder(p-axis*.00001))/.00002 for axis in np.eye(3)])
    normal=unit(n-grad*(n[:,1]/(1+grad[:,1]))[:,None])
    # Keep all copies of a shared position coincident if a compressed
    # corner requires a smaller displacement.
    raw=faces(p,t)
    for j in range(40):
        dst=(p+delta).astype('<f4').astype(float)
        area=faces(dst,t)
        bad=(dot(raw,area)<.12*dot(raw,raw))|(dot(area,normal[t].mean(1))<1e-12)
        if not bad.any():break
        hits=np.isin(m,m[t[bad].ravel()])
        delta[hits]*=.62
        normal[hits]=unit(.62*normal[hits]+.38*n[hits])
    print('shell',len(a),len(t),'step mm',abs(change).max()*1000,'arch max mm',length(delta).max()*1000,'bad',sum(bad))
    print('old negative',sum(dot(raw,n[t].mean(1))<0))
    print('step points',sum(abs(change)>.00001),'signed normal min',dot(area,normal[t].mean(1)).min())
    print('ring error')
    for side,main,fold in [(-1,[2,5],[4,6]),(1,[149,210],[197,237])]:
        ids=np.flatnonzero(np.isin(lab,main)&np.isin(m,m[np.isin(lab,fold)])&(abs(q)<1.43))
        target=.405+.0035*np.sin(q[ids])**2
        print(side,np.percentile(abs(r[ids]-target)*1000,[50,90,100]),np.percentile(abs(section(dst)[0][ids]-target)*1000,[50,90,100]))
    a[:,:3]=dst;a[:,3:6]=normal
    return pack(a,t)


def front_liner(a,t):
    # Keep the outer dark billet, moulded light pockets and cooling fins.
    # Remove the old double projector under the new bowl, by island.
    v,m=np.unique(a[:,:3].round(6),axis=0,return_inverse=True)
    u=m.ravel()[t]
    lab=labels(u,len(v))[u[:,0]]
    remove=np.zeros(len(t),bool)
    for side in (-1,1):
        c=np.array([24+side*730,649,1906-7*side])
        axis=unit(np.array([.163*side,.151,1]))
        p=v*1000-c; h=p@axis;r=length(p-axis*h[:,None])
        ok=(r<53)&(h>-14)&(h<16)
        nonlocal_groups=np.unique(lab[~ok[u].all(1)])
        remove|=~np.isin(lab,nonlocal_groups)
    print('retired nested front projector triangles',sum(remove))
    assert remove.sum()>9000
    return trim(a,t[~remove])

def tail_liner(a,t):
    # Only the common lamp carrier and the warm alloy outer seal remain.
    # The four optics and the inner return now live in the signalling mesh.
    keep=np.isin(a[t[:,0],6],[0,12])
    # The centre cap was a separate opaque black plug in the same
    # material as the bezel. It sits 12 mm proud and masks the pupil.
    for s in (-1,1):
        for outer in (False,True):
            pts=a[(a[:,6]==10)&(a[:,0]*s>0)&((abs(a[:,0])>.63)==outer),:3]*1000
            c=(pts.min(0)+pts.max(0))*.5
            cap=(a[t[:,0],6]==0)&(length(a[t,:3]*1000-c).max(1)<35)
            assert cap.sum()==124
            keep[cap]=False
    print('retired old rear reflector triangles',sum(~keep))
    return trim(a,t[keep])

class Optic:
    def __init__(self,front):
        self.front=front
        self.points=[];self.t=[]
    def add(self,v):
        start=len(self.points)
        self.points.extend(v)
        return np.arange(start,start+len(v))
    def band(self,a,b,loop=True):
        u,v=np.roll(a,-1),np.roll(b,-1)
        if not loop:a,b,u,v=[x[:-1] for x in (a,b,u,v)]
        self.t.extend(np.vstack([np.c_[a,u,b],np.c_[b,u,v]]))
    def basis(self,center,axis):
        self.c=center+OFFSET
        self.z=axis
        self.x=unit(np.cross(Y,axis))
        self.y=np.cross(axis,self.x)
    def points_at(self,xy,z,style,level):
        p=self.c+xy[:,0:1]*self.x+xy[:,1:2]*self.y+np.broadcast_to(z,(len(xy),))[:,None]*self.z
        if self.front:
            q=xy/26
            q=q/np.maximum(1,length(q)[:,None])
            v=np.c_[p,q,np.full(len(p),style)]
        else:
            v=np.c_[p*.001,np.full(len(p),style),np.broadcast_to(level,(len(p),))]
        return self.add(v)
    def lathe(self,kind,profile,steps=48):
        theta=np.arange(steps)*(2*np.pi/steps)
        uv=np.c_[np.cos(theta),np.sin(theta)]
        old=None
        for r,z,level in profile:
            if r==0:
                idx=self.points_at(np.zeros((1,2)),z,kind,level)[0]
                self.t.extend(np.c_[old,np.roll(old,-1),np.full(steps,idx)])
                break
            cur=self.points_at(r*uv,z,kind,level)
            if old is not None:self.band(old,cur)
            old=cur
    def cells(self,kind,count,profile,fill=.82,phase=0):
        # Each sector has a raised lip, two prismatic returns and a die.
        for j in range(count):
            base=(2*np.pi/count)*(j+phase)
            old=None
            for r,z,scale,level in profile:
                th=base+np.array([-.5,0,.5])*(2*np.pi/count)*fill*scale
                cur=self.points_at(r*np.c_[np.cos(th),np.sin(th)],z,kind,level)
                if old is not None:self.band(old,cur,False)
                old=cur
    def encode(self):
        a=np.array(self.points)
        t=np.array(self.t)
        if self.front:
            a[:,:3]=np.round(a[:,:3]*10)
            a[:,3:5]=np.round(a[:,3:5]*127)
            assert np.max(abs(a[:,:3]))<32767
            raw=b''.join(struct.pack('<hhhbbB',*row) for row in a.astype(int))
        else:
            raw=a.astype('<f4').tobytes()
        ok=length(faces(a[:,:3],t))>1e-12
        assert ok.all() and len(a)<65536 and t.size<300000 and t.max()<len(a)
        assert np.ptp(a[t,5 if self.front else 3],axis=1).max()==0
        return struct.pack('<ii',len(a),t.size)+raw+t.astype('<u2').tobytes()

def records(data,front):
    if front:data=zlib.decompress(data,-15)
    offset=4 if front else 0
    out=[]
    for k in range(12):
        n,m=struct.unpack_from('<ii',data,offset)
        end=offset+8+n*(9 if front else 20)+m*2
        out.append(data[offset:end])
        offset=end
    assert len(data)==offset
    return out

def front(data):
    old=records(data,True)
    n,m=struct.unpack_from('<ii',old[0])
    a=np.array(list(struct.iter_unpack('<hhhbbB',old[0][8:8+9*n])),float)
    t=np.frombuffer(old[0],'<u2',m,8+9*n).reshape(-1,3)
    # Preserve the cover-fit sweeps, but cut the temporary R152 flat eye.
    keep=(a[t,3:5]==0).all((1,2))
    idx,tr=np.unique(t[keep],return_inverse=True)
    a=a[idx];a[:,:3]/=10;a[:,3:5]/=127
    a[:,5]=np.select([a[:,5]==1,a[:,5]==4,a[:,5]==5],[13,14,15],default=a[:,5])
    lamp=Optic(True)
    lamp.add(a);lamp.t.extend(tr.reshape(-1,3))
    for s in (-1,1):
        lamp.basis(np.array([24+s*730,649,1906-7*s]),unit(np.array([s*.163,.151,1])))
        # Recessed stepped barrel, spun aluminium bevel and two light guides.
        lamp.lathe(8,[(52,-17,0),(51,-4,0),(50,.7,0),(48,1,0)],64)
        lamp.lathe(9,[(48,1,0),(47,2.5,0),(45,2.8,0),(44,2,0)],64)
        lamp.lathe(8,[(44,2,0),(43,-2,0),(41,-1,0),(40,2,0)],64)
        lamp.lathe(12,[(40,2,0),(39,3,0),(37.2,3,0),(36,1,0)],64)
        lamp.lathe(10,[(36,1,0),(33,-4,0),(30,-9,0),(27,-11,0)],48)
        lamp.cells(9,24,[(35.7,1,1,0),(33,-3,1,0),(29,-8,1,0),(27,-9,.89,0)],.67)
        lamp.cells(13,12,[(47,3,.9,0),(45.2,3.2,1,0)],.39)
        lamp.lathe(8,[(27,-11,0),(27,1,0),(26,3,0)])
        lamp.lathe(9,[(26,3,0),(25.2,4.7,0),(24.4,4.7,0),(23.6,3.2,0)])
        lamp.lathe(11,[(23.6,3.2,0),(22,8,0),(18,12,0),(13,14.6,0),(7,16.1,0),(0,16.7,0)])
    # The 812 cover wraps tightly at its upper and outboard corners.
    # Recess the yoke there; the central lens and pupil stay spherical.
    p=np.array(lamp.points)
    for s in (-1,1):
        lamp.basis(np.array([24+s*730,649,1906-7*s]),unit(np.array([s*.163,.151,1])))
        idx=(p[:,0]*s>0)&(np.arange(len(p))>=len(a))
        d=p[idx,:3]-lamp.c
        x=d@lamp.x;y=d@lamp.y
        r=np.hypot(x,y)
        rim=ramp(r,31,47)
        retreat=(5.9*ramp(.63*s*x+.78*y,22,43)+11.8*ramp(y,19,43))*rim
        pinch=.76*np.maximum(0,r-45)*ramp(.67*s*x-.74*y,26,43)
        p[idx,:3]-=retreat[:,None]*lamp.z+pinch[:,None]*unit(x[:,None]*lamp.x+y[:,None]*lamp.y)
    lamp.points=p
    body=lamp.encode()
    blob=zlib.compress(struct.pack('<i',12)+body+b''.join(old[1:]),9,wbits=-15)
    assert records(blob,True)[1:]==old[1:]
    print('front lights',m//3,'->',len(lamp.t))
    return blob

def rear(data,kit):
    old=records(data,False)
    a,t=kit
    lamp=Optic(False)
    for s in (-1,1):
        for outer in (False,True):
            tag=(a[:,6]==10)&(a[:,0]*s>0)&((abs(a[:,0])>.63)==outer)
            pts=a[tag,:3]*1000
            axis=unit(np.array([s*.423,0,-.906]))
            center=(pts.min(0)+pts.max(0))*.5-axis*12
            lamp.basis(center,axis)
            # Deep ruby cup and a satin lip behind the original pressed trim.
            lamp.lathe(4,[(66.1,3,.19),(65,6,.41),(64,7.6,.55),(62,8,.24)])
            lamp.lathe(5,[(62,8,.1),(61,10,.45),(59,12,.55),(57,12,.33)])
            lamp.lathe(6,[(57,12,.25),(56,14,.8),(53.5,14.8,1),(51,14.6,.96),(49,12,.42)])
            lamp.lathe(5,[(49,12,.39),(47.6,10,.24),(46,6,.18),(44,4,.13),(41,3,.17)])
            lamp.lathe(4,[(41,3,.12),(40,5,.58),(38,5,.67),(37,4,.17)])
            lamp.lathe(5,[(37,4,.12),(32,1,.27),(22,1,.18),(16,2,.09)])
            lamp.cells(6,24,[(48.2,11,.8,.27),(45,10,1,.76),(42.2,6,.74,.33)],.79,.5)
            lamp.cells(7 if outer else 6,16,[(37,5,.74,.16),(33,9,.92,.8),(30,9,1,1),(26,5,.9,.37),(19,3,.72,.2)],.89)
            lamp.lathe(4,[(20,3,.18),(18,6,.6),(16,6,.18),(14.8,3,.14)],32)
            lamp.lathe(7 if outer else 8,[(14.8,3,.23),(13,5,.68),(10,7,.72),(6,8.4,.41),(0,9,.58)],32)
    blob=lamp.encode()+b''.join(old[1:])
    assert records(blob,False)[1:]==old[1:]
    print('tail lights',struct.unpack_from('<ii',old[0])[1]//3,'->',len(lamp.t))
    return blob

def build(src,out):
    names=['R10Kit.bytes','R152FrontOptics.bytes','R152TailFit.bytes']
    raw=[(src/f).read_bytes() for f in names]
    expect=['ba570fddcd68a02abb7a8cd3d23ece62522f7fce12fde880c15dd3ea6071a48d','639247e6317027bf919e836f61be1c877ae49300d089e59a335762f752451733','34a011a5d3c22a8bec3edbe7244ad3457d882fa78092ced0bb08debe5677cf65']
    assert [sha256(b).hexdigest() for b in raw]==expect
    d=raw[0];orig=[];kit=[]
    for k in range(10):
        a,t,remain=read(d)
        orig.append(d[:len(d)-len(remain)])
        kit.append((a,t));d=remain
    assert not d
    outkit=list(orig)
    outkit[0]=shell(*kit[0])
    outkit[1]=tail_liner(*kit[1])
    outkit[8]=front_liner(*kit[8])
    result=[b''.join(outkit),front(raw[1]),rear(raw[2],kit[1])]
    net=sum((struct.unpack_from('<ii',new)[1]-struct.unpack_from('<ii',old)[1])//3 for old,new in zip(orig,outkit))
    for k in [1,2]:
        net+=(struct.unpack_from('<ii',records(result[k],k==1)[0])[1]-struct.unpack_from('<ii',records(raw[k],k==1)[0])[1])//3
    print('net triangles',net)
    out.mkdir(parents=True,exist_ok=True)
    for name,blob in zip(names,result):
        (out/name).write_bytes(blob)
        print(name,len(blob),sha256(blob).hexdigest())

if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('src',type=Path)
    parser.add_argument('out',type=Path)
    args=parser.parse_args()
    build(args.src,args.out)
