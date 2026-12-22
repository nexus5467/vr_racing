import av,numpy as np,sys,csv,hashlib
from fractions import Fraction
from pathlib import Path
from scipy.io import wavfile
out=Path('../../VR_Art/R11_NEW')
def buffer(x,f,pts):
 frame=av.AudioFrame.from_ndarray(np.ascontiguousarray(x.reshape(1,-1)),format='s16',layout='stereo')
 frame.sample_rate=f;frame.pts=pts;frame.time_base=Fraction(1,f)
 return frame
if 'music' in sys.argv:
 f,x=wavfile.read('HeadlandMaster.wav')
 assert x.shape==(f*96,2)
 p=out/'NEW_R11_Headland.mp3'
 with av.open(str(p),'w') as mux:
  a=mux.add_stream('libmp3lame',rate=f)
  a.cctx.layout='stereo';a.cctx.bit_rate=256000
  mux.metadata.update(dict(title='Headland',artist='VR Racing',album='R11 · Desktop'))
  for j in range(0,len(x),1152):
   for packet in a.encode(buffer(x[j:j+1152],f,j)):mux.mux(packet)
  for packet in a.encode():mux.mux(packet)
 with av.open(str(p)) as mux:print(p,sum(a.samples for a in mux.decode(audio=0))/f)
def db(x):return round(20*np.log10(max(1e-12,x)),3)
def cut(tag):
 f=48000;fps=20;seconds=60
 raw=np.fromfile(tag+'.f32','<f4').reshape(-1,2)
 n=f*seconds
 assert abs(len(raw)-n)<8192,len(raw)
 assert np.isfinite(raw).all()
 # Keep unity gain and timing. Treat the mixer's last DSP block as a padded tail.
 src=np.pad(raw,((0,max(n-len(raw),0)),(0,0)))[:n]
 data=src.copy()
 with (out/'Reports'/f'{tag}_levels.csv').open('w',newline='') as fp:
  w=csv.writer(fp,lineterminator='\n');w.writerow(['clip','rms_dBFS','peak_dBFS','samples_over_1'])
  for k,block in enumerate(np.split(data,10)):
   w.writerow([k,db(np.sqrt((block**2).mean())),db(abs(block).max()),int((abs(block)>1).sum())])
   block[:1920]*=np.linspace(0,1,1920)[:,None];block[-1920:]*=np.linspace(1,0,1920)[:,None]
 assert src.std()>.001 and abs(src).max()<1.0
 data=np.rint(data*32767).astype('i2')
 p=out/('NEW_R11_'+('Chase' if tag=='after' else 'Cockpit')+'_60s.mp4')
 with av.open(str(p),'w',options={'movflags':'+faststart'}) as mux:
  v=mux.add_stream('libx264',rate=fps)
  v.cctx.width=1280;v.cctx.height=720;v.cctx.pix_fmt='yuv420p';v.cctx.options={'crf':'18','threads':'6','g':'40','preset':'fast'}
  a=mux.add_stream('aac',rate=f)
  a.cctx.layout='stereo';a.cctx.bit_rate=224000
  for j in range(fps*seconds):
   with av.open(str(Path(tag+'Film')/f'{j:04}.jpg')) as img:
    image=next(img.decode(video=0))
    if j%10==0:
     rgb=image.to_ndarray(format='rgb24')[::3,::3]
     mask=(rgb[:,:,0]>228)&(rgb[:,:,1]<20)&(rgb[:,:,2]>224)
     assert mask.mean()<.01,(tag,j,mask.mean())
    pic=image.reformat(format='yuv420p')
    pic.pict_type=av.video.frame.PictureType.NONE;pic.pts=j;pic.time_base=Fraction(1,fps)
   for packet in v.encode(pic):mux.mux(packet)
   sample=buffer(data[j*2400:(j+1)*2400],f,j*2400)
   for packet in a.encode(sample):mux.mux(packet)
  for stream in (v,a):
   for packet in stream.encode():mux.mux(packet)
 with av.open(str(p)) as c:
  assert sum(1 for _ in c.decode(video=0))==fps*seconds and c.duration==seconds*1000000
 with av.open(str(p)) as c:
  ticks=sum(a.samples for a in c.decode(audio=0));assert abs(ticks-n)<1024
 print(p,p.stat().st_size,'samples',len(src),'raw',len(raw),'rms',db(src.std()),'peak',db(abs(src).max()))
for tag in ['left','after']:
 if tag in sys.argv:cut(tag)
