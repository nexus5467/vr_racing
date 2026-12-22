import numpy as np
from pathlib import Path
from scipy.signal import butter,sosfiltfilt
from scipy.io import wavfile
folder=Path('../../VR_Racing_R10_Playtest/Assets/NEW_R10/Resources')
def bed(src,title,a,b,freq,blend):
 x=np.fromfile(src+'.raw','<f4')[round(a*48000):round(b*48000)]
 x=sosfiltfilt(butter(4,freq,fs=48000,btype='bandpass',output='sos'),x)
 n=round(blend*48000)
 if n:
  t=np.linspace(0,np.pi/2,n);x[:n]=x[:n]*np.sin(t)+x[-n:]*np.cos(t);x=x[:-n]
 else:
  x[:1900]*=np.linspace(0,1,1900);x[-17000:]*=np.linspace(1,0,17000)
 x=np.tanh(x/x.std()*.17)
 wavfile.write(folder/(title+'.wav'),48000,np.rint(x*31450).astype('i2'))
 print(title,len(x)/48000,np.max(abs(x)))
bed('432508','R10Pulse',19.59,20.84,[44,407],.233)
bed('678961','R10Lift',2.578,3.983,[68,2480],0)
