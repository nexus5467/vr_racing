"""Reference tests for the city gate speed envelope and seam projection.
Standard Python 3, no Unity runtime. Does not simulate tire, suspension,
contact, steering or external forces.
"""
import itertools,math,random
def dot(a,b):return sum(x*y for x,y in zip(a,b))
def trail(x,z,speed,angle,dt):
    vx=math.sin(math.radians(angle))*speed
    vz=math.cos(math.radians(angle))*speed
    for _ in range(math.ceil(1.35/dt)):
        vz=min(vz,max(0.,5-z)/max(.18,2*dt))
        desired=max(-4,min(4,-x*.65))
        slide=vx+(desired-vx)*(1-math.exp(-10*dt))
        width=max(7.1,abs(x))
        scale=max(.17,2*dt)
        vx=min((width-x)/scale,max((-width-x)/scale,slide))
        x+=vx*dt;z+=vz*dt
        yield x,z,vx,vz
def gates():
    n=0
    for x,z,speed,angle,dt in itertools.product(
            (-13,-9,-6,0,6,9,13),(-3.5,0,3.5),(0,10,22.2,44,72),
            (-80,-45,-20,0,20,45,80),(.01,.02,.033333,.05)):
        for u,v,lat,fore in trail(x,z,speed,angle,dt):
            assert abs(u)<=max(7.1,abs(x))+.0001 and v<=5.0001
            assert abs(lat)<=max(4,speed)+.001 and 0<=fore<=speed+.001
        n+=1
    return n
def hulls():
    rng=random.Random(161)
    delta=0.
    for _ in range(10000):
        axis=[rng.uniform(-1,1) for _ in range(3)]
        centre=[rng.uniform(-1900,1900) for _ in range(3)]
        extent=[rng.uniform(0,700) for _ in range(3)]
        old=[dot(axis,[c+s*e for c,e,s in zip(centre,extent,signs)]) for signs in itertools.product([-1,1],repeat=3)]
        m=dot(axis,centre)
        r=dot(list(map(abs,axis)),extent)
        delta=max(delta,abs(min(old)-(m-r)),abs(max(old)-(m+r)))
    assert delta<1e-9
    return delta
if __name__=='__main__':
    print(gates(),'gate cases passed')
    print('10000 box projections, worst absolute difference',hulls())
