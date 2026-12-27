"""NEW R14.36. Bake the night gallery from metre-scale profiles, no external assets.
Run with Python 3.11+ and NumPy. Pass R14.35 hall .bytes and new target paths.
"""
import math,struct,sys
from pathlib import Path
import numpy as np
from math import sin,cos,pi
X,Y,Z=np.eye(3)
I=(X,Y,Z)
v=[];t=[];batches=[]
rng=np.random.default_rng(1471201)
FLOOR,CARBON,PLASTER,STEEL,BRASS,WOOD,BLUE,LIGHT,HONEY,CYAN,SKY,CITY,GLAZE,RED,LEAF,SCREEN,WATER,ROCK,STRUT,CABLE,INK,ICE,SHADE,LOW=range(24)

def unit(a):
    return a/max(np.linalg.norm(a),1e-12)
def flush():
    if v:
        batches.append((np.array(v,dtype='<f4'),np.array(t,dtype='<u2')))
        v.clear();t.clear()
def face(p,k):
    if len(v)>61000:flush()
    a=len(v)
    n=unit(np.cross(p[1]-p[0],p[2]-p[0]))
    for q in p:v.append((*q,*n,k))
    for j in range(1,len(p)-1):t.append((a,a+j,a+j+1))
def plane(p,u,w,m):
    face([p-u-w,p+u-w,p+u+w,p-u+w],m)
def block(p,w,h,d,m,axes=I):
    p=np.array(p)
    u,a,b=np.array(axes)*np.array([w,h,d])[:,None]*.5
    for f,g,o in ((u,a,b),(a,b,u),(b,u,a)):
        plane(p+o,f,g,m);plane(p-o,f,-g,m)
def beam(a,b,w,h,m,pivot=Y):
    a=np.array(a);b=np.array(b);axis=unit(b-a)
    if abs(axis@pivot)>.99:pivot=Z
    side=unit(np.cross(axis,pivot))
    block((a+b)/2,w,h,np.linalg.norm(a-b),m,(side,np.cross(axis,side),axis))
def ring(w,d,r,N=5):
    pts=[]
    for side in range(4):
        m=side*pi/2
        xx=np.sign(cos(m+.5))*(w/2-r)
        zz=np.sign(sin(m+.5))*(d/2-r)
        for angle in np.linspace(m,m+pi*.5,N+1):
            pts.append([xx+r*cos(angle),zz+r*sin(angle)])
    return np.array(pts)
def band(p,basis,w,d,r,cross,codes,N=5):
    curves=[]
    for y,s in cross:
        arc=ring(w-2*s,d-2*s,r-s,N)
        curves.append(p+arc[:,0:1]*basis[0]+arc[:,1:]*basis[1]+y*Y)
    for j,(q,b) in enumerate(zip(curves,curves[1:])):
        for k in range(len(q)):
            face([q[k-1],q[k],b[k],b[k-1]],codes[j])
def y_roof(x):
    return 7.62-2.52*(abs(x)*.098)**2.64


# Extend existing batches, preserving the newer fixture locations and the exact
# stand / aisle coordinates. The waterfront shares the original city batch.
with Path(sys.argv[1]).open('rb') as f:
    assert f.read(8)==b'EX47\x07\0\0\0'
    for k in range(7):
        n,m=struct.unpack('<ii',f.read(8))
        p=np.frombuffer(f.read(28*n),'<f4').reshape(-1,7)
        idx=np.frombuffer(f.read(2*m),'<u2').reshape(-1,3)
        print(k,n,m//3,sorted(set(p[:,6].astype(int))))
        batches.append((p,idx))
    assert not f.read()
def append(k):
    a,b=batches[k]
    flush()
    p,i=batches.pop()
    assert len(p)+len(a)<65535
    batches[k]=(np.vstack((a,p)),np.vstack((b,i+len(a))))


# Break up the pre-existing ring of office blocks with three silhouettes:
# stepped quay hotels, a swept corner tower and a cable-supported ferry pier.
# Leave the suspension bridge, gallery and sky aperture unchanged.
def deck(p,rx,rz,dy,mat,count=16):
    theta=np.arange(count)*math.tau/count
    q=[p+X*rx*cos(t)+Z*rz*sin(t) for t in theta]
    for j in range(count):
        face([q[j-1],q[j],q[j]+dy*Y,q[j-1]+dy*Y],mat)
    face([a+Y*dy for a in q],STEEL)
    face(q,BLUE)
for sign,z in [(-1,-47.),(-1,51.),(1,83.)]:
    x=sign*(73 if z<0 else 66)
    p=np.array([x,-7.7,z])
    block(p+Y*.46,17,1.38,32,BLUE)
    block(p+Y*1.17,17.2,.16,32.2,STEEL)
    for i in range(3):
        # Offset the upper wing towards the water; balconies align with floors.
        floors=3+(2 if z<0 else 0)
        base=1.27+floors*i*2.94
        core=p+X*sign*(1.6*i-1)+Y*base+Z*(i-1)*2.15
        height=floors*2.94
        depth=25-5*i
        block(core+Y*(height*.5),10-i,height,depth,11.24+.162*i)
        for j in range(1,floors+1):
            lip=core+Y*(j*2.94-.095)-X*sign*(5.47-.5*i)
            block(lip,1.1,.18,depth+.14,STEEL)
            block(lip-X*.58*sign,.075,.085,depth+.14,HONEY if j==floors else LOW)
        for dz in (-1,1):
            block(core+Y*(height*.5)+Z*(.5*depth-.3)*dz-X*sign*(5.52-.5*i),1.14,height,.35,BLUE)
    block(core+Y*(height+.37),6.73,.73,depth*.63,STEEL)
p=np.array([-85.,-7.9,4.])
deck(p,11.88,14.2,1.6,STEEL)
for j in range(3):
    a=p+X*(-.635*j)+Y*(1.64+9.85*j)
    deck(a,8.7-j*.64,9.86-j*.56,9.77,11.51+.089*j)
    deck(a+Y*9.76,9.-j*.64,10.2-j*.56,.12,ICE if j==2 else STEEL)
deck(a+Y*9.85,6.42,6.95,2.74,GLAZE)
deck(a+Y*12.59,6.55,7.14,.125,HONEY)
for j in range(12):
    a0=j*math.tau/12
    beam(p+Y*1.54+X*8.79*cos(a0)+Z*10.04*sin(a0),a+Y*9.78+X*7.47*cos(a0)+Z*8.81*sin(a0),.27,.24,STEEL)
# Low sheltered ferry pontoon, slim oval canopy, inclined masts and stay lights.
p=np.array([-47.,-6.68,15.])
block(p,8.2,2.23,69.6,GLAZE)
block(p+Y*1.11,8.43,.125,69.8,LOW)
for z in (-26,-13,0,13,26):
    q=p+Z*z
    block(q+Y*2.65,4.32,3.1,9.72,11.63)
    block(q+Y*4.29,8.2,.26,11.6,STEEL)
    block(q+Y*4.21+X*4.11,.117,.12,11.52,HONEY)
    tip=q-X*1.98+Y*11.72
    beam(q+Y*1.08,tip,.23,.24,GLAZE)
    for d in (-1,1):
        beam(tip,q+X*3.79+Y*4.46+Z*d*5.34,.078,.064,CABLE)
    block(tip,.19,.115,.19,ICE)
append(4)
assert len(batches)==7
dst=Path(sys.argv[2])
with dst.open('wb') as out:
    out.write(b'EX47'+struct.pack('<i',len(batches)))
    for i,(verts,triangles) in enumerate(batches):
        normals=verts[:,3:6]
        assert (np.linalg.norm(normals,axis=-1)>.97).all()
        assert np.isfinite(verts).all() and len(verts)<65535 and triangles.max()<len(verts)
        p=verts[:,:3]
        assert not ((np.abs(p[:,0])<=8.5)&(p[:,1]>.002)&(p[:,1]<3.)&(p[:,2]>=-7)&(p[:,2]<=34)).any()
        a,b,c=p[triangles].transpose(1,0,2)
        assert np.min(np.linalg.norm(np.cross(b-a,c-a),axis=1))>1e-8
        print(i,len(verts),len(triangles))
        out.write(struct.pack('<ii',len(verts),triangles.size))
        out.write(verts.tobytes()+triangles.tobytes())
print('Triangles',sum(len(t) for v,t in batches),'bytes',dst.stat().st_size)
