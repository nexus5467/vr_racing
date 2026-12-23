"""Extract the NEW R14.5 creature layer from a Tuanjie development log.

Usage: python render_calls.py run.log 462.1 486.1 calls.wav [audio_folder]
Start and end use the Time.time values from the recorded gameplay.
The result follows recorded position, pitch and level with equal-power
stereo panning. It approximates the 3D mixer and excludes other game audio.
"""
import argparse
from pathlib import Path
import re
import numpy as np
from scipy.io import wavfile
from scipy.signal import resample_poly
from fractions import Fraction

FS=48000
pattern=re.compile(r'R145 (call|voice) name=(R145\w+) x=([0-9.-]+) world=([0-9.]+) gain=([0-9.]+) pan=([0-9.-]+) pitch=([0-9.]+)')

def events(log):
    shots=[]
    latest={}
    for line in Path(log).read_text('utf8',errors='replace').splitlines():
        m=pattern.search(line)
        if not m:continue
        event,name,_,when,gain,pan,pitch=m.groups()
        if event=='call':
            latest[name]=[]
            shots.append((name,float(pitch),latest[name]))
        rows=latest.get(name)
        if rows is not None:
            key=(float(when),float(gain),float(pan))
            if rows and key[0]==rows[-1][0]:rows[-1]=key
            else:rows.append(key)
    return shots

def render(log,start,end,folder):
    if end<=start:raise ValueError('end must be later than start')
    shots=events(log)
    if not shots:raise ValueError('No R145 call entries in this log')
    mix=np.zeros((round((end-start)*FS),2),np.float32)
    for name,pitch,keys in shots:
        moment,gain,pan=np.asarray(keys).T
        if moment[0]>=end:continue
        rate,raw=wavfile.read(Path(folder)/(name+'.wav'))
        if raw.ndim!=1 or raw.dtype!=np.int16:raise ValueError(name)
        ratio=Fraction(FS/(rate*pitch)).limit_denominator(1500)
        signal=resample_poly(raw.astype(np.float64)/32768.,ratio.numerator,ratio.denominator)
        offset=round((moment[0]-start)*FS)
        a=max(0,offset)
        b=min(len(mix),offset+len(signal))
        if a>=b:continue
        t=start+np.arange(a,b)/FS
        scale=np.interp(t,moment,gain)
        direction=np.clip(np.interp(t,moment,pan),-1,1)
        x=scale*signal[a-offset:b-offset]
        mix[a:b,0]+=x*np.sqrt(.5-.5*direction)
        mix[a:b,1]+=x*np.sqrt(.5+.5*direction)
        print(name,'world',moment[0],'gain peak',gain.max(),'pan',pan.min(),pan.max())
    return mix

if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument('log',type=Path)
    p.add_argument('start',type=float)
    p.add_argument('end',type=float)
    p.add_argument('wav',type=Path)
    p.add_argument('folder',type=Path,nargs='?',default=Path(__file__).resolve().parent)
    a=p.parse_args()
    mix=render(a.log,a.start,a.end,a.folder)
    peak=np.max(abs(mix))
    if not np.isfinite(peak) or peak>1:raise ValueError('Check overlapping runs or recorded levels')
    print('seconds',len(mix)/FS,'peak dBFS',round(20*np.log10(max(peak,1e-12)),2))
    wavfile.write(a.wav,FS,np.rint(mix*32767).astype('<i2'))
