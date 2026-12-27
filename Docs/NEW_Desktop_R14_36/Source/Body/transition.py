"""First-interior-ring normal change for each of 12 pocket boundary segments.
Run with the R14.36 display mesh or an earlier R14.36 test pass.
"""
from pathlib import Path
from build import read,unit,angle,np,sys,sha256
for path in sys.argv[1:]:
    raw=Path(path).read_bytes();v,t,end=read(raw)
    assert len(v)==98438 and len(t)==184466 and end==len(raw)
    print(sha256(raw).hexdigest())
    for name,start in [('driver',len(v)-2602),('passenger',len(v)-1893)]:
        normal=v[start:start+709,3:6]
        mid=unit(normal[:12]+np.roll(normal[:12],-1,axis=0))
        inside=unit(normal[13:36:2])
        diff=angle(mid,inside)
        print(name,'angle degrees',diff.round(4).tolist(),'max',round(float(diff.max()),4))
