"""Place R148 foley cues from the Tuanjie development log, or audition a demo.
python mix.py <wav_folder> <output.wav> [run.log start end [real|t]]
A mono source-only reconstruction. The actual runtime uses 3D emitters.
"""
from pathlib import Path
import re
import sys
import numpy as np
from scipy.io import wavfile

F=48000
parts=r'R148 foley cue=(\w+) slot=(-?\d+) name=(R148\w+) t=([\d.]+) real=([\d.]+) seconds=([\d.]+) gain=([\d.]+)'
def events(log,clock='real'):
    if clock not in ('real','t'):raise ValueError(clock)
    return [(float(real if clock=='real' else t),name,float(gain))
        for cue,slot,name,t,real,d,gain in re.findall(parts,Path(log).read_text('utf8',errors='replace'))]
def stack(folder,points,start,end):
    y=np.zeros(round((end-start)*F),np.float32)
    for at,name,gain in points:
        fs,x=wavfile.read(Path(folder)/(name+'.wav'))
        assert fs==F and x.ndim==1 and x.dtype==np.int16
        p=round((at-start)*F)
        a=max(p,0);b=min(len(y),p+len(x))
        if b>a:y[a:b]+=x[a-p:b-p]*(gain/32768.)
    return y
def mix(folder,log,start,end,clock='real'):
    return stack(folder,events(log,clock),start,end)
def demo(folder):
    # Audition only. Loading time and movement vary during real gameplay.
    events=[(0,'Step1',.22),(.42,'Step2',.22),(.89,'Step3',.22),
        (1.38,'Unlock',.32),(1.92,'Handle',.37),(2.18,'Open',.4),(3.47,'Close',.54)]
    for offset,voice in [(4.2,'Twelve'),(8.44,'Electric')]:
        events.extend([(offset+.09,'Belt',.39),(offset+.91,voice,.305 if voice=='Electric' else .39),
            (offset+1.48,'Sweep',.109),(offset+3.09,'Radio',.198)])
    return stack(folder,[(t,'R148'+k,g) for t,k,g in events],0,12.5)
if __name__=='__main__':
    folder,out=sys.argv[1:3]
    if len(sys.argv)==3:
        y=demo(folder)
    else:
        y=mix(folder,sys.argv[3],float(sys.argv[4]),float(sys.argv[5]),*sys.argv[6:])
    peak=float(np.max(abs(y)))
    assert 0<peak<1
    print('length',len(y)/F,'peak dBFS',20*np.log10(peak))
    wavfile.write(out,F,np.rint(y*32767).astype('<i2'))
