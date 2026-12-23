"""Three 16-second previews at source loudness, for listening outside the game.
Usage: python preview.py directory_with_R147_ogg_files output.mp3
"""
import av
import numpy as np
from pathlib import Path
import sys

fs=44100
mix=np.zeros((2,fs*48),np.float32)
for k,(song,offset) in enumerate([('Afterglow',60/108*4*24),('Switchback',60/144*4*4),('LowTide',60/198*6*30)]):
    with av.open(str(Path(sys.argv[1])/('R147'+song+'.ogg'))) as encoded:
        source=np.hstack([frame.to_ndarray() for frame in encoded.decode(audio=0)])
    i=round(offset*fs)
    first=16*k
    a=max(0,first-.5)
    b=min(48,first+16.5)
    l,r=round(a*fs),round(b*fs)
    sample=source[:,i:i+r-l].copy()
    attack=round((1 if k else .1)*fs)
    release=round((1 if k!=2 else 1.2)*fs)
    sample[:,:attack]*=np.sin(np.linspace(0,np.pi/2,attack))**2
    sample[:,-release:]*=np.cos(np.linspace(0,np.pi/2,release))**2
    mix[:,l:r]+=sample
assert np.max(abs(mix))<.96
with av.open(str(sys.argv[2]),'w',format='mp3') as encoded:
    channel=encoded.add_stream('libmp3lame',rate=fs)
    channel.codec_context.layout='stereo'
    channel.codec_context.bit_rate=192000
    for i in range(0,mix.shape[1],fs):
        frame=av.AudioFrame.from_ndarray(np.ascontiguousarray(mix[:,i:i+fs]),layout='stereo',format='fltp')
        frame.sample_rate=fs
        for packet in channel.encode(frame):encoded.mux(packet)
    for packet in channel.encode(None):encoded.mux(packet)
with av.open(str(sys.argv[2])) as encoded:
    check=np.hstack([frame.to_ndarray() for frame in encoded.decode(audio=0)])
assert check.shape==mix.shape and np.max(abs(check))<1
print('Duration',check.shape[1]/fs,'s, peak',20*np.log10(np.max(abs(check))),'dBFS')
