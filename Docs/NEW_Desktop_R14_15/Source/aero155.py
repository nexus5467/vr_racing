"""Bake R155 812 grille, splitter, rear apron and arch liners in chassis mm.
python aero155.py R155AeroData.bytes  (NumPy only, R10Fleet.Decode format)
"""
import argparse,struct,hashlib
import numpy as np
from pathlib import Path

X,Y,Z=np.eye(3)
vertices=[]
triangles=[]
def dot(x,y):return (x*y).sum(-1)
def unit(x):return x/np.maximum(np.linalg.norm(x,axis=-1,keepdims=True),1e-10)
def ramp(x,a,b):
    u=np.clip((x-a)/(b-a),0,1)
    return u*u*(3-2*u)
def strip(A,B,kind,guide):
    # Separate creased faces, continuous normals along each formed blade.
    a,b=np.asarray(A,float),np.asarray(B,float)
    idx=sum(map(len,vertices))
    j=idx+np.arange(len(a)-1)*2
    t=np.vstack((np.c_[j,j+1,j+2],np.c_[j+1,j+3,j+2]))
    normal=unit(np.cross(b-a,np.gradient((a+b)*.5,axis=0)))
    if np.mean(dot(normal,guide))<0:
        normal*=-1
        t=t[:,::-1]
    assert np.all(np.linalg.norm(normal,axis=1)>.99)
    vertices.append(np.c_[np.stack([a,b],axis=1).reshape(-1,3),np.repeat(normal,2,axis=0),np.full(2*len(a),kind)])
    triangles.append(t)
def edge(P,axis,face,w,depth,metal=2,base=1):
    # Extruded blade with 45-degree front chamfers. Ends are buried in
    # the mounting ring or neighbouring channels.
    P=np.asarray(P);axis=np.asarray(axis);face=np.asarray(face)
    shoulder=min(.95,w*.45)
    a=P-(w-shoulder)*axis;b=P+(w-shoulder)*axis
    c=P-w*axis-shoulder*face;d=P+w*axis-shoulder*face
    strip(a,b,metal,face)
    strip(c,a,base,face-axis)
    strip(b,d,metal,face+axis)
    strip(c-depth*face,c,base,-axis)
    strip(d,d-depth*face,base,axis)

def intake():
    # Shield opening tapers into the bumper near the two brake ducts.
    # Retain the original badge location and allow for the stock struts.
    def node(x,v,z=0):
        x,v=np.broadcast_arrays(x,v)
        x=x*(.836+.164*v)
        a=abs(x/560)
        lo=259+40*a**4
        hi=461-16*a**4
        return np.stack([26+x,lo+v*(hi-lo),2242-.000255*x*x-.0090*x-9*(v-.55)**2-17*(1-v)**3+z],axis=1)
    span=np.linspace(-553,553,38)
    strip(node(span,0,-28),node(span,1,-28),0,Z)
    # Dark vertical blades sit aft of satin aluminium transverse blades.
    for x in np.linspace(-544,544,35):
        edge(node(x,np.linspace(0,1,4),-3.2),X,Z,2.5,18,1,1)
    for u in np.linspace(.025,.975,8):
        edge(node(span,u),Y,Z,2.35,17,2,1)
    span=np.linspace(-555,555,49)
    for v in (0,1):
        edge(node(span,v,2),Y,Z,5.2,26,1,3)
    # Black return running continuously up under the painted bumper.
    # The four stock support tabs sit behind this channel, while the two
    # stock round housings continue to protrude through the front face.
    x=np.linspace(-554,554,57)
    foot=node(x,1,0)
    crest=np.c_[26+x,0*x+485,2240-.000248*x*x-.009*x]
    strip(foot+2*Y,crest,1,Z)
    strip(crest,crest-26*Z,0,Y)
    for side in (-1,1):
        edge(node(side*553,np.linspace(0,1,7),2),X,Z,5,26,1,3)
        # Four swept brake-cooling louvres in each aperture.
        for j in range(4):
            t=np.linspace(0,1,10)
            q=np.c_[26+side*(581+180*t),263+46*j+(j*3-10)*t,2148-134*t-59*t*t-7*side]
            edge(q,Y,Z,3.2,43,1,3)
            strip(q+3*Y-40*Z,q+10*Y-55*Z,0,Y)
        # Rolled outboard extensions at the existing lower corner blades.
        x=np.linspace(540,806,21)
        z=np.interp(x,[540,550,600,650,700,750,800,806],[2268,2261,2228,2190,2152,2108,2043,2035])
        z-=side*(5+(x-540)*.010)
        p=np.c_[26+side*x,171+3*((x-552)/250)**2,z+11]
        edge(p,Y,Z,7,47,3,3)
        strip(p+5*Y,p+6*Y-2*Z,1,Z)
    x=np.linspace(-516,516,55)
    z=np.interp(abs(x),np.arange(12)*50,[2303,2302,2299,2296,2294,2291,2283,2271,2261,2249,2238,2228])
    p=np.c_[26+x,170+2*(x/515)**4,z-.009*x+10]
    edge(p,Y,Z,8,37,3,3)
    edge(p+Y*4+Z,Y,Z,1.1,3,1,1)

def rear():
    # Thin red prismatic reflectors inside the two existing bumper recesses.
    for side in (-1,1):
        t=np.linspace(0,1,31)
        x=470+278*t
        z=np.interp(x,[470,500,550,600,650,700,725,748],[2291,2275,2255,2233,2209,2185,2169,2151])
        p=np.c_[-13+side*x,500+10*t**2,-z-side*(4+3*t)]
        taper=(.48+.52*np.sin(np.pi*t)**.48)[:,None]
        edge(p,taper*Y,-Z,11,23,3,1)
        edge(p-2.3*Z,taper*Y,-Z,7.6,7,6,6)
        # Exhaust shoulders with an exposed satin edge and a deep carbon return.
        x=np.linspace(478,739,22)
        z=np.interp(x,[465,500,550,600,650,700,750,770],[2318,2318,2301,2279,2255,2230,2200,2178])
        q=np.c_[-13+side*x,459-3*((x-478)/261)**2,-z-side*6-8]
        edge(q,Y,-Z,7.5,36,3,3)
        edge(q-4*Y-1.3*Z,Y,-Z,1.5,2,1,1)
        # Deep continuation of existing diffuser strakes. The polished
        # leading edges terminate beneath the central black crossmember.
        for cross in (False,True):
            if not cross:
                q=np.array([[103,193,1990],[132,219,2180],[160,250,2277],[169,280,2318],[176,314,2337],[187,367,2343],[199,419,2336]],float)
                depth=54
            else:
                q=np.array([[371,218,1990],[397,226,2145],[412,247,2216],[424,269,2252],[431,305,2256],[442,365,2245]],float)
                depth=48
            q[:,0]=-13+q[:,0]*side
            q[:,2]=-q[:,2]-side*3
            edge(q,X,-Z,5.8,depth,1,3)
            strip(q+depth*Z*.92+4*X,q+Z*(depth+51)+4*X,3,X)
    # Swept bridge where the diffuser meets the rear apron.
    x=np.linspace(-461,461,49)
    z=np.interp(abs(x),[0,150,210,300,400,460],[2355,2351,2340,2328,2313,2300])+.010*x
    p=np.c_[-13+x,428-4*(x/461)**2,-z]
    edge(p,Y,-Z,8,31,3,3)
    edge(p-Y*3-Z*1.3,Y,-Z,1.4,3,1,1)

def arches():
    # Measured outer x at 0.2 rad increments on the asymmetric painted lips.
    # Hoop radii clear the swept tyre section at nominal hub height. Front
    # backwalls are recessed farther inboard to permit steering yaw.
    arc={
      (1,-1):[964,965,969,967,961,960,959,959,958,956,953,949,944,938,931,920,904],
      (1,1):[995,998,1001,999,995,995,996,996,996,996,994,991,987,982,975,966,950],
      (-1,-1):[944,950,971,980,993,993,993,988,987,984,986,985,984,986,987,953,934],
      (-1,1):[928,933,954,964,978,978,980,977,978,976,979,978,982,986,985,951,932]}
    for (axle,s),values in arc.items():
        front=axle==1
        base=397 if front else 407
        hub=np.array([830 if front else 850,323.3 if front else 331.9,axle*1357.7])
        t=np.linspace(-1.824,1.82,78)
        v=np.c_[0*t,np.cos(t),np.sin(t)]
        width=np.interp(t,np.linspace(-1.6,1.6,17),values)-(23 if front else 25)
        width-=ramp(abs(t),1.36,1.83)*(77 if front else 64)
        wall=445 if front else 550
        def ring(x,r):
            return np.asarray(x).reshape(-1,1)*s*X+hub[1]*Y+hub[2]*Z+v*r
        # Outer folded weather seal, felt body, embossed drainage ribs and
        # an inboard closure. No front or rear axle geometry is displaced.
        shoulder=base-1 if front else base+13
        cross=[(width+2,base+14),(width+2,base+3),(width,base),(width-8,base),
               (width-10,base+3),(width-24,base+3),(width-27,base+1),
               (width-31,base+1),(width-34,base+4),(width-62,base+4),
               (width-66,base+2),(width-70,base+2),(width-74,base+5),
               (wall+38,shoulder),(wall+8,shoulder-3),(wall,base-14),(wall,12)]
        for k,((x,r),(x2,r2)) in enumerate(zip(cross,cross[1:])):
            guide=s*X if k in (0,15) else -v
            strip(ring(x,r),ring(x2,r2),5 if k in (0,1,2,5,6,9,10) else 4,guide)
        # Turn the upper felt panel inward over the rear of the front
        # wheel cavity. This masks the underside of the hood at low views.
        if front:
            band=slice(20,59)
            strip(ring(wall+21,base-7)[band],ring(wall+107,base-1)[band],4,-v[band])
        # Pressed transverse channels terminate inside the two moulded rings.
        for j in [8,18,29,46,57,68]:
            c=v[j];b=np.array([0,-c[2],c[1]])
            q=ring(width-76,base+5)[j];z=ring(wall+42,shoulder-1)[j]
            path=np.linspace(q,z,4)-c*3
            edge(path,b,-c,3.3,7,5,4)

def build():
    vertices.clear()
    triangles.clear()
    for fn in (intake,rear,arches):
        start=sum(map(len,triangles))
        fn()
        print(fn.__name__,sum(map(len,triangles))-start,'triangles')
    a=np.vstack(vertices);a[:,:3]*=.001
    t=np.vstack(triangles)
    area=np.cross(a[t[:,1],:3]-a[t[:,0],:3],a[t[:,2],:3]-a[t[:,0],:3])
    assert (np.linalg.norm(area,axis=1)>1e-11).all()
    flipped=dot(area,a[t,3:6].mean(1))<0
    t[flipped]=t[flipped,::-1]
    assert len(a)<65536 and t.size<400000 and np.isfinite(a).all() and np.ptp(a[t,6],axis=1).max()==0
    out=struct.pack('<ii',len(a),t.size)+a.astype('<f4').tobytes()+t.astype('<i4').tobytes()
    print(len(a),'vertices',len(t),'triangles',len(out),'bytes',hashlib.sha256(out).hexdigest())
    return out

if __name__=='__main__':
    cli=argparse.ArgumentParser(description=__doc__)
    cli.add_argument('output',type=Path)
    args=cli.parse_args()
    args.output.write_bytes(build())
