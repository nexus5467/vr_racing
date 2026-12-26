"""R159 reference tests. Python 3 stdlib. Run with the project's Assets directory."""
from pathlib import Path
import csv, io, math, re, struct, sys, zlib

def emit(name, header, rows):
    path = Path(__file__).resolve().parent / name
    with path.open('w', encoding='utf8', newline='') as file:
        writer = csv.writer(file,lineterminator='\n')
        writer.writerow(header.split())
        writer.writerows(rows)

def records(path, front):
    data = path.read_bytes()
    if front: data = zlib.decompress(data,-15)
    f = io.BytesIO(data)
    if front: assert struct.unpack('<i',f.read(4))[0] == 12
    fmt = '<hhh3x' if front else '<fff8x'
    for i in range(12):
        n, m = struct.unpack('<ii',f.read(8))
        assert 3 <= n <= 65535 and m % 3 == 0
        xyz = struct.iter_unpack(fmt, f.read(n*struct.calcsize(fmt)))
        yield list(zip(*xyz))
        f.seek(m*2,1)
    assert f.tell()==len(data)

def clamp(x,a=0,b=1): return min(b,max(a,x))
def smooth(a,b,x):
    u=clamp((x-a)/(b-a))
    return u*u*(3-2*u)
def pair(x,c,r):
    a,b=(clamp(1-((x+s*c)/r)**2)**2 for s in [-1,1])
    return max(a,b)+.24*min(a,b)
def on_axis(d,spacing,y):
    low=max(1-smooth(-.43,.36,-y+.009*d),.29*(1-smooth(.14,1.05,-y)))
    high=1-smooth(-.22,.88,-y-.036*d)
    wide=pair(0,spacing+.043*d,.69+.302*d)
    core=pair(0,spacing+.005*d,.61+.126*d)
    dipped=wide*low*(1-smooth(17,44,d))/(1+.0017*d*d)
    main=core*high*(1-smooth(47,94,d))/(1+.00052*d*d)
    scale=.93*smooth(-3.1,-.87,-y+.077*d)*smooth(.14,2.65,d)
    gain=smooth(4,15,d)*(1-smooth(33,62,d))
    return dipped*scale*(1+.76*gain),(.78*dipped+main*1.26)*scale*(1+.29*gain)
def tail(spacing,y,d=1):
    fall=pair(spacing,spacing,.48+.36*d)*smooth(-.38,.37,d)*(1-smooth(1,7.6,d))/(1+.28*d*d)
    scale=fall*smooth(-2,-.92,-y)*(1-smooth(-.02,.8,-y))*.93
    return .31*scale,1.85*scale
def geometry(assets):
    root=assets/'NEW_R10'
    src=(root/'Runtime/R153Lamps.cs').read_text(encoding='utf-8-sig')
    offsets=re.findall(r'new Vector3\(([^)]+)\)',src.split('StandOffsets = {')[1].split('};')[0])
    front=list(records(root/'Resources/R152FrontOptics.bytes',True))
    rear=list(records(root/'Resources/R152TailFit.bytes',False))
    assert len(front)==len(rear)==len(offsets)==12
    for i,xyz in enumerate(offsets):
        _,oy,oz=[float(v.rstrip('f')) for v in xyz.split(',')]
        xs,ys,zs=front[i]
        spacing=clamp((max(xs)-min(xs))*.00005*.83,.47,.89)
        y=clamp((min(ys)+max(ys))*.00005-oy,.32,1.1)
        head=max(zs)*.0001-oz
        back=min(rear[i][2])-oz
        assert head>1 and back< -1
        lo,hi=on_axis(10,spacing,y)
        farlo,farhi=on_axis(55,spacing,y)
        running,braking=tail(spacing,y)
        assert lo>.38 and hi>lo and farlo==0 and farhi>.2 and braking>running>0
        assert on_axis(95,spacing,y)==(0,0) and tail(spacing,y,8)==(0,0)
        yield [i]+[round(v,5) for v in (spacing,y,head,back,lo,hi,farlo,farhi,running,braking)]

def response():
    for fps in [30,60,90,120]:
        dt=1/fps
        tunnel=adapt=0
        for frame in range(4*fps):
            target=int(frame < 2*fps)
            tunnel+=(target-tunnel)*(1-math.exp(-dt*10))
            adapt+=(tunnel-adapt)*(1-math.exp(-dt*(2.25 if tunnel>adapt else 3.4)))
            if (frame+1)%(fps//10)==0:
                yield [fps,round((frame+1)*dt,3),target,round(tunnel,5),round(adapt,5),
                       round(1-.19*tunnel+.14*adapt,5),round(1-.25*tunnel+.19*adapt,5)]
        assert adapt < .003

if __name__=='__main__':
    if len(sys.argv)!=2:sys.exit('python check.py <project/Assets>')
    emit('Photometry.csv','model halfWidth_m height_m frontZ_m rearZ_m low10 high10 low55 high55 tail1 brake1',
         list(geometry(Path(sys.argv[1]))))
    emit('Adaptation.csv','fps time_s target enclosed adapted roadGain cabinGain',list(response()))
    print('PASS 12 models, open-road pulse at 30/60/90/120 Hz')
