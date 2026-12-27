"""Independent geometry check of the initial spray vectors in local road frames.
This exercises curve headings and banks, not an engine simulation."""
from math import sin, cos, radians, ceil, sqrt

def dot(a,b):
    return sum(x*y for x,y in zip(a,b))
def scale(a,k):
    return tuple(x*k for x in a)
def combine(*vectors):
    return tuple(map(sum,zip(*vectors)))
def angular(d):
    return sin(radians(d)),cos(radians(d))

count=0
for yaw in range(-180,180,5):
    sy,cy=angular(yaw)
    for grade in [-14,-7,0,7,14]:
        sg,cg=angular(grade)
        f=(sy*cg,sg,cy*cg)
        r0=(cy,0,-sy)
        n0=(-sy*sg,cg,-cy*sg)
        for bank in [-10,0,10]:
            sb,cb=angular(bank)
            r=combine(scale(r0,cb),scale(n0,sb))
            n=combine(scale(n0,cb),scale(r0,-sb))
            assert abs(dot(f,n))+abs(dot(r,n))+abs(dot(f,r))<1e-6
            for speed in [5,20,40,63]:
                for q in [.05,.47,1]:
                    for s in [-1,1]:
                        for phase in [0,.5,.99]:
                            move=combine(scale(n,1.59+1.87*phase),scale(r,s*(1.07+1.39*q+phase*.89)),scale(f,-speed*(.042+.084*phase)))
                            assert dot(move,f)<0 and dot(move,n)>0 and s*dot(move,r)>0
                            count+=1
print('Initial spray vector combinations passed',count)
for speed,radius in [(15,18),(32,85),(50,240)]:
    # At t=.59 s a newly emitted successor lies on the curved path, while
    # prior particles remain in the fixed frame. Report centreline curvature.
    arc=speed*.59
    offset=radius*(1-cos(arc/radius))
    print('Curve m/s, radius m, separation from original tangent after .59 s (m):',speed,radius,round(offset,3))
def fade(d):
    t=min(1,max(0,(d-1.25)/(3.1-1.25)))
    return t*t*(3-2*t)
print('Head-centred distance gate (m, alpha multiplier)',[(x,round(fade(x),3)) for x in [0,1.25,1.5,2,2.5,3.1,6]])
