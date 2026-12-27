"""NEW R14.27. Cross-check negative rectangle margins against the visible meshes.
python hulls.py path/to/Resources alerts.csv
"""
import csv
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

# AI cars use the first LOD of their respective packs. For slot 0
# the 812 player also has the R10 exterior kit. Other human cars must
# be reviewed in-engine if their conservative box test triggers.
names=['R162Pack','R163Fastback','R163Rally','R163Fastback','R163Rally','R166PG86','R166S34','R162Pack']
shapes={}
def shape(i):
    if i not in shapes:
        p=read(names[i],1)
        if i==7:p=np.vstack((p,read('R10Kit',2)))
        shapes[i]=hull(p)
    return shapes[i]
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
        limit=np.full(640,-np.inf)
        for p,tri in parts:
            xy=rotate(p,c-origin,f,angle)
            x=(xy@right)*sign
            z=(xy@axis)*50+320
            assert z.min()>0 and z.max()<640
            iz=z.astype(int)[tri]
            low=iz.min(1)
            count=iz.max(1)-low+1
            stop=np.cumsum(count)
            bins=np.repeat(low-stop+count,count)+np.arange(stop[-1])
            np.maximum.at(limit,bins,np.repeat(x[tri].max(1),count))
        shapes.append(limit)
    return shapes

with open(sys.argv[2],encoding="utf8") as f: records=list(csv.DictReader(f))
print(len(records),'negative projected samples')
for row in records:
    i,j=int(row['i']),int(row['j'])
    print(row['test'],'tick',row['tick'],'player station',row['metres'],'pair',i,j,'box %.4f m'%float(row['margin']))
    if j==7 and int(row['slot'])!=0:
        print('  other player mesh unavailable, unresolved');continue
    a,f,b,g=np.array([row[k] for k in "x1 z1 fx1 fz1 x2 z2 fx2 fz2".split()],float).reshape(4,2)
    def compare(x,y):
        return gap(rotate(shape(i),a,f,x),rotate(shape(j),b,g,y))
    values=np.array([[compare(x,y) for x in range(-3,4)] for y in range(-3,4)])
    print('  hull %.4f m, minimum with independent heading variations +/- 1 deg %.4f m, +/- 3 deg %.4f m'%(
        values[3,3],values[2:5,2:5].min(),values.min()))

    # The convex hull contains empty space across recesses. Check actual
    # triangle spans in common longitudinal bins as a second test.
    def parts(n):
        return meshes[names[n]]+(meshes['R10Kit'] if n==7 else [])
    origin=(a+b)*.5
    sign=np.sign((b-a)@np.array([f[1],-f[0]]))
    if abs((b-a)@np.array([f[1],-f[0]]))<.8:continue
    angles=range(-3,4)
    left=profile(parts(i),a,f,origin,f,angles,sign)
    right=profile(parts(j),b,g,origin,f,angles,-sign)
    outline=(-np.array(left)[:,None,:]-np.array(right)[None,:,:]).min(axis=2)
    print('  20 mm triangle bins %.4f m, min +/- 1 deg %.4f m, min +/- 3 deg %.4f m'%(
        outline[3,3],outline[2:5,2:5].min(),outline.min()))
