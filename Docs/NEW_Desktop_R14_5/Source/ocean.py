"""NEW R14.5. Mono voices for runtime 3D placement.
Usage: python ocean.py path/to/Assets outdir
Only the project's previously synthesised R08 and R11 sounds are inputs.
"""
from pathlib import Path
import sys
import numpy as np
from scipy.io import wavfile
from scipy.interpolate import PchipInterpolator
from scipy.signal import butter,sosfilt,fftconvolve,resample_poly

assets=Path(sys.argv[1])
out=Path(sys.argv[2])
out.mkdir(parents=True,exist_ok=True)
fs=48000
rng=np.random.default_rng(1453721)
def read(n):
 f,x=wavfile.read(assets/n)
 assert f==fs and x.dtype==np.int16 and x.ndim==1
 return x.astype(np.float64)/32768
escort=read('NEW_R10/Resources/R11Whale.wav')
hero=read('NEW_R08_Highland/Audio/Abyss_Call.wav')
def norm(x):return x/np.sqrt(np.mean(x*x))
def osc(p):return np.sin(2*np.pi*p)
def bp(x,a,b):return sosfilt(butter(3,[a,b],fs=fs,output='sos',btype='bandpass'),x)
def start(seconds):
 global t,T
 T=seconds
 t=np.arange(round(seconds*fs))/fs
def texture(a,b):return norm(bp(rng.standard_normal(len(t)),a,b))
def shape(points):return PchipInterpolator(*np.array(points).T)(t/T)
def envelope(a,b,c,d):
 fade=lambda p:np.sin(np.pi*.5*np.clip(p,0,1))**2
 return fade((t-a)/(b-a))*fade((d-t)/(d-c))
def layer(x,ratio,shift,lo,hi):
 z=resample_poly(x,100,round(100*ratio))
 i=int(round(shift*fs))
 y=np.zeros_like(t)
 y[i:]=z[:len(y)-i] if len(z)>=len(y)-i else np.pad(z,(0,len(y)-i-len(z)))
 return norm(bp(y,lo,hi))
def finish(name,dry,peak,air):
 # Gate the direct path early, keep diffuse early arrivals and a long dark tail.
 y=dry.copy()
 for delay,gain in [(.083,.08),(.216,.121),(.404,.083),(.807,.054),(1.139,.038)]:
  k=round(fs*delay)
  y[k:]+=bp(dry[:-k],41,830)*gain
 ir=texture(74,1170)*np.exp(-2.49*t)*np.minimum(1,9*t)
 ir=ir[:2*fs];ir=ir/np.linalg.norm(ir)
 y+=air*fftconvolve(dry,ir)[:len(t)]
 y=bp(y,36,3000)
 y=np.tanh(.31*norm(y))*envelope(0,.035,T-.68,T)
 y*=peak/np.max(abs(y))
 z=np.rint(y*32767).astype('<i2')
 assert z[0]==z[-1]==0 and np.max(abs(z))<28600
 wavfile.write(out/('R145'+name+'.wav'),fs,z)
 print(name,T,'s peak %.1f / RMS %.1f dBFS  dominant %.1f Hz'%(20*np.log10(abs(y).max()),10*np.log10(np.mean(y*y)),np.argmax(abs(np.fft.rfft(y)))/T))
def song(name,duration,contour,delay,pitch):
 start(duration)
 # Two staggered arches sing over the filtered low part of the older call.
 f=shape(contour)*(1+.007*texture(.6,2.1)+.0018*texture(7,18))
 p=np.cumsum(f)/fs
 volume=envelope(.07,T*.23,T*.48,T*.82)
 w=shape([(0,0),(.28,.75),(.39,.87),(.46,.46),(.6,.85),(.79,.31),(1,0)])
 vibrato=osc(t*2.45+.63*osc(t*.21))
 breath=texture(245,834)
 body=osc(p+.011*vibrato)+.26*osc(p*2+.23+.013*breath)+.16*osc(p*3+.09*vibrato)
 echo=envelope(T*.29,T*.53,T*.60,T*.84)*osc(np.cumsum(f*1.51+.31*vibrato)/fs)
 original=layer(escort,pitch,delay,45,165)
 v=volume*(w*body+.16*original+.08*texture(64,180)+.037*breath)+echo*.21
 finish(name,v,.69,.024)
song('Reef',6.8,[(0,112),(.23,164),(.37,151),(.53,188),(.65,173),(.81,113),(1,97)],.27,1.12)
song('Answer',5.9,[(0,185),(.21,165),(.34,127),(.51,121),(.56,123),(.69,100),(.84,112),(1,89)],.06,.89)
song('Arc',6.6,[(0,94),(.15,112),(.28,129),(.43,124),(.59,151),(.75,108),(1,68)],.11,1.01)
start(9.25)
# Primary. A slow uneven pressure pulse and subharmonic bellow, plus a
# delayed filtered shadow of the original project call.
f=shape([(0,45),(.17,66),(.28,59),(.39,47),(.46,51),(.56,67),(.68,49),(.8,42),(1,34)])
f*=1+.013*texture(.89,5.5)+.006*texture(8,41)
p=np.cumsum(f)/fs
e=shape([(0,0),(.08,.17),(.16,.51),(.32,.74),(.409,.29),(.55,1),(.63,.84),(.72,.53),(.87,0),(1,0)])
pulse=.79+.13*osc(p*.193+.19*osc(t*.67))+.06*texture(4,12.5)
g=texture(132,588)
bell=osc(p)+.47*osc(p*1.97+.095*g)+.37*osc(p*3+.024*g)+.18*osc(p*5.02+.043*g)
roar=(bell+.39*texture(48,127)+.16*g+.047*texture(680,1325))*pulse
v=e*(roar+.24*layer(hero,.92,.124,52,413))+.092*envelope(.06,.8,1.9,4.8)*texture(50,141)
finish('Trench',v,.78,.013)
start(4.8)
# Pressure wash and fine eddy hiss remain separate for a position-timed flyby.
e=shape([(0,0),(.13,.18),(.28,1),(.4,.68),(.53,.74),(.65,.36),(.81,.03),(.94,0),(1,0)])
roll=texture(44,115)+.51*texture(136,295)+.14*texture(335,734)
rush=texture(425,1280)+.5*texture(1530,2440)
sweep=osc(np.cumsum(np.linspace(98,45,len(t)))/fs)
v=e*(roll+.24*sweep)+.32*rush*envelope(.51,1.16,1.43,2.65)
finish('Wake',v,.63,.014)
