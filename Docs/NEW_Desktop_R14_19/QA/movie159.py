"""Use the native 30 Hz exhibition capture and engine stereo mix. Preserve time and pitch."""
from pathlib import Path
from fractions import Fraction
import sys,re,av
import numpy as np
work=Path(sys.argv[1])
root=Path('../../VR_Art/R14_19_NEW')
outpath=root/'NEW_R14_19_Entry.mp4'
paths=sorted(work.glob('Take????.jpg'))
log=work.with_suffix('.log').read_text('utf8',errors='replace')
assert 'XRTEST DONE errors=0' in log and 'EXPO AUDIO True 48000 Stereo' in log
fps=30;fs=48000;n=fs//fps
count=len(paths)
assert count>360 and f'XRTEST DONE errors=0 frames={count}' in log
x=np.fromfile(work/'native.f32',dtype='<f4').reshape(-1,2)
miss=count*n-len(x);assert abs(miss)<=2048,miss
assert np.isfinite(x).all() and np.std(x)>.001
x=np.pad(x,((0,max(0,miss)),(0,0)))[:count*n]
x[-6100:]*=np.linspace(1,0,6100)[:,None]
gain=min(.875/abs(x).max(),2.5)
samples=np.rint(32767*x*gain).astype('i2')
cut=int(re.search(r'EXPO cut frame=(\d+)',log).group(1))
print('frames',count,'length',count/fps,'cut',cut,'pad',miss,'gain',gain)
assert np.std(x[:cut*n])>.002 and np.std(x[cut*n:])>.002
with av.open(str(outpath),'w',options={'movflags':'+faststart'}) as out:
 v=out.add_stream('libx264',rate=fps)
 v.cctx.width=1440;v.cctx.height=810;v.cctx.pix_fmt='yuv420p'
 v.cctx.options={'crf':'17','preset':'veryfast','threads':'7','g':'45'}
 a=out.add_stream('aac',rate=fs);a.cctx.layout='stereo';a.cctx.bit_rate=204800
 for i,path in enumerate(paths):
  with av.open(str(path)) as shot:
   q=next(shot.decode(video=0))
   assert q.width==1440 and q.height==810
   if i%6==0:
    z=q.to_ndarray(format='rgb24')[::4,::4]
    assert ((z[:,:,0]>230)&(z[:,:,1]<24)&(z[:,:,2]>222)).mean()<.003,i
    if abs(i-cut)>25 and i<17:assert z.std()>5,i
   p=q.reformat(format='yuv420p');p.pts=i;p.time_base=Fraction(1,fps);p.pict_type=av.video.frame.PictureType.NONE
   for pkt in v.encode(p):out.mux(pkt)
  au=av.AudioFrame.from_ndarray(np.ascontiguousarray(samples[i*n:(i+1)*n].reshape(1,-1)),format='s16',layout='stereo')
  au.sample_rate=fs;au.pts=i*n;au.time_base=Fraction(1,fs)
  for pkt in a.encode(au):out.mux(pkt)
 for pkt in v.encode():out.mux(pkt)
 for pkt in a.encode():out.mux(pkt)
with av.open(str(outpath)) as movie:assert sum(1 for f in movie.decode(video=0))==count
with av.open(str(outpath)) as movie:
 raw=np.concatenate([f.to_ndarray() for f in movie.decode(audio=0)],axis=1)
 assert raw.shape[0]==2 and abs(raw.shape[1]-count*n)<=1024
 assert np.isfinite(raw).all() and np.max(abs(raw))<1
print('verified',outpath,outpath.stat().st_size,'peak',abs(raw).max())
