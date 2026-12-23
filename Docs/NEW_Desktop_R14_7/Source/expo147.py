"""NEW R14.7. Bake the night gallery from metre-scale profiles, no external assets.
Run with Python 3.11+ and NumPy. Pass the output path as the first argument.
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

# Walkable slab: paint, carpet and ground-contact occlusion are coplanar.
plane(np.array([0.,0.,14]),Z*23.05,X*10.65,FLOOR)
flush()
block((0,-.32,14),21.32,.624,46.21,CARBON)
# Elevated skylight and folded side vaults. The centre stays open to the night sky.
for s in (-1,1):
    for xa,xb in zip(np.linspace(2.37,10.4,16)[:-1],np.linspace(2.37,10.4,16)[1:]):
        ax=np.array([s*xa,y_roof(xa)+.06,14]);bx=np.array([s*xb,y_roof(xb)+.06,14])
        face([ax-23*Z,bx-23*Z,bx+23*Z,ax+23*Z],CARBON)
    # Longitudinal oak blades catch the edge strips between portal frames.
    for j,x in enumerate(np.linspace(2.51,10.23,36)):
        block((s*x,y_roof(x),14),.105,.175,46.08,WOOD+rng.uniform(.1,.9))
    for xx,m,width in [(2.33,STEEL,.135),(2.51,HONEY,.052),(4.83,LOW,.062),(9.17,HONEY,.081)]:
        block((s*xx,y_roof(xx)-.171,14),width,.068,46.06,m)
    for y,thick,m in [(.114,.213,CARBON),(.234,.033,HONEY),(.286,.051,STEEL),(4.72,.32,BLUE),(4.519,.046,LIGHT)]:
        block((s*10.12,y,14),.34,thick,46.09,m)
    for z in np.arange(-8.95,37,1.5):
        block((s*10.18,2.44,z),.113,4.72,.056,STEEL)
        block((s*10.17,3.935,z+.75),.096,.045,1.5,STEEL)
        block((s*10.17,.843,z+.75),.096,.037,1.5,BRASS)
    for x in (.18,1.38):
        block((s*x,7.716,14),.053,.083,46.06,STEEL)

def arch(z):
    # Curved portal extrusion, shared cross-section at the side wall and rolled shoulder.
    q=np.array([[9.76,.04],[9.76,.46],[9.78,2.84],[9.69,3.81],
                [9.4,4.51],[8.91,5.017],[8.13,5.537],[7.08,5.99],
                [5.79,6.37],[4.42,6.66],[2.94,6.879],[1.57,6.988],[0,7.025]])
    q=np.vstack([q,q[-2::-1]*[-1,1]])
    velocity=np.gradient(q,axis=0)
    normal=np.c_[velocity[:,1],-velocity[:,0]]
    normal/=np.linalg.norm(normal,axis=1)[:,None]
    cross=[(0,-.158),(-.017,-.122),(-.017,-.061),(.019,-.039),(.019,.039),(-.017,.061),
           (-.017,.122),(0,.158),(.044,.178),(.34,.178),(.388,.128),(.388,-.128),(.34,-.178),(.044,-.178)]
    rings=[np.c_[q[:,0]+normal[:,0]*offset,q[:,1]+normal[:,1]*offset,np.full(len(q),z+dz)] for offset,dz in cross]
    for m,p,r in zip([BRASS,STEEL,CARBON,LIGHT,CARBON,STEEL,BRASS,BRASS,BLUE,STEEL,CARBON,STEEL,BLUE,BRASS],rings,rings[1:]+rings[:1]):
        for k in range(len(p)-1):face([p[k],p[k+1],r[k+1],r[k]],m)
    for sign in (-1,1):
        for off in (.18,1.38):
            block((off*sign,7.53,z),.078,.38,.107,STEEL)
        block((9.89*sign,.179,z),.66,.36,.62,CARBON)
        block((9.89*sign,.379,z),.696,.053,.65,BRASS)
        block((9.89*sign,.43,z),.61,.061,.57,STEEL)
for z in [-8.84,-3,3,9,15,21,27,33,36.8]:arch(z)
for z in np.arange(-8.5,36.7,1.5):
    block((0,7.747,z),4.87,.07,.066,STEEL)
flush()

# Rectangular softboxes follow the parked vehicles. Their footprint is repeated in the floor BRDF.
for z in range(0,31,6):
    for s in (-1,1):
        c=np.array([5.2*s,4.825,z])
        a=np.array([cos(.384),0.,sin(.384)*s])
        b=np.cross(a,Y)
        band(c,(a,b),5.35,2.58,.725,[(.126,.097),(.076,0),(.012,0),(-.014,.042),
             (-.014,.236),(.012,.272),(.066,.272),(.142,.238),(.147,.097),(.126,.097)], [STEEL,BRASS,BLUE,LIGHT,STEEL,LOW,CARBON,BLUE,BLUE])
        band(c,(a,b),5.35,2.58,.725,[(.104,.353),(.101,.384)],[HONEY])
        # Transverse brackets touch the roof stays, inner rails and the luminous frame.
        for end in (-1,1):
            block(c+a*end*1.837+Y*.174,.09,.074,2.43,BLUE,(a,Y,b))
            for sgn in (-1,1):
                block(c+a*end*1.837+b*.929*sgn+Y*.129,.101,.087,.082,STEEL,(a,Y,b))
        # Pair of longitudinal focus rails and the contact wire.
        for side in (-1,1):
            for k in (-1,1):
                q=c+b*.832*side+a*k*1.837
                block(q+Y*((y_roof(q[0])-q[1])*.5),.029,y_roof(q[0])-q[1],.029,STEEL)
                block(q+.127*Y,.117,.18,.117,BLUE)
            q=c+b*.628*side+.163*Y
            block(q,4.52,.082,.092,STEEL,(a,Y,b))
            for x in (-1.51,0,1.51):
                p=q+a*x
                block(p-.084*Y,.30,.139,.187,CARBON,(a,Y,b))
                block(p-.156*Y,.232,.019,.142,LIGHT,(a,Y,b))
flush()

# Tall inset windows at gable ends, a blackened bronze plinth and luminous track display.
for z in (36.51,-8.58):
    for x in np.arange(-9.92,9.94,1.24):
        block((x,y_roof(x)/2,z),.085,y_roof(x),.106,STEEL)
    for h in (.147,.789,4.62,5.057):block((0,h,z),20.36,.086,.1,BRASS if h<1 else STEEL)
    block((0,.106,z),20.31,.209,.24,CARBON)
    for s in (-1,1):
        for x in (6.3,6.62,6.94,7.26,7.58,7.90):
            h=y_roof(x)
            block((s*x,h/2,z+.03),.143,h,.40,WOOD+.73)
        block((s*6.15,2.50,z),.053,4.95,.436,HONEY)
block((0,2.501,35.889),12.33,4.90,.576,BLUE)
block((0,2.552,35.565),12.2,4.65,.134,STEEL)
plane(np.array([0.,2.54,35.488]),Y*2.232,X*5.99,SCREEN)
block((0,.198,35.619),12.63,.395,1.22,CARBON)
block((0,.413,35.619),12.68,.042,1.226,HONEY)
# Inset media at the entrance faces back toward visitors walking out.
block((0,2.314,-8.548),8.4,4.728,.393,BLUE)
block((0,.165,-8.354),8.54,.292,.388,STEEL)
for s in (-1,1):
    for i in range(6):
        block((s*(4.3+i*.32),2.27,-8.366),.213,4.54,.45,WOOD+.15*i)
    block((s*4.087,2.27,-8.29),.055,4.54,.099,CYAN)

# Original extended geometric letterforms, outlined and extruded in world space.
alphabet={
 'V':[[[0,1],[.35,0],[.61,0],[.96,1]]],
 'R':[[[.05,0],[.05,1],[.76,1],[.92,.875],[.92,.66],[.76,.512],[.05,.512]],[[.475,.512],[.94,0]]],
 'A':[[[0,0],[.392,1],[.604,1],[1,0]],[[.142,.355],[.858,.355]]],
 'C':[[[.97,.755],[.97,.898],[.827,1],[.155,1],[.015,.859],[.015,.145],[.155,0],[.827,0],[.97,.112],[.97,.244]]],
 'I':[[[.153,0],[.153,1]]],
 'N':[[[.025,0],[.025,1],[.149,1],[.846,0],[.96,0],[.96,1]]],
 'G':[[[.944,.81],[.944,.91],[.785,1],[.139,1],[.015,.867],[.015,.123],[.143,0],[.812,0],[.955,.137],[.955,.469],[.482,.469]]],
 '1':[[[.013,.775],[.305,1],[.41,1],[.41,0]]],
 '2':[[[.038,.795],[.038,.894],[.172,1],[.758,1],[.909,.875],[.909,.672],[.052,.112],[.052,0],[.968,0]]]
}
def letters(text,y,z,h,sign):
    advances=[.48 if ch=='I' else .72 if ch=='1' else .52 if ch==' ' else 1.305 for ch in text]
    x=-(sum(advances)-.28)*.5
    for j,ch in enumerate(text):
        mat=CYAN if j<2 else LIGHT
        for line in alphabet.get(ch,[]):
            for a,b in zip(line,line[1:]):
                def p(pos):
                    xx,yy=pos
                    return np.array([(x+xx+yy*.125)*h*sign,y+(yy-.5)*h,z])
                start,end=p(a),p(b)
                axis=unit(end-start)
                beam(start-axis*h*.065,end+axis*h*.065,.147*h,.121,mat,Z)
        x+=advances[j]
letters('VR RACING',2.78,35.391,.912,1)
letters('VR 12',2.47,-8.237,1.115,-1)
flush()
# A pair of waterfront promenades, low islands and a staggered skyline.
N=104
for i in range(N):
    angle=i*math.tau/N
    direction=np.array([cos(angle),0.,sin(angle)])
    distance=rng.uniform(139,234)
    p=direction*distance
    width=rng.uniform(7.6,16)
    depth=rng.uniform(9.,18)
    height=rng.uniform(12,49)*(1+.32*sin(angle*7))
    if i%11==0:height+=31
    if p[2]>86 and abs(p[0])<65:height*=.54
    if p[0]>107 and p[2]>-36 and p[2]<56:height*=.41
    p[1]=-8.5+height*.5
    block(p,width,height,depth,CITY+rng.uniform(.02,.95))
    side=1 if i%2 else -1
    if i%3==0 or height>43:
        block(p+Y*height*.5,width*.82,4,depth*.82,CITY+rng.uniform(.02,.94))
        block(p+Y*(height*.5+1.95),width*.83,.18,depth*.83,ICE if i%4 else HONEY)
        block(p+Y*(height*.5+4),.32,4,.32,STEEL)
        block(p+Y*(height*.5+6),.63,.43,.63,RED)
    if i%4==1:
        block(p+direction*(-.28*width),width*.083,height*1.05,depth*.83,CARBON)
    if i%5==2:
        block(p+Y*(height*.5-.69),width+.16,.47,depth+.16,HONEY)
# Long twilit window facades just beyond the waterline.
for j in range(63):
    angle=j*math.tau/63
    tangent=np.array([-sin(angle),0.,cos(angle)])
    outward=np.array([cos(angle),0.,sin(angle)])
    p=outward*116
    h=rng.uniform(5.,14.)
    block(p+Y*(h*.5-8.5),13.3,h,11.75,CITY+rng.random()*.88,(tangent,Y,-outward))
    block(p+Y*(-5.451)-outward*6.,12.8,.182,.245,LOW if j%4 else HONEY,(tangent,Y,-outward))
# Suspension bridge crossing the harbour outside the east wall.
for s in (-1,1):
    p=np.array([78.,0.,54*s+7])
    for offset in (-3,3):
        block(p+X*offset+Y*4.6,1.17,29.,1.344,GLAZE)
        block(p+X*(offset-.61)+Y*11,.21,15.,.61,HONEY)
        block(p+X*offset+Y*19.1,.6,.351,.53,RED)
    for h in (2.15,13,17.2):block(p+Y*h,6.79,.78,.94,STEEL)
block((78,1.47,7),8.31,.92,219,BLUE)
block((73.78,1.73,7),.136,.169,219,HONEY)
for j in range(-36,37):
    def cable(k):
        delta=abs(abs(k)-18)/18
        return np.array([75.,4.33+13.94*(1-delta)**2,k*3+7])
    if j<36:beam(cable(j),cable(j+1),.139,.124,ICE)
    end=cable(j)
    beam(end,np.array([75.,1.93,end[2]]),.072,.07,CABLE)
    block(end,.29,.219,.27,LIGHT)
flush()
# Reflecting basin, powered by the same sunset gradient as the visible sky.
plane(np.array([0.,-7.67,10.]),Z*254,X*254,WATER)
# An enclosed volume leaves no slice of imported sky in peripheral VR views.
block((0.,15.,8.),489,340,489,SKY)
flush()

# The edge of each bay has a narrow trough planted with slender travellers' palms.
for s in (-1,1):
    for j,z in enumerate((-6.,3.76,8.23,15.79,20.23,30.11,34.59)):
        origin=np.array([s*9.52,0,z])
        block(origin+.29*Y,.675,.571,.94,STRUT)
        block(origin+.576*Y,.704,.047,.97,BRASS)
        block(origin+.608*Y,.623,.031,.89,CARBON)
        for k in range(13):
            a=k*2.4+z*.47
            toward=sin(a)*X+cos(a)*Z
            side=unit(np.cross(toward,Y))
            q=origin+toward*rng.uniform(.02,.255)+Y*.61
            height=rng.uniform(.61,1.61)*(1.26 if k<3 else 1.)
            spread=rng.uniform(.24,.575)
            stem=q+Y*(height*.38)+toward*.102
            mid=q+Y*(height*.8)+toward*spread*.55
            high=q+Y*height+toward*spread*.86
            tip=q+Y*(height-.127)+toward*spread
            beam(q,stem,.024,.028,LEAF+.12)
            c=LEAF+rng.uniform(.13,.88)
            for l in [-1,1]:
                m=mid+side*.126*l-Y*.055
                h=high+side*.074*l-Y*.021
                face([stem,m,mid],c)
                face([mid,m,h,high],c)
                face([high,h,tip],c)
flush()

if __name__=='__main__':
    dst=Path(sys.argv[1]) if len(sys.argv)>1 else Path('../../VR_Racing_R14_Playtest/Assets/NEW_R10/Resources/R147HallGeometry.bytes')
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
