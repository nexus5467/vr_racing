"""Render Tuanjie test frames with the existing Headland theme."""
from fractions import Fraction
from pathlib import Path
import numpy as np,av,sys
from scipy.io import wavfile
from scipy.signal import resample_poly
art=Path('../../VR_Art/R14_NEW')
def test(frame):
 rgb=frame.to_ndarray(format='rgb24')[::4,::4]
 assert ((rgb[:,:,0]>228)&(rgb[:,:,1]<22)&(rgb[:,:,2]>224)).mean()<.001
 assert rgb.mean()>10 and rgb.std()>9,(round(rgb.mean(),1),round(rgb.std(),1))
def render():
 tag='Steering'
 rate,count=24,48
 seconds=count*12//rate
 dest=art/'NEW_R14_Steering_24s.mp4'
 hz,q=wavfile.read('../R9/HeadlandMaster.wav')
 print(tag,hz,q.shape,q.dtype)
 if q.ndim==1:q=np.repeat(q[:,None],2,axis=1)
 q=q.astype(np.float32)
 if abs(q).max()<=1:q*=32767
 audio=resample_poly(q,48000,hz,axis=0)[48000*16:]
 audio=np.tile(audio,(seconds*48000//len(audio)+1,1))[:seconds*48000]
 audio*=.71
 fade=18000
 audio[:fade]*=np.linspace(0,1,fade)[:,None]
 audio[-fade*4:]*=np.linspace(1,0,fade*4)[:,None]**2
 audio=np.clip(audio,-32000,32000).astype(np.int16)
 block=48000//rate
 with av.open(str(dest),'w',options={'movflags':'+faststart'}) as mux:
  v=mux.add_stream('libx264',rate=rate)
  v.cctx.width=1280;v.cctx.height=720;v.cctx.pix_fmt='yuv420p'
  v.cctx.options={'crf':'16','g':str(count),'preset':'fast','threads':'6'}
  a=mux.add_stream('aac',rate=48000);a.cctx.layout='stereo';a.cctx.bit_rate=192000
  for j in range(count*12):
   with av.open(str(Path('Online14/garage')/f'Turn{j:04}.jpg')) as src:
    frame=next(src.decode(video=0))
    try:test(frame)
    except AssertionError as e:raise ValueError(tag,j,e)
    pic=frame.reformat(format='yuv420p');pic.pict_type=av.video.frame.PictureType.NONE
    pic.pts=j;pic.time_base=Fraction(1,rate)
    for packet in v.encode(pic):mux.mux(packet)
   au=av.AudioFrame.from_ndarray(np.ascontiguousarray(audio[block*j:block*(j+1)].reshape(1,-1)),format='s16',layout='stereo')
   au.sample_rate=48000;au.pts=j*block;au.time_base=Fraction(1,48000)
   for packet in a.encode(au):mux.mux(packet)
  for packet in v.encode():mux.mux(packet)
  for packet in a.encode():mux.mux(packet)
 with av.open(str(dest)) as clip:
  assert abs(clip.duration-1000000*seconds)<10000 and sum(1 for x in clip.decode(video=0))==12*count
 with av.open(str(dest)) as clip:
  assert abs(sum(x.samples for x in clip.decode(audio=0))-seconds*48000)<1024
 print(tag,seconds,dest.stat().st_size)
if __name__=='__main__':
 render()
