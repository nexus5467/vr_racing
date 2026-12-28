"""Standalone algebra tests for the NEW R14.45 visual rig. No Unity dependency."""
import math

flanges=(253,227,247,259,217,235,251,246,239,207,243,196)
clamp=lambda v: max(0,min(1,v))
largest=error=0
samples=0
for mm in flanges:
    cap=.0055+.0025*clamp((259-mm)/63)
    for half in (.092,.13,.162):
        for deg in range(-35,36,5):
            camber=math.radians(deg)
            planeX=math.sin(camber)*half*.325/(.125*.332)
            planeR=math.cos(camber)
            for sign in (-1,1):
                for rad in (mm/1000,mm/1000+.002,.289,.312,.321,.325):
                    p=clamp((rad-mm/1000-.002)/max(.04,.316-mm/1000))
                    dx=sign*cap*.125/half*p*p*(3-2*p)
                    radial=-dx*planeX*planeR/max(.22,planeR*planeR)
                    length=abs(dx)*half/.125
                    if rad<=mm/1000+.002:assert length<=1e-14
                    assert length<=cap+1e-12
                    largest=max(largest,length)
                    error=max(error,abs(planeX*dx+planeR*radial))
                    samples+=1
assert error<1e-12
print(f"tyreSamples={samples} peakSideMm={1000*largest:.3f} planeError={error:.3e}")
for fps in (30,60,72,90,120,144,240):
    def ramp(initial,target,k,seconds):
        x=initial
        for tick in range(round(fps*seconds)):
            x+=(target-x)*(1-math.exp(-k/fps))
        return x
    assert abs(ramp(0,.013,12,.5)-.013*(1-math.exp(-6)))<1e-9
    assert abs(ramp(.008,0,15,.5)-.008*math.exp(-7.5))<1e-9
    assert abs(ramp(0,-.0055,24,.5)+.0055*(1-math.exp(-12)))<1e-9
    # Critically damped steering rack follows sign reversals inside its stops.
    x=speed=0
    for target in (3.4,-3.4,0):
        for _ in range(fps//2):
            dx=x-target
            t=(speed+25*dx)/fps
            speed=(speed-25*t)*math.exp(-25/fps)
            x=target+(dx+t)*math.exp(-25/fps)
            assert abs(x)<=3.4+1e-9
    assert abs(x)<.001
print('7 update rates passed. Residual lateral deflection after 200 ms = %.3f%%'%(100*math.exp(-3)))
