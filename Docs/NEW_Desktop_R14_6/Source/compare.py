"""Offline comparison of 812 steady-state engine layers, not a recording.
python compare.py path/to/Assets out_folder

Uses the actual game clips and script gains. Leaves the same headroom in
both passes. No wind, tyre, BGM, spatial attenuation or vehicle acoustics.
"""
from pathlib import Path
import sys,csv
import numpy as np
import av
from scipy.io import wavfile
from scipy.signal import lfilter,welch

FS=48000
def decode(p):
    with av.open(str(p)) as container:
        rs=av.AudioResampler(format='fltp',layout='mono',rate=FS)
        frames=[a.to_ndarray()[0] for frame in container.decode(audio=0) for a in rs.resample(frame)]
        frames.extend(a.to_ndarray()[0] for a in rs.resample(None))
        return np.concatenate(frames).astype(np.float64)
def eq(x,center,q,db):
    w=2*np.pi*min(center,.46*FS)/FS
    gain=10**(db/40)
    alpha=np.sin(w)/(2*q)
    b=[1+alpha*gain,-2*np.cos(w),1-alpha*gain]
    a=[1+alpha/gain,-2*np.cos(w),1-alpha/gain]
    return lfilter(b,a,x)
def test(rpm,turbo,clips):
    # Cabin, full throttle, dry day, default accents. The R10Pulse layer is
    # unchanged in both passes. Every source has the same phase in A and B.
    t=np.clip((rpm/7000-.26)/.64,0,1)
    load=t*t*(3-2*t)
    layers=[
        ('Engine_01_High',.5+(rpm-700)/6300,1,.42+.56*load,[(735,1.36,-8.2),(1790,.86,-4.5)]),
        ('Turbo',.6+.5*turbo,.30*turbo,.83+.17*load,[(2748,1.65,-9.6),(8302,1.28,-11)]),
        ('Velvet12',rpm/3300,.53*.35,.32+.55*load,[(420,1.27,-4.4),(806,1.12,-6.8)]),
        ('R10Pulse',min(2.3,.59+rpm/3850),.53*.6*.185,0,[])]
    dry=0;wet=0
    for name,pitch,volume,amount,filters in layers:
        data=clips[name]
        index=(np.arange(4*FS)*pitch)%len(data)
        x=np.interp(index,np.arange(len(data)+1),np.r_[data,data[0]])*volume
        y=x
        for f,q,db in filters:y=eq(y,f*pitch,q,db)
        dry=dry+x
        wet=wet+(x+(y-x)*amount)
    return dry[FS//2:],wet[FS//2:]
def bands(x):
    f,p=welch(x,FS,nperseg=16384)
    return np.asarray([10*np.log10(max(1e-12,np.sum(p[(a<=f)&(f<b)])*f[1])) for a,b in [(45,300),(300,600),(600,1500),(1500,4000),(4000,11000)]])
def main(root,out):
    out.mkdir(parents=True,exist_ok=True)
    clips={'Engine_01_High':decode(root/'UniversalVehicleController/ART/Sounds/Engine_01_High.ogg'),
           'Turbo':decode(root/'UniversalVehicleController/ART/Sounds/Turbo.ogg'),
           'Velvet12':decode(next((root/'NEW_R09').rglob('Velvet12.wav'))),
           'R10Pulse':decode(root/'NEW_R10/Resources/R10Pulse.wav')}
    versions=[[],[]]
    with (out/'R146_812_Bands.csv').open('w',newline='',encoding='utf-8') as handle:
        rows=csv.writer(handle,lineterminator='\n')
        rows.writerow(['rpm','turbo','case','45_300','300_600','600_1500','1500_4000','4000_11000'])
        for rpm,turbo in [(2200,.2),(4400,.72),(6500,1.)]:
            before,after=test(rpm,turbo,clips)
            a,b=bands(before),bands(after)
            for case,values in [('before_dBFS',a),('after_dBFS',b),('delta_dB',b-a)]:
                rows.writerow([rpm,turbo,case,*np.round(values,3)])
            print(rpm,'delta dB',np.round(b-a,3))
            for i,signal in enumerate((before,after)):
                fade=np.sin(np.linspace(0,np.pi/2,int(FS*.095)))**2
                signal[:len(fade)]*=fade;signal[-len(fade):]*=fade[::-1]
                versions[i].extend([signal,np.zeros(FS//2)])
    both=[]
    for frames,name in zip(versions,['Before','After']):
        data=np.concatenate(frames)
        peak=max(abs(data))
        assert peak<1
        print(name,'peak dBFS',round(20*np.log10(peak),2))
        pcm=np.rint(data*32767).astype('<i2')
        wavfile.write(out/('R146_812_'+name+'.wav'),FS,pcm)
        both.append(pcm)
    wavfile.write(out/'R146_812_AB.wav',FS,np.concatenate(both))
if __name__=='__main__':main(Path(sys.argv[1]),Path(sys.argv[2]))
