"""Numerical cross-check for the dielectric and projector filters in R14.40."""
import math,json
def reflection(c):
    g=math.sqrt(1.2801+c*c)
    rs=(c-g)/(c+g)
    rp=(2.2801*c-g)/(2.2801*c+g)
    return .5*(rs*rs+rp*rp)
def reference(c):
    i=math.acos(c)
    t=math.asin(math.sin(i)/1.51)
    return .5*((math.sin(i-t)/math.sin(i+t))**2+(math.tan(i-t)/math.tan(i+t))**2)
def die(x):
    t=min(1,max(0,(abs(x-.5)-.035)/.285))
    return 1+(.645-t*t*(3-2*t))*.78
steps=10000
power=[reflection(j/steps) for j in range(steps+1)]
error=max(abs(reference(j/steps)-power[j]) for j in range(1,steps))
assert error<1.e-11 and all(a>=b>=0 for a,b in zip(power,power[1:]))
assert power[0]==1 and abs(power[-1]-(.51/2.51)**2)<1.e-12
cells=[die((i+.5)/steps) for i in range(steps)]
assert abs(sum(cells)/len(cells)-1)<1.e-6
print(json.dumps(dict(power_0_45_60_80_90deg=[reflection(math.cos(math.radians(a))) for a in [0,45,60,80,90]],max_reference_error=error,guide_mean=sum(cells)/len(cells),guide_min=min(cells),guide_max=max(cells)),indent=2))
