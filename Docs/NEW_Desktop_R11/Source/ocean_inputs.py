from pathlib import Path
import numpy as np
from scipy.io import wavfile
from scipy.signal import butter,sosfilt,resample_poly
d=Path('.')
tracks=[]
for f in ['right','routeL']:
 t=np.loadtxt(f+'.csv',delimiter=',');u=t[t[:,0]==5,1:4];assert np.diff(-u[:,0]).min()>0
 tracks.extend([np.interp(np.arange(4100,8901,25),-u[:,0],u[:,i]) for i in (1,2)])
(d/'R11OceanPath.bytes').write_bytes(np.column_stack(tracks).astype('<f4').tobytes())
F,a=wavfile.read('Abyss_Call.wav')
a=a.astype(float)/32768.
if a.ndim==2:a=a.mean(1)
# A shorter descending call with a second resonant band. No imported animal recordings.
t=np.arange(round(F*4.8))/F
x=resample_poly(a[:int(F*6.15)],100,122)[:len(t)]
y=sosfilt(butter(3,[48,920],btype='bandpass',fs=F,output='sos'),x)
x=.68*y+.20*np.roll(y,round(.18*F))+.16*sosfilt(butter(2,[244,620],btype='bandpass',fs=F,output='sos'),y)
x=x*np.minimum(1,t*3)*np.minimum(1,(4.8-t)*.76)
wavfile.write(d/'R11Whale.wav',F,np.rint(x/np.max(abs(x))*27000).astype('i2'))
print(F,len(x),len(tracks[0]))
