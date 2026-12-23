"""Reconstruct one R14.6 cockpit take from per-frame telemetry.

The soundtrack is an offline render using the project's own 812 engine,
turbo, Velvet12, low exhaust pulse and wind. The pressure estimate uses RPM
and acceleration. No gear flag or spatial mix is available in this export.
"""
from pathlib import Path
from functools import lru_cache
import math
import os
import av
import numpy as np
from scipy.signal import sosfilt

_SOUND = 'UniversalVehicleController/ART/Sounds/'
_MOTOR = ((735,1.36,-8.2),(1790,.86,-4.5))
_TURBO = ((2748,1.65,-9.6),(8302,1.28,-11.))
_V12 = ((420,1.27,-4.4),(806,1.12,-6.8))

@lru_cache(maxsize=1)
def _assets():
    if os.environ.get('VRRACING_ASSETS'):
        return Path(os.environ['VRRACING_ASSETS']).resolve()
    for p in Path(__file__).resolve().parents:
        for a in (p/'Assets',p/'VR_Racing_R14_Playtest'/'Assets'):
            if (a/_SOUND/'Engine_01_High.ogg').is_file():
                return a
    raise FileNotFoundError('Set VRRACING_ASSETS to the project Assets folder')

@lru_cache(maxsize=10)
def _decode(path,sr):
    with av.open(str(_assets()/path)) as stream:
        sampler=av.AudioResampler(format='fltp',layout='mono',rate=sr)
        parts=[r.to_ndarray()[0] for f in stream.decode(audio=0) for r in sampler.resample(f)]
        parts.extend(r.to_ndarray()[0] for r in sampler.resample(None))
    x=np.concatenate(parts).astype(np.float64)
    # Preserve the exact period of each loop and remove boundary jumps.
    size=min(len(x)//2,round(sr*.003))
    fade=np.cos(np.linspace(0,np.pi*.5,size))**2
    gap=(x[-1]-x[0])*.5
    x[:size]+=gap*fade
    x[-size:]-=gap*fade[::-1]
    return np.r_[x,x[0]]

def _lag(values,rate,fps):
    weights=1-np.exp(-np.broadcast_to(rate,values.shape)/fps)
    out=np.empty_like(values)
    last=values[0]
    for k,(v,w) in enumerate(zip(values,weights)):
        last+=(v-last)*w
        out[k]=last
    return out

def _turbine(rpm,gas,fps):
    rev=np.clip(rpm/6600.,0,1)
    levels=np.empty_like(rpm)
    boost=rev[0] if gas[0]>=.20 else 0.
    prev=rpm[0]
    for k,r in enumerate(rev):
        # A fast RPM break approximates the pressure release during an upshift.
        goal=r if gas[k]>=.20 and (prev-rpm[k])*fps<9000 else 0.
        rate=3*r if goal>boost else 10.
        boost+=(goal-boost)*(1-math.exp(-rate/fps))
        levels[k]=boost
        prev=rpm[k]
    return levels

def _eq(bank,params,hz,ratio):
    # Same normalised two peaking sections as the runtime R146Band.
    for channel,(center,q,db) in enumerate(params):
        w=2*math.pi*min(center*ratio,.46*hz)/hz
        a=10**(db/40.)
        alpha=math.sin(w)/(2*q)
        d=1/(1+alpha/a)
        b=-2*math.cos(w)*d
        bank[channel]=[(1+alpha*a)*d,b,(1-alpha*a)*d,1.,b,(1-alpha/a)*d]

def score(rpm,speed,throttle,fps,sr=48000):
    """Return mono float32 with round(nframes * sr / fps) samples, speed in m/s."""
    fps=float(fps)
    sr=int(sr)
    if not math.isfinite(fps) or fps<=0 or sr<8000:
        raise ValueError('Need positive frame rate and audio sample rate >=8000 Hz')
    r,v,g=[np.array(a,dtype=float,copy=True).reshape(-1) for a in (rpm,speed,throttle)]
    if not len(v)==len(g)==len(r):
        raise ValueError('rpm, speed and throttle must have equal frame counts')
    n=round(len(r)*sr/fps)
    out=np.zeros(n,dtype=np.float32)
    if not n:return out
    for a in (r,v,g):
        valid=np.flatnonzero(np.isfinite(a))
        if len(valid)==0:a.fill(0)
        elif len(valid)<len(a):a[:]=np.interp(np.arange(len(a)),valid,a[valid])
    r=np.clip(r,0.,7600.)
    g=np.clip(g,0.,1.)
    road=_lag(np.clip((np.abs(v)-20.)/80.,0.,1.),6,fps)
    active=np.clip(r/600.,0.,1.)
    pitch=.5+np.clip((r-700.)/6300.,0.,1.)
    boost=_turbine(r,g,fps)
    load=np.clip((r/7000.-.26)/.64,0.,1.)
    load=load*load*(3-2*load)
    tone=_lag(.53*.35*(.28+.72*g)*np.clip((r-250)/1000,0.,1.),9,fps)
    exhaust=_lag(.53*.6*.185*(.59+.41*g)*(r>=450),11,fps)
    markers=np.arange(len(r))*(sr/fps)

    def add(name,ratio,gain,params=None,mix=None):
        if not np.any(gain):return
        loop=_decode(name,sr)
        period=len(loop)-1
        phase=0.
        if params:
            bank=np.empty((len(params),6))
            state=np.zeros((len(params),2))
            last=ratio[0]
            amount=_lag(mix,25,fps)
        for start in range(0,n,sr*2):
            end=min(n,start+sr*2)
            index=np.arange(start,end,dtype=np.float64)
            # Continuous phase, including between chunks and across gear drops.
            step=np.interp(index,markers,ratio)
            pos=np.cumsum(step)+phase
            phase=pos[-1]%period
            pos=(pos-step)%period
            k=pos.astype(np.int64)
            x=loop[k]+(loop[k+1]-loop[k])*(pos-k)
            if params:
                wet=np.empty_like(x)
                for j in range(0,len(x),512):
                    stop=min(len(x),j+512)
                    last+=(step[j]-last)*(1-math.exp(-55*(stop-j)/sr))
                    _eq(bank,params,sr,last)
                    wet[j:stop],state=sosfilt(bank,x[j:stop],zi=state)
                x+=(wet-x)*np.interp(index,markers,amount)
            out[start:end]+=x*np.interp(index,markers,gain)

    add(_SOUND+'Engine_01_High.ogg',pitch,active,_MOTOR,.42+.56*load)
    add(_SOUND+'Turbo.ogg',.60+.50*boost,.30*boost,_TURBO,.83+.17*load)
    add('NEW_R09/Audio/Velvet12.wav',_lag(np.clip(r/3300.,.33,2.52),16,fps),
        tone,_V12,.32+.55*load)
    add('NEW_R10/Resources/R10Pulse.wav',_lag(np.clip(.59+r/3850.,.65,2.3),11,fps),exhaust)
    add(_SOUND+'Wind.ogg',.40+1.1*road,.65*road)
    length=min(n//2,round(.016*sr))
    if length:
        ramp=np.sin(np.linspace(0.,np.pi*.5,length))**2
        out[:length]*=ramp
        out[-length:]*=ramp[::-1]
    peak=float(np.max(np.abs(out)))
    if peak>.92:out*=.92/peak
    return out
