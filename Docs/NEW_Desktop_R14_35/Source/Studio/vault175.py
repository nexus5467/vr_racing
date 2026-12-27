"""NEW R14.35. Bake the night gallery from metre-scale profiles, no external assets.
Run with Python 3.11+ and NumPy. Pass R14.34 hall .bytes and new target paths.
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
# stand / aisle coordinates. Traveller palms replace the old folded triangles.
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

# Two-part glazing caps with a dark pressure gasket and a clip on each transom.
for s in (-1,1):
    for z in np.arange(-8.95,37,1.5):
        block((s*10.122,2.428,z),.021,4.468,.083,BLUE)
        block((s*10.104,2.43,z),.019,4.46,.026,STEEL)
        for y in (.843,3.935):
            block((s*10.091,y,z),.028,.084,.119,BRASS)
    for x in (1.58,2.195):
        block((s*x,y_roof(x)-.11,14),.047,.116,45.82,BLUE)
    for z in np.arange(-8.35,36.6,1.5):
        for x in (3.87,6.95,8.51):
            # Shallow reflective coffers, no hanging geometry at visitor height.
            xc=s*x
            q=np.array([xc,y_roof(x)-.143,z])
            u=unit(X-s*.647*(x*.098)**1.64*Y)
            block(q,.352,.082,.945,CARBON,(u,np.cross(Z,u),Z))
            for dx in (-.114,0,.114):
                plane(q+u*dx-.047*np.cross(Z,u),u*.014,Z*.415,BRASS if x>6 else LOW)
append(1)
# Profiled reflector buckets, stepped bezels and diffusers on each of the 72 downlights.
for z in range(0,31,6):
    for s in (-1,1):
        c=np.array([5.2*s,4.825,z])
        a=np.array([cos(.384),0.,sin(.384)*s]);b=np.cross(a,Y)
        for side in (-1,1):
            q=c+b*.628*side+.163*Y
            for x in (-1.51,0,1.51):
                p=q+a*x
                rings=[]
                for r,y in ((.098,-.092),(.098,-.174),(.091,-.19),(.076,-.19),(.067,-.173),(.060,-.17)):
                    rings.append([p+y*Y+r*(a*cos(j*pi/6)+b*sin(j*pi/6)) for j in range(12)])
                for i,m in enumerate((STEEL,BRASS,CARBON,PLASTER,STEEL)):
                    r,l=rings[i:i+2]
                    for j in range(12):face([r[j-1],r[j],l[j],l[j-1]],m)
                face(rings[-1],24 if side>0 else 25)
        for x in (-1.837,1.837):
            for w in (-.832,.832):
                q=c+b*w+a*x
                block(q+Y*.283,.065,.18,.063,BRASS,(a,Y,b))
append(2)
# Setback residential towers with terrace slabs, mechanical cores and lit crown
# lines. A second layer gives parallax through the full-height curtain wall.
for sign in (-1,1):
    for j in range(9):
        p=X*sign*(96+rng.uniform(0,6))+Z*(-79+21*j)
        if sign>0 and -56<p[2]<62:continue # bridge sight line
        h=rng.uniform(8,25)+5*(j%3==0)
        d=rng.uniform(7.4,12.2)
        code=CITY+rng.uniform(.02,.95)
        block(p+Y*(h*.5-7.8),9.6,h,d,code)
        block(p+Y*(h-6.7),7.96,2.4,d*.6,STEEL)
        block(p+Y*(h-5.46),8,.115,d*.62,HONEY if j%2 else ICE)
        for m in np.arange(-4.5,h-7.8,3.1):
            block(p+Y*m-X*sign*5.17,.86,.18,d+.07,GLAZE)
            block(p+Y*(m+.74)-X*sign*5.55,.085,.082,d,LOW)
        for z in (-.46,.46):
            block(p+Y*(h*.5-7.74)+Z*d*z-X*sign*5.18,1.,h+.13,.32,STEEL)
append(4)
batches.pop()
rng=np.random.default_rng(1752026)
for s in (-1,1):
    for j,z in enumerate((-6.,3.76,8.23,15.79,20.23,30.11,34.59)):
        origin=np.array([s*9.52,0,z])
        block(origin+.075*Y,.588,.15,.844,CARBON)
        block(origin+.318*Y,.675,.498,.94,STRUT)
        block(origin+.576*Y,.704,.047,.97,BRASS)
        block(origin+.608*Y,.623,.031,.89,CARBON)
        for i in range(12):
            block(origin-s*.338*X+Z*(i-5.5)*.077+Y*.329,.019,.438,.021,STEEL)
        for k in range(15):
            a=k*2.4+z*.47
            f=sin(a)*X+cos(a)*Z;side=unit(np.cross(f,Y))
            q=origin+f*rng.uniform(.02,.115)+Y*.618
            h=rng.uniform(.57,1.22)*(1.41 if k<4 else 1.)
            spread=rng.uniform(.26,.54) if k>=4 else rng.uniform(.14,.34)
            base=q+.34*h*Y+.16*f*spread
            beam(q,base,.012,.014,LEAF+.23)
            tone=rng.uniform(.15,.79)
            curl=rng.uniform(.95,1.8)
            r=rng.uniform(.073,.118)
            prev=None
            for n in range(8):
                u=n/7
                mid=base+Y*h*(.98*u-.49*u**3)+f*spread*(.47*u+.37*u*u)
                w=r*(.025+sin(pi*u)**.74*(1.17-.39*u))
                wing=side*cos(u*curl*.51)+f*sin(u*curl*.51)
                section=[mid+w*(wing*o-Y*(.18+.31*u)) for o in [-1,1]]+[mid]
                if prev:
                    for l in range(2):
                        face([prev[l],prev[2],section[2],section[l]],LEAF+tone+.075*l)
                prev=section
flush()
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
