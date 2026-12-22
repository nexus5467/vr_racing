from pathlib import Path
import numpy as np
from scipy.io.wavfile import write
from scipy.signal import butter,sosfilt
d=Path('.')
rng=np.random.default_rng(2281)
f=48000
def random_band(length,lo,hi):
 x=rng.standard_normal(length)
 q=sosfilt(butter(2,[lo,hi],fs=f,btype='bandpass',output='sos'),x)
 return q/q.std()
def store(name,x,peak):
 write(d/(name+'.wav'),f,np.rint(x/np.max(np.abs(x))*peak*32767).astype('<i2'))
t=np.arange(f//2)/f
x=0*t
for start,amp in ((.013,1),(.128,.42),(.167,.15)):
 u=np.maximum(0,t-start)
 v=(1-np.exp(-u*1500))*(u>0)
 x+=amp*v*(.46*random_band(len(t),180,5810)*np.exp(-u*104)+
    .64*random_band(len(t),70,990)*np.exp(-u*36)+
    np.sin(2*np.pi*(u*68+1.3*(1-np.exp(-u*77))))*np.exp(-u*40))
store('R11Cough',np.tanh(x),.76)
f=24000
t=np.arange(10*f)/f
x=.54*random_band(len(t),850,6800)+.37*random_band(len(t),90,740)+.28*random_band(len(t),1700,2210)
for _ in range(1600):
 i=rng.integers(len(t)-1500)
 u=t[:1344]
 x[i:i+len(u)]+=rng.uniform(0,3)*np.sin(2*np.pi*rng.uniform(540,3700)*u)*np.exp(-u*158)*np.minimum(1,u*1000)
x[:6000]=x[:6000]*np.sin(t[:6000]*2*np.pi)+x[-6000:]*np.cos(t[:6000]*2*np.pi)
store('R11Drizzle',x[:-6000],.74)
