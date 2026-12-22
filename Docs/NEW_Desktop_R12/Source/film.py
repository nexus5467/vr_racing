"""Export the actual camera sweeps with the existing game theme, and a silent steering test."""
from fractions import Fraction
from pathlib import Path
import numpy as np,av,sys
from scipy.io import wavfile
from scipy.signal import resample_poly
art=Path('../../VR_Art/R12_NEW')
def test(frame):
 rgb=frame.to_ndarray(format='rgb24')[::4,::4]
 assert ((rgb[:,:,0]>228)&(rgb[:,:,1]<22)&(rgb[:,:,2]>224)).mean()<.001
 assert rgb.mean()>11 and rgb.std()>9
def render(tour):
 tag='Tour' if tour else 'Film'
 rate,count=(24,84) if tour else (30,60)
 seconds=count*20//rate
 dest=art/('NEW_R12_'+('Tour' if tour else 'Drive')+f'_{seconds}s.mp4')
 if tour:
  hz,q=wavfile.read('../R9/HeadlandMaster.wav')
  audio=resample_poly(q.astype(np.float32),48000,hz,axis=0)[:seconds*48000]*.75
  audio[:24000]*=np.linspace(0,1,24000)[:,None]
  audio[-120000:]*=np.linspace(1,0,120000)[:,None]**2
  audio=np.clip(audio,-32000,32000).astype(np.int16)
 with av.open(str(dest),'w',options={'movflags':'+faststart'}) as mux:
  v=mux.add_stream('libx264',rate=rate)
  v.cctx.width=1280;v.cctx.height=720;v.cctx.pix_fmt='yuv420p'
  v.cctx.options={'crf':'19','g':str(count),'preset':'fast','threads':'6'}
  if tour:
   a=mux.add_stream('aac',rate=48000);a.cctx.layout='stereo';a.cctx.bit_rate=192000
  for j in range(count*20):
   with av.open(str(Path('garage')/f'{tag}{j:04}.jpg')) as src:
    frame=next(src.decode(video=0));test(frame)
    pic=frame.reformat(format='yuv420p');pic.pict_type=av.video.frame.PictureType.NONE
    pic.pts=j;pic.time_base=Fraction(1,rate)
    for packet in v.encode(pic):mux.mux(packet)
   if tour:
    au=av.AudioFrame.from_ndarray(np.ascontiguousarray(audio[2000*j:2000*(j+1)].reshape(1,-1)),format='s16',layout='stereo')
    au.sample_rate=48000;au.pts=j*2000;au.time_base=Fraction(1,48000)
    for packet in a.encode(au):mux.mux(packet)
  for packet in v.encode():mux.mux(packet)
  if tour:
   for packet in a.encode():mux.mux(packet)
 with av.open(str(dest)) as clip:
  assert abs(clip.duration-1000000*seconds)<10000 and sum(1 for x in clip.decode(video=0))==20*count
 if tour:
  with av.open(str(dest)) as clip:
   assert abs(sum(x.samples for x in clip.decode(audio=0))-seconds*48000)<1024
 print(tag,seconds,dest.stat().st_size)
if __name__=='__main__':
 for clip in sys.argv[1:]:render(clip=='tour')
