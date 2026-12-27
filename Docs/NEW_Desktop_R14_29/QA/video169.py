"""Use the native 30 Hz route capture and engine stereo mix. Preserve time and pitch."""
from pathlib import Path
from fractions import Fraction
import sys,re,av
import numpy as np
# City skid cameras. Raw stereo was captured through AudioRenderer at 20 Hz.
kind='Drift';root=Path('../../VR_Art/R14_29_NEW')
outpath=root/('NEW_R14_29_'+sys.argv[1]+'.mp4')
fps=20;fs=48000;n=fs//fps
paths=[];segments=[];cut=360
for name in sys.argv[2:]:
 work=Path(name+'_take')
 log=Path(name+'.log').read_text('utf8',errors='replace')
 assert 'R166 ROLL 48000 Stereo' in log and 'ROUND BENCH done=True' in log
 timeline=np.loadtxt(work/'edit.csv',delimiter=',')
 shots=sorted(work.glob('F????.jpg'))
 assert np.array_equal(timeline[:,0],np.arange(len(shots)))
 audio=np.fromfile(work/'mix.f32',dtype='<f4').reshape(-1,2)
 assert np.isfinite(audio).all() and int(timeline[-1,1])==len(audio)
 hits=np.nonzero(np.diff(timeline[:,3:6].sum(axis=1),prepend=0)>0)[0]
 assert len(hits)>0
 first=np.clip(hits[0]-48,0,len(shots)-cut)
 end=first+cut
 start=int(timeline[first-1,1]) if first>0 else 0
 take=audio[start:int(timeline[end-1,1])].copy()
 assert len(take)>cut*n-2500 and len(take)<cut*n+2500 and take.std()>.001
 take=take[:cut*n]
 take[:720]*=np.linspace(0,1,720)[:,None];take[-1344:]*=np.linspace(1,0,1344)[:,None]
 segments.append(np.pad(take,((0,max(0,cut*n-len(take))),(0,0))))
 paths.extend(shots[first:end])
 print(name,'shots',len(shots),'cut',first,end,'contacts',hits,'rms',take.std())
count=len(paths)
assert count==360*len(sys.argv[2:])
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
