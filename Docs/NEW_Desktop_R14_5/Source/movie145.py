"""Build a 20 Hz Tuanjie preview using telemetry, the source audio bank and a separate creature stem."""
from pathlib import Path
import numpy as np,sys
from scipy.io import wavfile
from scipy.signal import resample_poly
from fractions import Fraction
import av
sys.path.insert(0,str(Path(__file__).parent/'sound145'))
from render_calls import render,FS
def make(root,log,assets,target):
 data=np.loadtxt(root/'film.csv',delimiter=',',skiprows=1)
 t0=data[0,1];count=len(data)
 assert count>1600 and np.max(abs(data[:,1]-t0-np.arange(count)/20))<.002
 stop=t0+count/20
 print('live frames',count,'time',t0,stop)
 bank=assets/'NEW_R10/Resources'
 voices=render(log,t0,stop,bank)
 clock=np.arange(count*2400,dtype='f8')/FS
 def track(name):
  r,raw=wavfile.read(assets/('NEW_R09/Audio/'+name+'.wav'))
  return resample_poly(raw.astype('f4')/32768.,160,147,axis=0)
 current=track('Thermocline');engine=track('Velvet12')
 duck=np.interp(clock,data[:,1]-t0,data[:,7]).astype('f4')
 speed=np.interp(clock,data[:,1]-t0,data[:,6]).astype('f4')
 tone=np.cumsum(np.clip(speed/3300,.33,2.52),dtype='f8')%len(engine)
 j=tone.astype('i4');fraction=(tone-j).astype('f4')
 power=(engine[j]*(1-fraction)+engine[(j+1)%len(engine)]*fraction)*.082*(1-.39*duck)
 background=np.resize(current,(len(voices),2))*(.127*(1-.52*duck))[:,None]
 sound=voices+background+power[:,None]
 assert np.isfinite(sound).all()
 ramp=16384;sound[:ramp]*=np.linspace(0,1,ramp)[:,None];sound[-ramp:]*=np.linspace(1,0,ramp)[:,None]
 volume=min(.80/abs(sound).max(),2.6)
 sound=np.rint(sound*32767*volume).astype('i2')
 print('mix gain',volume,'peak',abs(sound).max())
 dest=target/'NEW_R14_5_DeepSea.mp4'
 with av.open(str(dest),'w',options={'movflags':'+faststart'}) as out:
  v=out.add_stream('libx264',rate=20)
  v.cctx.width=1280;v.cctx.height=720;v.cctx.pix_fmt='yuv420p'
  v.cctx.options={'crf':'18','preset':'veryfast','threads':'6','g':'40'}
  a=out.add_stream('aac',rate=FS);a.cctx.layout='stereo';a.cctx.bit_rate=192000
  for i in range(count):
   with av.open(str(root/'left'/f'Pass{i:04}.jpg')) as f:
    q=next(f.decode(video=0))
    if i%8==0:
     z=q.to_ndarray(format='rgb24')[::5,::5]
     assert q.width==1280 and q.height==720 and z.std()>4,i
     assert ((z[:,:,0]>230)&(z[:,:,1]<24)&(z[:,:,2]>222)).mean()<.001,i
    p=q.reformat(format='yuv420p');p.pts=i;p.time_base=Fraction(1,20);p.pict_type=av.video.frame.PictureType.NONE
    for pkt in v.encode(p):out.mux(pkt)
   au=av.AudioFrame.from_ndarray(np.ascontiguousarray(sound[i*2400:(i+1)*2400].reshape(1,-1)),format='s16',layout='stereo')
   au.sample_rate=FS;au.pts=i*2400;au.time_base=Fraction(1,FS)
   for pkt in a.encode(au):out.mux(pkt)
  for pkt in v.encode():out.mux(pkt)
  for pkt in a.encode():out.mux(pkt)
 with av.open(str(dest)) as clip:assert sum(1 for f in clip.decode(video=0))==count
 with av.open(str(dest)) as clip:assert abs(sum(f.samples for f in clip.decode(audio=0))-count*2400)<=1024
 print('verified',count,count/20,dest.stat().st_size)
if __name__=='__main__':make(*[Path(q) for q in sys.argv[1:]])
