"""Export the 12 paired R14.18/R14.19 game mix captures, using the same 0 dB
gain and 12/18 ms half-cosine ramps. Source statistics precede the ramps.
Run with VRwork/py/Scripts/python.exe from any directory. Requires NumPy/SciPy.
"""
from pathlib import Path
import csv
import math
import re
import wave
import numpy as np
from scipy.signal import welch

HERE = Path(__file__).resolve().parent
DEST = HERE.parents[1] / 'VR_Art' / 'R14_19_NEW'
RATE, CHANNELS = 48000, 2
GAIN = 1.
ATTACK, RELEASE = 12, 18
MODELS = ['812 GTS', 'V8 FASTBACK', 'ELECTRIC GT', 'HYPERCAR', 'POCKET ROCKET',
          'RALLY HATCH', 'TARGA', 'TRACK DAY', 'WIDEBODY', 'PG86', 'S34', 'GMS 4x4']
def db(x):
    return 20*math.log10(max(1e-12,x))
def rms(x):
    return math.sqrt((x*x).mean())
def get_log(which):
    log=(HERE / ('FlatAfter158.log' if which=='Before' else 'FlatAfter159.log')).read_text(encoding='utf-8-sig',errors='replace')
    assert 'AUDIO True 48000 Stereo' in log, which
    assert 'ROUND DONE errors=0' in log, which
    return log
def telemetry(log):
    event=r'R159 AUDIOCAR slot=(\d+) name=(.+?) model=(\d+) electric=(\w+) shifts=(\d+) fires=(\d+) blocks=(\d+)'
    found={}
    for slot,name,model,ev,changes,pops,blocks in re.findall(event,log):
        assert slot==model and int(blocks)>0
        assert (ev=='True')==(int(slot)==2)
        if ev=='True': assert int(changes)==int(pops)==0
        found[int(slot)]={'Voice':name,'EV':ev,'ShiftEvents':changes,'BackfireEvents':pops,'DSPBlocks':blocks}
    assert len(found)==12
    return found
def measure(path):
    data=np.fromfile(path,dtype='<f4').reshape((-1,CHANNELS)).astype(np.float64)
    assert np.isfinite(data).all() and len(data)>=6*RATE,path
    peak=np.max(abs(data))
    assert .0001<peak<1. and rms(data[:,0]-data[:,1])>.00001,path
    # Mean of the two channels for the accelerating section. Welch spectrum:
    # 4096-sample periodic Hann, 50% overlap, constant detrend, PSD/Hz.
    mono=data[3*RATE:6*RATE].mean(axis=1)
    freq,psd=welch(mono,fs=RATE,window='hann',nperseg=4096,noverlap=2048,
                   detrend='constant',scaling='density')
    total=psd.sum()
    def energy(a,b):
        return psd[(freq>=a)&(freq<b)].sum()/total
    presence=energy(1400,3000)
    bandrms=math.sqrt(presence*total*(RATE/4096))
    stats={'Frames':len(data),'Seconds':len(data)/RATE,'RMS':rms(data),'RMS_dBFS':db(rms(data)),
           'SamplePeak':peak,'SamplePeak_dBFS':db(peak),'Crest_dB':db(peak/rms(data)),
           'ClippedSamples':int(np.count_nonzero(abs(data)>=1.)),
           'StereoDifference_RMS':rms(data[:,0]-data[:,1]),
           'Left_RMS':rms(data[:,0]),'Right_RMS':rms(data[:,1]),
           'Mid_3to6s_RMS':rms(mono),'Mid_3to6s_PeakBin_Hz':freq[psd.argmax()],
           'Mid_3to6s_0_120Hz_pct':100*energy(0,120),
           'Mid_3to6s_120_480Hz_pct':100*energy(120,480),
           'Mid_3to6s_480_1400Hz_pct':100*energy(480,1400),
           'Mid_3to6s_1400_3000Hz_pct':100*presence,
           'Mid_3to6s_3000_24000Hz_pct':100*(1-energy(0,3000)),
           'Mid_3to6s_1400_3000Hz_RMS':bandrms,
           'Mid_3to6s_1400_3000Hz_dBFS':db(bandrms)}
    return data,stats
def export(data,path):
    q=data*GAIN
    def ramp(ms):
        return (.5-.5*np.cos(np.linspace(0,np.pi,ms*RATE//1000)))[:,None]
    attack,release=ramp(ATTACK),ramp(RELEASE)
    q[:len(attack)]*=attack
    q[-len(release):]*=release[::-1]
    pcm=np.rint(q*32768)
    assert pcm.min()>=-32768 and pcm.max()<=32767
    payload=pcm.astype('<i2').tobytes()
    with wave.open(str(path),'wb') as f:
        f.setparams((CHANNELS,2,RATE,len(q),'NONE','not compressed'))
        f.writeframes(payload)
    with wave.open(str(path),'rb') as f:
        assert f.getparams()[:4]==(CHANNELS,2,RATE,len(q))
        assert f.readframes(len(q))==payload and payload[:4]==payload[-4:]==bytes(4)
def main():
    rows=[]
    (DEST/'Sound').mkdir(exist_ok=True)
    (DEST/'Reports').mkdir(exist_ok=True)
    get_log('Before')
    info=telemetry(get_log('After'))
    empty=dict.fromkeys(info[0],'')
    for i,model in enumerate(MODELS):
        for version,tag in [('R14.18','Before'),('R14.19','After')]:
            src=HERE / ('FlatAfter158' if tag=='Before' else 'FlatAfter159') / f'engine{i:02}.f32'
            wav=DEST / 'Sound' / f'{tag}{i:02}.wav'
            data,stats=measure(src)
            export(data,wav)
            row={'Slot':i,'Model':model,'Version':version,'GameMix':wav.relative_to(DEST).as_posix(),
                 'Source':f'{src.parent.name}/{src.name}','Hz':RATE,'Channels':CHANNELS,'PCM_bits':16,
                 'Gain_dB':db(GAIN),'FadeIn_ms':ATTACK,'FadeOut_ms':RELEASE}
            row.update(stats)
            row.update(info[i] if tag=='After' else empty)
            rows.append(row)
    with (DEST/'Reports'/'Audio.csv').open('w',newline='',encoding='utf-8-sig') as f:
        writer=csv.DictWriter(f,fieldnames=rows[0].keys())
        writer.writeheader()
        for row in rows:
            writer.writerow({key:(f'{value:.7f}' if isinstance(value,float) else value) for key,value in row.items()})
    for field in ['RMS','SamplePeak','Seconds','Mid_3to6s_1400_3000Hz_pct','Mid_3to6s_1400_3000Hz_RMS']:
        x=np.array([row[field] for row in rows]).reshape(-1,2)
        print(field,'mean',x.mean(0),'min',x.min(0),'max',x.max(0),'increases',np.where(x[:,1]>x[:,0])[0])
    for code in ['ShiftEvents','BackfireEvents']:
        print(code,sum(int(x[code]) for x in rows[1::2]))
    print('Validated all 24 PCM payloads and headers.')
if __name__=='__main__':main()
