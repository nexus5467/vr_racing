"""Use the native 30 Hz exhibition capture and engine stereo mix. Preserve time and pitch."""
from pathlib import Path
from fractions import Fraction
import sys,re,av
import numpy as np
work=Path(sys.argv[1])
root=Path('../../VR_Art/R14_19_NEW')
ride=work.name.startswith('Cockpit')
kind='Cockpit' if ride else 'Drive'
outpath=root/('NEW_R14_19_'+kind+'.mp4')
paths=sorted((work/'frames').glob('T????.jpg'))
log=work.with_suffix('.log').read_text('utf8',errors='replace')
assert ('ROUND DONE frames=2160' if ride else 'ROUND FINISH') in log and 'AUDIO True 48000 Stereo' in log
fps=30 if ride else 20
fs=48000;n=fs//fps
count=len(paths);cut=180 if ride else 60
assert count==(2160 if ride else 720)
marks=np.loadtxt(work/'clips.csv',delimiter=',')
assert len(marks)==count and np.array_equal(marks[:,0],np.arange(count))
x=np.fromfile(work/'native.f32',dtype='<f4').reshape(-1,2)
assert np.isfinite(x).all() and int(marks[-1,1])==len(x)
segments=[];prev=0
for idx in range(cut,len(paths)+1,cut):
 end=int(marks[idx-1,1]);take=x[prev:end].copy();prev=end
 missing=cut*n-len(take)
 assert abs(missing)<=2048 and np.std(take)>.001
 take=take[:cut*n]
 take[:720]*=np.linspace(0,1,720)[:,None];take[-1344:]*=np.linspace(1,0,1344)[:,None]
 segments.append(np.pad(take,((0,max(0,missing)),(0,0))))
 print(kind,idx,'correction',missing,'rms',np.std(take),'peak',np.max(abs(take)))
x=np.concatenate(segments)
gain=min(.84/abs(x).max(),1.5)
print('gain',gain)
samples=np.rint(32767*x*gain).astype('i2')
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
