"""Rebuild the R14.16 body in place of the two R14.15 kit files.
python body156.py old_R10Kit.bytes old_R155AeroData.bytes output_directory
Needs Python, numpy and scipy. Both inputs must be the R14.15 originals.
"""
from pathlib import Path
from hashlib import sha256
import struct,argparse
import numpy as np
from scipy.sparse import coo_matrix,diags
from scipy.sparse.linalg import spsolve
from scipy.sparse.csgraph import connected_components,dijkstra
def dot(x,y):
    return (x*y).sum(-1)

def length(x):
    return np.sqrt(dot(x,x))

def unit(x):
    return x/np.maximum(length(x)[:,None],1e-12)

def ramp(x,a,b):
    x=((x-a)/(b-a)).clip(0,1)
    return x*x*(3-2*x)

def load(data):
    nv,ni=struct.unpack_from('<ii',data)
    assert (nv,ni)==(61810,333129)
    vertex=np.frombuffer(data,'<f4',nv*7,8).reshape(-1,7).astype(float)
    tri=np.frombuffer(data,'<i4',ni,8+nv*28).reshape(-1,3)
    return vertex,tri

def areas(p,t):
    return np.cross(p[t[:,1]]-p[t[:,0]],p[t[:,2]]-p[t[:,0]])

def hinges(p,t):
    # Two opposite vertices of each manifold edge, both triangles unfolded
    # into the same plane. H evaluates the jump of the transverse derivative
    # of a linear field, zero for an affine field even with uneven triangles.
    ijk=np.stack([t,np.roll(t,-1,1),np.roll(t,1,1)],-1).reshape(-1,3)
    e,inv,c=np.unique(np.sort(ijk[:,:2],axis=1),axis=0,return_inverse=True,return_counts=True)
    r=np.argsort(inv.ravel())[np.cumsum(c)[c==2,None]-[2,1]]
    i,j=e[c==2].T
    k,m=ijk[r,2].T
    d=p[j]-p[i]
    span=length(d)
    def across(v):
        along=dot(p[v]-p[i],d)/span**2
        return along,length(p[v]-p[i]-d*along[:,None])
    x,h=across(k)
    y,g=across(m)
    cols=np.c_[i,j,k,m]
    weights=np.c_[(x-1)/h+(y-1)/g,-x/h-y/g,1/h,1/g]
    H=coo_matrix((weights.ravel(),(np.arange(len(cols)).repeat(4),cols.ravel())),
                 shape=(len(cols),len(p))).tocsr()
    return e,c,r//3,cols,span,h,g,H


# Corresponding open half-edge chains selected on the R14.13 exterior.
# Three sections on each side keep the split creases and inner jamb faces
# independent. Vertex numbers are intentionally tied to the source SHA.
CHAINS=[
([3755,3162,2524,1714,1128,816,559],
 [3779,3193,2546,1773,1142,840,590]),
([569,656,767,1808,2810,2906,3113,2877,2723,1860,999],
 [599,690,798,1839,2838,2953,3143,2892,2757,1921,1041]),
([699,867,1086,1455,2173,2640,2933,2946,2966,3278,3500,3526,3560,3848,4125,4380,4659],
 [724,904,1120,1491,2230,2652,2986,2998,3005,3305,3521,3554,3581,3864,4150,4389,4668]),
([24836,25416,26412,26854,27474,27929,28177],
 [24818,25397,26376,26834,27416,27876,28146]),
([28168,28075,27990,26820,25903,25657,25457,25739,26067,26806,27713],
 [28139,28053,27959,26809,25839,25617,25438,25694,26007,26779,27656]),
([28056,27837,27586,27070,26704,26237,25635,25623,25612,25344,25146,25108,25082,24773,24595,24402,24121],
 [28024,27777,27519,27039,26681,26220,25592,25583,25575,25310,25116,25085,25056,24747,24582,24385,24094])]

REAR=[
([4425,3815,3060,2202,945,555,375,380,385,394,406,620,1091,2243,2666,3067],
 [4422,3814,3063,2200,942,553,372,377,382,389,399,618,1096,2255,2670,3075]),
([23966,24549,25092,26015,26909,27311,27894,27882,27870,27843,27822,27184,26766,25852,25350,25010],
 [23967,24545,25090,26013,26910,27312,27897,27885,27874,27848,27826,27180,26758,25846,25346,25007])]

def close_old_joins(p,n,t,e):
    # The legacy mould lines do not coincide with the functional door.
    # Close these cuts in their own tangent planes without fusing creases.
    door,side=np.hstack(CHAINS+REAR)
    v,mapping=np.unique(p,return_inverse=True,axis=0)
    mapping=mapping.ravel()
    edges=np.unique(np.sort(mapping[e],1),axis=0)
    lengths=length(v[edges[:,0]]-v[edges[:,1]])
    graph=coo_matrix((lengths,edges.T),shape=(len(v),len(v))).tocsr()
    gain=.995
    change=(p[side]-p[door])*.5*gain
    seeds=mapping[np.r_[door,side]]
    values=np.zeros_like(v)
    values[seeds]=np.vstack([change,-change])
    dist,_,closest=dijkstra(graph,directed=False,indices=seeds,min_only=True,limit=.025,return_predecessors=True)
    active=np.flatnonzero(dist<.025)
    disp=np.zeros_like(v)
    disp[active]=values[closest[active]]*ramp(dist[active],.025,.001)[:,None]
    # Use harmonic extension within each thin flange to avoid folding
    # compressed triangles adjacent to the paired border.
    W=coo_matrix((1/np.maximum(lengths,.0002)**2,edges.T),shape=graph.shape).tocsr()
    W=W+W.T
    L=diags(W@np.ones(len(v)))-W
    free=np.setdiff1d(active,seeds)
    disp[free]=spsolve(L[free][:,free],-L[free][:,seeds]@values[seeds])
    reference=areas(p,t)
    while True:
        dst=p+disp[mapping]
        invalid=dot(areas(dst,t),reference)<dot(reference,reference)*.08
        invalid|=dot(areas(dst,t),n[t].mean(1))<dot(reference,n[t].mean(1))*.33
        if not invalid.any():break
        disp[np.unique(mapping[t[invalid]])]*=.78
    softened=n.copy()
    softened[side]=softened[door]=unit(n[door]+n[side])
    print('Legacy seams:',len(door),'pairs, median/max distance mm',
        np.percentile(length(dst[door]-dst[side])*1000,[50,100]).round(4),'max shift mm',round(length(dst-p).max()*1000,4))
    return dst,softened

def bumper(a,t):
    p=a[:,:3].copy();n=a[:,3:6].copy()
    e,c,f,q,span,h,g,H=hinges(p,t)
    _,lab=connected_components(coo_matrix((np.ones(len(e)),e.T),shape=(len(p),len(p))),directed=False)
    # Only the broad painted cheeks and valances. The number-plate inset,
    # lights, cooler ducts, parking sensors and rolled arches retain shape.
    front=np.isin(lab,[11,54,80,38,202])&(p[:,2]>1.835)&(p[:,1]<.558)
    rear=np.isin(lab,[2,149,41,43,154,5,210])&(p[:,2]<-1.84)&(p[:,1]<.758)
    ok=(front|rear)&(a[:,6]==0)
    fn=unit(areas(p,t))
    align=dot(fn,n[t].mean(1))
    ok[t[align<.4]]=False
    rows=ok[q].all(1)
    quality=ramp(dot(fn[f[:,0]],fn[f[:,1]]),.845,.973)*ramp(align[f].min(1),.58,.914)
    quality*=ramp(dot(n[q],n[q].mean(1)[:,None]).min(1),.86,.969)*rows
    W=quality*.045**4*span/np.maximum(.012,h+g)
    K=H.T@diags(W)@H
    mass=np.bincount(t.ravel(),length(areas(p,t)).repeat(3)/6)
    anchor=np.maximum(mass,.000035)
    anchor[e[c!=2].ravel()]*=4
    pos,norm=close_old_joins(p,n,t,e)
    def smooth(field,mask,w):
        sel=np.flatnonzero(mask&(K.diagonal()>0))
        A=K[sel][:,sel]*w+diags(anchor[sel])
        delta=np.zeros_like(field)
        delta[sel]=spsolve(A,-w*(K[sel]@field))
        return delta
    delta=smooth(n,ok,1)
    norm[ok]=unit(n+delta*np.minimum(1,.115/np.maximum(length(delta),1e-10))[:,None])[ok]
    free=ok.copy()
    free[e[c!=2].ravel()]=False
    free[q[dot(fn[f[:,0]],fn[f[:,1]])<.972,:2]]=False
    _,idx,count=np.unique(p,axis=0,return_inverse=True,return_counts=True)
    free[count[idx.ravel()]>1]=False
    altitude=length(areas(p,t))[:,None]/length(p[np.roll(t,-1,1)]-p[np.roll(t,1,1)])
    cap=np.full(len(p),.00076)
    np.minimum.at(cap,t,.04*altitude)
    shift=dot(smooth(p,free,.037),n).clip(-cap,cap)
    pos+=n*shift[:,None]
    a[:,:3]=pos;a[:,3:6]=norm
    pos=a.astype('<f4')[:,:3].astype(float)
    H2=hinges(pos,t)[-1]
    for name,mask in [('front',front),('rear',rear)]:
        ids=(quality>.5)&mask[q[:,0]]&(np.minimum(h,g)>.001)
        print(name,'p90 normal derivative jump rad/m',sum(ids),np.round([np.percentile(length(op@field)[ids],90)
            for op,field in [(H,n),(H2,norm)]],3),'max mm',round(abs(shift[mask]).max()*1000,4))
    faces=areas(pos,t)
    assert np.min(dot(fn,unit(faces)))>0
    print('shading issues',np.sum(dot(faces,norm[t].mean(1))<=0))
    return a
def read_part(data):
    n,m=struct.unpack_from('<ii',data)
    a=np.frombuffer(data,'<f4',n*7,8).reshape(-1,7).astype(float)
    t=np.frombuffer(data,'<i4',m,8+n*28).reshape(-1,3).copy()
    return a,t,data[8+n*28+4*m:]

def pack(a,t):
    assert len(a)<65536 and t.size<400000 and np.isfinite(a).all() and t.min()>=0 and t.max()<len(a)
    assert np.max(abs(length(a[:,3:6])-1))<2e-5
    return struct.pack('<ii',len(a),t.size)+a.astype('<f4').tobytes()+t.astype('<i4').tobytes()

def exhaust(original,tri):
    points=[original];faces=[tri]
    steps=48
    # (longitudinal mm, radius mm, metal class). The old plug was only
    # 46 mm behind the lip. The new inner throat terminates in a soot trap
    # 117 mm behind the polished return. All tip rings share chassis axes.
    profiles=[
        [(-129,44,7),(-83,48,7),(-43,53,7),(-19,53,7)],
        [(-19,53,8),(-17,53.8,8),(-15,53.8,8),(-13,53,8)],
        [(-13,53,9),(-5,53.2,9),(0,54,9),(2.1,53.7,9),(3.8,52.4,9),(4.1,51.3,9),(3.6,49.9,9),(2,49,9)],
        [(2,49,10),(-1.2,48.4,10),(-3.4,47.2,10),(-4.8,45.2,10),(-4.8,43.8,10)],
        [(-4.8,43.8,9),(-3.9,42.9,9),(-3.8,41.6,9),(-4.8,40.9,9)],
        [(-4.8,40.9,11.00),(-18,40.7,11.055),(-68,39.6,11.260),(-79,36.9,11.30),(-92,30,11.36),(-112,28,11.40)],
        [(-112,28,12),(-113,23,12),(-116,11,12)]
    ]
    angle=np.arange(steps)*2*np.pi/steps
    col=np.arange(steps)
    for side in (-1,1):
        for x in (575,687):
            axis=np.array([side*.18,0,-.984])
            axis/=np.linalg.norm(axis)
            origin=np.array([side*x-9,382,-2277+(x-575)*.448+7*side])
            up=np.array([0,1,0])
            # Route the two inboard throats around the original sloped
            # diffuser wall, maintaining the circular cut at the rolled lip.
            offset=np.cross(axis,up)*(.235*side if x==575 else 0)
            radial=np.cos(angle[:,None])*up+np.sin(angle[:,None])*np.cross(axis,up)
            for section in profiles:
                dr=np.diff(np.array(section)[:,:2],axis=0)
                slopes=unit(dr)
                slopes=unit(np.vstack([slopes[0],slopes[:-1]+slopes[1:],slopes[-1]]))
                for j,(depth,radius,kind) in enumerate(section):
                    base=sum(map(len,points))
                    pos=origin+axis*depth+radial*radius+offset*max(0,-depth-18)
                    normal=slopes[j,0]*radial-slopes[j,1]*axis
                    if depth < -18:
                        normal=unit(normal+axis*dot(normal,offset)[:,None])
                    points.append(np.c_[pos*.001,normal,np.full(steps,kind)])
                    if j:
                        a=base+col;b=base+(col+1)%steps
                        faces.append(np.vstack([np.c_[a-steps,b-steps,b],np.c_[a-steps,b,a]]))
            points.append(np.array([[*((origin-axis*117+offset*99)*.001),*axis,12]]))
            faces.append(np.c_[a,b,np.full(steps,base+steps)])
    a=np.vstack(points);t=np.vstack(faces)
    face=areas(a[:,:3],t)
    flip=dot(face,a[t,3:6].mean(1))<0
    t[flip]=t[flip,::-1]
    assert np.all(length(face)>1.e-10)
    print('Four double-wall tips',len(a)-len(original),'vertices',len(t)-len(tri),'triangles')
    return pack(a,t)
def build(kit,under):
    assert sha256(kit).hexdigest()=='52d7df2fe7f636f3c58cc09d49dc8a6651b01ca1541cd63c2dae45aa7a574f06'
    assert sha256(under).hexdigest()=='52cd126f982bdb29165b88e7d63cb98659fe6744765974e7c8374ca49db5a58b'
    a,t,following=read_part(kit)
    old=a.copy()
    bumper(a,t)
    first=pack(a,t)
    v,faces,other=read_part(first)
    assert np.array_equal(faces,t) and np.array_equal(v[:,6],old[:,6])
    assert np.min(dot(areas(v[:,:3],t),v[t,3:6].mean(1)))>0
    optics,sub,tail=read_part(following)
    cut=(optics[sub,1]<.51).all(1)
    assert cut.sum()==3728 and np.all(optics[sub[cut],2]<-2.12)
    used,remap=np.unique(sub[~cut],return_inverse=True)
    second=pack(optics[used],remap.reshape(-1,3))
    assert np.array_equal(read_part(second)[0][read_part(second)[1]],optics[sub[~cut]])
    result=first+second+tail
    assert result.endswith(tail)
    m,k,rest=read_part(under)
    assert not rest
    out=exhaust(m,k)
    print('Net triangle change incl. donor',read_part(out)[1].shape[0]-len(k)-3728-1152)
    return {'R10Kit.bytes':result,'R155AeroData.bytes':out}
if __name__=='__main__':
    cli=argparse.ArgumentParser(description=__doc__)
    cli.add_argument('kit',type=Path)
    cli.add_argument('aero',type=Path)
    cli.add_argument('output',type=Path)
    args=cli.parse_args()
    results=build(args.kit.read_bytes(),args.aero.read_bytes())
    args.output.mkdir(parents=True,exist_ok=True)
    for name,data in results.items():
        (args.output/name).write_bytes(data)
        print(name,len(data),sha256(data).hexdigest())
