from pathlib import Path
from fractions import Fraction
import av,numpy as np,csv
dest=Path('../../VR_Art/R11_NEW/NEW_R11_Garage_40s.mp4')
with av.open(str(dest),'w',options={'movflags':'+faststart'}) as mux:
 v=mux.add_stream('libx264',rate=30)
 v.cctx.width=1280;v.cctx.height=720;v.cctx.pix_fmt='yuv420p'
 v.cctx.options={'crf':'17','g':'60','preset':'fast','threads':'5'}
 for j in range(1200):
  with av.open(str(Path('garage')/f'Film{j:04}.jpg')) as source:
   frame=next(source.decode(video=0))
   rgb=frame.to_ndarray(format='rgb24')[::4,::4]
   bad=(rgb[:,:,0]>228)&(rgb[:,:,1]<20)&(rgb[:,:,2]>224)
   assert bad.mean()<.001,(j,bad.mean())
   assert rgb.mean()>28 and rgb.std()>26,(j,rgb.mean(),rgb.std())
   pic=frame.reformat(format='yuv420p');pic.pict_type=av.video.frame.PictureType.NONE
   pic.pts=j;pic.time_base=Fraction(1,30)
   for packet in v.encode(pic):mux.mux(packet)
 for packet in v.encode():mux.mux(packet)
with av.open(str(dest)) as clip: assert clip.duration==40000000 and sum(1 for i in clip.decode(video=0))==1200
print('garage',dest.stat().st_size)
