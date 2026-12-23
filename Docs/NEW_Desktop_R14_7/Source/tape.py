"""Original R14.7 radio music. NumPy, SciPy and PyAV, no input samples.
Run python tape.py <output directory> [Afterglow Switchback LowTide].
All note events are in beats. Loop tails wrap to the start of the score.
"""
from pathlib import Path
import sys, math
import numpy as np
from scipy.signal import butter,sosfilt,fftconvolve
import av

FS=44100
def hz(m):return 440*2**((m-69)/12)
def sin(x):return np.sin(2*np.pi*x)
def sec(d):return np.arange(round(d*FS))/FS
def tilt(x,band,mode='bandpass'):
    return sosfilt(butter(2,band,btype=mode,fs=FS,output='sos'),x,axis=0)
def air(t,lo,hi):
    a=tilt(rand.normal(size=len(t)),[lo,hi])
    return a/max(1e-8,np.std(a))
def gate(t,d,a,r):
    return np.minimum(1,t/a)*np.minimum(1,(d-t)/r)
def begin(seed,bpm,bars,meter):
    global rand,beat,total,music,drums,melody,bass
    rand=np.random.default_rng(seed)
    beat=60/bpm
    total=round(bars*meter*beat*FS)
    music,drums,melody,bass=[np.zeros((total,2),'f') for _ in range(4)]
def place(bus,t,x,vol=1,pan=0):
    start=round(t*beat*FS)%total
    cut=min(len(x),total-start)
    y=x[:,None]*np.sqrt([.5-.5*pan,.5+.5*pan])*vol
    bus[start:start+cut]+=y[:cut]
    if cut<len(x):bus[:len(x)-cut]+=y[cut:]
def play(bus,at,midi,d,voice,level,pan=0):
    d*=beat
    t=sec(d)
    f=hz(midi)
    p=f*t
    if voice=='juno':
        q=p+.047*sin(.35*t)
        s=0
        for k in [-.0042,.0029]:
            v=q+k*p+rand.random()
            s+=sin(v)+.49*sin(2*v)+.25*sin(3*v)+.15*sin(4*v)+.067*sin(6*v)
        x=.57*s*gate(t,d,.22,.42)
    elif voice=='reed':
        v=p-.27*min(2,f/300)*(1-np.exp(-29*t))+.029*sin(t*5.11)*np.clip((t-.092)*4,0,1)
        x=(sin(v)+.41*sin(v*2+.08)+.20*sin(v*3)*np.exp(-3*t)+.12*sin(v*.5))*gate(t,d,.024,.123)
        x*=.67+.33*np.exp(-3.4*t)
    elif voice=='bass':
        v=p+.18*(1-np.exp(-27*t))
        s=sin(v)+.42*sin(v*2+.06)+(.22*sin(3*v)+.11*sin(4*v))*np.exp(-6*t)
        x=np.tanh(s*1.47)*gate(t,d,.009,.062)*np.exp(-.46*t/d)
    elif voice=='brush':
        v=p+.11*sin(t*1.9)*np.clip(t-.05,0,.6)
        x=sin(v)+.42*sin(v*1.99+.018*sin(4*t))+.17*sin(v*3.01)
        x=(x+.038*air(t,240,1430))*gate(t,d,.77,1.15)**1.45
    elif voice=='keys':
        v=p+.056*sin(2*p+.3)*np.exp(-2.85*t)
        x=(sin(v)+.26*sin(2.003*p)*np.exp(-3*t)+.12*sin(3.97*p)*np.exp(-4.5*t))
        x*=gate(t,d,.006,.11)*np.exp(-2.3*t/d)
    elif voice=='tine':
        x=(sin(p+.097*sin(2.001*p)*np.exp(-3*t))+.18*sin(3.02*p)*np.exp(-7*t))
        x*=gate(t,d,.007,.092)*np.exp(-4.3*t/d)
    elif voice=='felt':
        v=p+.02*sin(3.6*t)
        hammer=air(t,900,2710)*np.exp(-66*t)*.067
        x=sin(v)+.49*sin(p*2.001)*np.exp(-.8*t)+.21*sin(p*3.002)*np.exp(-1.2*t)
        x+=.15*sin(p*4.006)*np.exp(-2.1*t)+.25*sin(v*1.004)+hammer
        x*=gate(t,d,.011,.33)*(.72*np.exp(-2.74*t/d)+.28*np.exp(-3.2*t))
    else:raise KeyError(voice)
    place(bus,at,x,level,pan)
def hit(kind,at,v,pan=0):
    if kind=='k':
        t=sec(.44);p=t*50+2.1*(1-np.exp(-44*t))+.24*(1-np.exp(-157*t))
        x=(sin(p)+.29*sin(2*p)*np.exp(-33*t)+.114*air(t,780,3900)*np.exp(-86*t))*np.exp(-11*t)
    elif kind=='s':
        t=sec(.26);p=t*184+.59*(1-np.exp(-67*t))
        x=(.67*sin(p)+.26*sin(1.76*p))*np.exp(-23*t)+.58*air(t,1470,8600)*np.exp(-18*t)+.34*air(t,620,3010)*np.exp(-12*t)
    elif kind=='c':
        t=sec(.36)
        x=air(t,865,5100)*(.73*np.exp(-13*t)+np.exp(-76*(t%.012))*(t<.041))
    elif kind=='h' or kind=='o':
        t=sec(.24);x=(air(t,6180,12800)+.22*air(t,3410,6710))*np.exp(-t*(46 if kind=='h' else 15))
    elif kind=='r':
        t=sec(.14);x=(.5*sin(375*t)+.46*sin(841*t)+.25*air(t,420,5500))*np.exp(-53*t)
    else:raise KeyError(kind)
    place(drums,at,x*gate(t,t[-1],.001,.013),v,pan)
def bloom(bus,d,gain):
    t=sec(d)
    for k in range(2):
        ir=air(t,190,5120)*np.exp(-t*5.9/d)*np.clip((t-.026)*16,0,1)
        ir/=np.linalg.norm(ir)
        echo=fftconvolve(bus[:,k],ir)
        bus[:,k]+=gain*echo[:total];bus[:len(echo)-total,k]+=gain*echo[total:]
def level(x,target):
    x*=target/max(1e-8,np.sqrt(np.mean(x*x)))
def bounce(bus,beats,level):
    bus+=level*np.roll(bus[:,::-1],round(FS*beat*beats),axis=0)
def master(folder,name,levels,room,duck):
    bloom(melody,room,.39 if room>4 else .21)
    bloom(music,room,.27 if room>4 else .14)
    for track,target in zip([music,drums,melody,bass],levels):
        level(track,target)
    if duck:
        u=(np.arange(total)/(FS*beat))%1
        pump=1-duck*(np.exp(-u*8)+np.clip((u-.975)/.025,0,1))
        music[:]*=pump[:,None];bass[:]*=pump[:,None]
    # High-pass rumble and a gently saturated stereo tape bus. The first
    # second is filtered with context from the end of the same loop.
    bus=(music+drums+melody+bass).astype('f')
    bus=tilt(np.vstack((bus[-FS:],bus)),[34,14400])[FS:]
    level(bus,.154)
    bus=.84*np.tanh(bus/.84)
    save(folder/('R147'+name+'.ogg'),bus)
def save(path,data):
    with av.open(str(path),mode='w',format='ogg') as stream:
        music_stream=stream.add_stream('vorbis',rate=FS)
        codec=music_stream.codec_context
        codec.layout='stereo';codec.options={'strict':'-2'};codec.bit_rate=178000
        for j in range(0,len(data),FS):
            frame=av.AudioFrame.from_ndarray(np.ascontiguousarray(data[j:j+FS].T,dtype='f'),format='fltp',layout='stereo')
            frame.sample_rate=FS
            for packet in music_stream.encode(frame):stream.mux(packet)
        for packet in music_stream.encode(None):stream.mux(packet)
    with av.open(str(path)) as a:
        x=np.hstack([frame.to_ndarray() for frame in a.decode(audio=0)])
    assert x.shape[0]==2 and abs(x.shape[1]-len(data))<2048
    assert np.max(abs(x))<.995 and np.std(x[0]-x[1])>.009
    print(name_from(path),len(data)/FS,'seconds peak %.2f rms %.2f dBFS'%(20*np.log10(abs(x).max()),10*np.log10(np.mean(x*x))),flush=True)
def name_from(path):return path.name

def afterglow(out):
    # 108 bpm, eight-bar call and response in C minor.
    begin(14701,108,40,4)
    chords=[(36,[48,55,58,63,67]),(32,[51,55,60,63,68]),(39,[51,55,58,65,67]),(34,[53,58,60,62,65]),
            (29,[48,53,56,60,63]),(32,[48,55,60,63,68]),(34,[50,53,58,62,65]),(31,[50,55,59,62,65])]
    tune=[
      [(0,72,1.3),(1.5,75,.48),(2,79,.9),(3.25,77,.55)],
      [(0,75,1.4),(1.75,72,.75),(2.75,70,1.05)],
      [(.5,67,.48),(1,70,1),(2,75,.68),(2.75,77,1.1)],
      [(0,74,1.65),(2.25,70,.48),(2.75,72,.62),(3.5,74,.45)],
      [(0,75,.86),(1,72,.57),(1.75,68,1.5),(3.5,70,.41)],
      [(0,72,1.4),(1.5,75,1),(2.75,79,.88)],
      [(0,77,1.16),(1.5,74,.41),(2,70,1.57)],
      [(.25,67,.48),(.75,71,.7),(1.5,74,1.34)]]
    for b in range(40):
        root,c=chords[b%8];bar=4*b
        airy=16<=b<20 or b>=38
        for j,n in enumerate(c):
            play(music,bar+.013*j,n,4.59,'juno',.46-.047*j,[-.58,.39,.12,-.3,.55][j])
        for j,k in enumerate([0,1,3,1,2,1,4,2]):
            if airy or (b%4==3 and j>4):continue
            play(music,bar+.5*j,c[k]+12,.685,'tine',.36 if j%2 else .24,.41*(-1)**j)
        if b<16 or b>=20:
            for j,n,d in tune[b%8]:
                play(melody,bar+j,n,d,'reed',.76 if b>=8 else .53,-.07)
                if b in range(24,38):play(melody,bar+j+.02,n-12,d+.22,'keys',.48,.29)
        if airy:
            play(bass,bar,root,3.91,'bass',.46)
            continue
        for j,k,d in [(0,0,.69),(.75,12,.26),(1.25,0,.63),(2,0,.46),(2.5,12,.25),(3,7,.55),(3.75,12,.23)]:
            play(bass,bar+j,root+k,d,'bass',.77 if not k else .41)
        for j in range(4):
            if b%8==7 and j>1:break
            hit('k',bar+j,1.19 if j==0 else 1)
            if j%2:hit('c',bar+j+.009,.41,-.17);hit('s',bar+j,.39,.11)
            hit('o',bar+j+.5,.118,.38)
            if b>3:hit('h',bar+j+.77,.071,-.34)
        if b%8==7:
            for j in range(4):hit('s',bar+2.5+j*.25,.21+j*.086,-.31+.2*j)
    bounce(melody,.75,.24);bounce(melody,1.5,.099)
    master(out,'Afterglow',[.075,.087,.056,.077],3.4,.22)

def switchback(out):
    # Broken drums and short electric piano figures in E Dorian.
    begin(14702,144,56,4)
    chords=[(28,[52,55,59,62,66]),(35,[54,57,59,62,66]),(33,[49,55,59,64,69]),(38,[50,54,57,61,64]),
            (28,[55,59,62,64,66]),(31,[55,59,62,69,71]),(33,[52,55,59,61,64]),(35,[54,57,61,64,66])]
    hooks=[[(.28,76),(.75,79),(1.5,78),(1.84,76),(2.35,71),(3.5,74)],
           [(.25,71),(.54,74),(1.26,76),(2.54,74),(3.28,69)],
           [(0,69),(.82,73),(1.26,76),(2.26,79),(3,76)],
           [(.55,78),(1,76),(1.75,74),(2.75,69)],
           [(0,67),(.5,71),(1.75,74),(2.25,76),(3.5,79)],
           [(.26,78),(.75,74),(1.32,71),(2.8,69)],
           [(.5,76),(1,73),(2.26,71),(2.8,69),(3.27,67)],
           [(0,66),(1.25,69),(2,71),(3.52,74)]]
    for b in range(56):
        i=b%8;root,c=chords[i];bar=b*4
        bridge=24<=b<32
        for j in ([0,1.75,2.75] if b%2==0 else [.52,1.5,3.26]):
            for k,n in enumerate(c):
                play(music,bar+j+.014*k,n,1.46 if bridge else .83,'keys',.53-k*.047,(-1)**k*.28)
        if bridge or b>=40:
            for j,n in enumerate(c[:4]):play(music,bar,n,4.3,'juno',.08,.24*(-1)**j)
        if b<16 or b>=24:
            for j,n in hooks[i]:
                play(melody,bar+j,n-12 if bridge else n,1.25,'tine',.56,.19)
                play(melody,bar+j+.022,n-12,.85,'keys',.65,-.22)
        for j,k,d in [(0,0,.75),(1.25,0,.34),(1.75,12,.62),(2.72,7,.34),(3.25,0,.71)]:
            if bridge and j not in (0,1.75):continue
            play(bass,bar+j,root+k,d,'bass',.79 if not k else .57)
        if bridge and b<28:
            hit('r',bar+3.52,.76,-.35)
            continue
        for j in [[0,1.75,2.51],[0,.76,2.24,3.52],[0,1.53,2.76],[0,2.01,2.55]][i%4]:
            hit('k',bar+j,1.01 if j==0 else .79)
        for j in [1.02,3.01]:
            hit('s',bar+j,.92,.07);hit('c',bar+j+.024,.14,-.32)
        for j in ([.53,1.8,3.82] if i%2 else [.79,2.27]):
            hit('s',bar+j,.185,-.28)
        for j in range(16):
            if j%4==3 and b%2==0:continue
            hit('o' if j==10 else 'h',bar+j*.25+(j%2)*.038,[.095,.05,.14,.064][j%4],[-.31,.24,.29,-.11][j%4])
        if i in (3,7):
            for j in range(5):hit('r',bar+3+j*.16,.14+j*.081,.37-.2*j)
    bounce(melody,.5,.207);bounce(melody,1.5,.13)
    master(out,'Switchback',[.068,.097,.05,.083],1.63,.059)

def lowtide(out):
    # A six-eight nocturne. Piano, bowed chords, gentle tuned glass.
    begin(14703,198,48,6)
    chords=[(38,[50,54,57,61,64]),(33,[52,57,59,61,64]),(35,[50,54,57,61,66]),(30,[49,52,54,57,61]),
            (31,[47,50,54,57,62]),(38,[50,57,59,62,66]),(28,[47,50,55,59,64]),(33,[49,52,57,59,64])]
    tune=[
      [(0,74,3.4),(4,69,2)],[(1,71,2.8),(4,73,1.3),(5,69,2)],
      [(0,66,4),(4,62,2)],[(0,64,2),(2,66,2.3),(4,69,2.4)],
      [(0,71,3.6),(3,74,1.7),(5,76,2.5)],[(0,78,3.1),(3,76,1.3),(4,74,2.1)],
      [(0,71,3),(3,69,2),(5,67,2)],[(0,64,4.5),(4,61,2.3)]]
    for b in range(48):
        at=6*b;root,c=chords[b%8]
        for k,n in enumerate(c):
            play(music,at-.7+.19*k,n,9.4,'brush',.39-k*.038,[-.29,.65,-.58,.45,-.19][k])
        if b not in (15,31,47):
            for j,k in enumerate([0,1,3,2,4,3]):
                if j%3==2 and b%2==1:continue
                play(music,at+j+rand.uniform(-.023,.023),c[k],3.5,'felt',.49-.04*j,.29*sin(j*.21))
        play(bass,at,root,7.75,'brush',.55)
        if 16<=b<24:
            for j in (0,3.06):
                play(melody,at+j,c[(b+int(j))%5]+12,6.5,'tine',.46,.27*(-1)**b)
        else:
            for k,(j,n,d) in enumerate(tune[b%8]):
                play(melody,at+j,n,d+1.8,'felt',.86 if j<1 else .68,.04)
                if b>=28:play(melody,at+j+.025,n-12,d+1.4,'tine',.29,-.21)
        if 8<=b<40:
            hit('k',at,.34)
            hit('r',at+3.03,.23,.32)
            hit('h',at+4.96,.035,-.4)
        if b%4==3:
            t=sec(2.66)
            place(music,at+1,air(t,900,2800)*gate(t,2.66,1.32,1.34)**2,.032,.64*(-1)**(b//4))
    bounce(melody,2,.16);bounce(melody,4,.057)
    master(out,'LowTide',[.093,.029,.064,.052],6.18,0)

if __name__=='__main__':
    folder=Path(sys.argv[1]);folder.mkdir(parents=True,exist_ok=True)
    songs={'Afterglow':afterglow,'Switchback':switchback,'LowTide':lowtide}
    for k in sys.argv[2:] or songs:songs[k](folder)
