"""Check the four close passes from ShipRun166. Python 3 + NumPy.
python hulls.py path/to/Resources ShipRun166WildOuterRearPark_track.csv ShipRun166WildSidePark_track.csv
"""
from pathlib import Path
import sys, struct, hashlib
import numpy as np
base=Path(sys.argv[1])
meshes={}
def read(name,num):
    raw=(base/(name+'.bytes')).read_bytes()
    pos=0
    parts=[]
    meshes[name]=[]
    print(name,hashlib.sha256(raw).hexdigest())
    for k in range(num):
        n,m=struct.unpack_from('<II',raw,pos)
        assert 0<n<=65535 and 0<m<=400000 and m%3==0
        p=np.frombuffer(raw,'<f4',n*7,pos+8).reshape(n,7)[:,:3].astype(float)
        ids=np.frombuffer(raw,'<i4',m,pos+8+n*28)
        assert ids.min()>=0 and ids.max()<n
        meshes[name].append((p[:,[0,2]],ids.reshape(-1,3)))
        p=p[np.unique(ids)]
        parts.append(p)
        print(' mesh',k,len(p),'referenced, bounds',p.min(0).round(4),p.max(0).round(4))
        pos+=8+n*28+m*4
    return np.vstack(parts)
def hull(p):
    pts=sorted(set(map(tuple,p[:,[0,2]])))
    def side(seq):
        stack=[]
        for x,y in seq:
            while len(stack)>1:
                i,j=stack[-2];s,t=stack[-1]
                if (s-i)*(y-j)-(t-j)*(x-i)>0:break
                stack.pop()
            stack.append((x,y))
        return stack[:-1]
    return np.array(side(pts)+side(reversed(pts)))
cars={0:read('R162Pack',1),3:read('R163Fastback',1)}
cars[7]=np.vstack([cars[0],read('R10Kit',2)])
shapes={i:hull(p) for i,p in cars.items()}
def rotate(shape,c,f,t):
    r=np.array([f[1],-f[0]])
    a=np.deg2rad(t)
    return shape@np.array([r*np.cos(a)-f*np.sin(a),f*np.cos(a)+r*np.sin(a)])+c
def gap(a,b):
    edges=np.vstack([p-np.roll(p,1,0) for p in [a,b]])
    axes=np.c_[edges[:,1],-edges[:,0]]/np.linalg.norm(edges,axis=1)[:,None]
    x,y=a@axes.T,b@axes.T
    return float(np.max([x.min(0)-y.max(0),y.min(0)-x.max(0)]))
def profile(parts,c,f,origin,axis,angles,sign):
    # Conservative common longitudinal bins. Carry each triangle's most
    # protruding x throughout every 20 mm bin touched by that triangle.
    shapes=[]
    right=np.array([axis[1],-axis[0]])
    for angle in angles:
        limit=np.full(400,-np.inf)
        for p,tri in parts:
            xy=rotate(p,c-origin,f,angle)
            x=(xy@right)*sign
            z=(xy@axis)*50+200
            assert z.min()>0 and z.max()<400
            iz=z.astype(int)[tri]
            low=iz.min(1)
            count=iz.max(1)-low+1
            stop=np.cumsum(count)
            bins=np.repeat(low-stop+count,count)+np.arange(stop[-1])
            np.maximum.at(limit,bins,np.repeat(x[tri].max(1),count))
        shapes.append(limit)
    return shapes
for path in sys.argv[2:]:
    data=np.loadtxt(path,skiprows=1,delimiter=',',ndmin=2)
    print(Path(path).name)
    tests=[(12960.99,0,7)] if 'OuterRear' in Path(path).name else [(14204.82,0,3),(20330.77,3,7),(20338.93,3,7)]
    for station,i,j in tests:
        k=int(np.argmin(abs(data[:,3]-station)))
        assert abs(data[k,3]-station)<.005
        def pose(index):
            start={0:16,3:29,7:4}[index]
            p=data[:,[start,start+2]]
            f=p[k+1]-p[k-1]
            return p[k],f/np.linalg.norm(f)
        a,f=pose(i);b,g=pose(j)
        def compare(a0,b0):
            return gap(rotate(shapes[i],a,f,a0),rotate(shapes[j],b,g,b0))
        size={0:(1.065,2.382),3:(1.055,2.46),7:(1.065,2.382)}
        def box(index):
            w,l=size[index]
            return np.array([[w,l],[w,-l],[-w,-l],[-w,l]])
        rect=gap(rotate(box(i),a,f,0),rotate(box(j),b,g,0))
        print('tick %d elapsed %.3f s station %.2f pair %d/%d centre %.4f m, box %+.4f m, hull %+.4f m'%(
            data[k,0],data[k,2],station,i,j,np.linalg.norm(a-b),rect,compare(0,0)))
        print('  xz A',a,'B',b,'directions',f.round(5),g.round(5))
        for delta in (1,3):
            vals=[compare(r,t) for r in range(-delta,delta+1) for t in range(-delta,delta+1)]
            print('  independent heading offsets +/- %d deg (1 deg step), min/max %+.4f / %+.4f m'%(delta,min(vals),max(vals)))
        if station<20000:continue
        angles=list(range(-3,4))
        va=profile(meshes['R163Fastback'],a,f,a,f,angles,-1)
        vb=profile(meshes['R162Pack']+meshes['R10Kit'],b,g,a,f,angles,1)
        limits=-np.array(va)[:,None,:]-np.array(vb)[None,:,:]
        ref=limits[3,3]
        print('  20mm longitudinal triangle bins: nominal lateral gap %+.4f m at z %.3f m'%(ref.min(),(ref.argmin()-200)*.02))
        for d in (1,3):
            grid=limits[3-d:4+d,3-d:4+d].min(2)
            print('  binned minimum, headings +/- %d deg: %+.4f m'%(d,grid.min()))
