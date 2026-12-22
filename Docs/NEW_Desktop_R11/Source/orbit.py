from pathlib import Path
from fractions import Fraction
import av
dest=Path('../../VR_Art/R11_NEW/NEW_R11_Body_15s.mp4')
with av.open(str(dest),'w',options={'movflags':'+faststart'}) as mux:
 codec=mux.add_stream('libx264',rate=24)
 codec.cctx.width=1280;codec.cctx.height=720;codec.cctx.pix_fmt='yuv420p'
 codec.cctx.options={'crf':'16','g':'48','preset':'fast','threads':'5'}
 for j in range(360):
  with av.open(str(Path('studioOrbit')/f'{j:04}.jpg')) as source:
   pic=next(source.decode(video=0)).reformat(format='yuv420p');pic.pict_type=av.video.frame.PictureType.NONE
   pic.pts=j;pic.time_base=Fraction(1,24)
   for packet in codec.encode(pic):mux.mux(packet)
 for packet in codec.encode():mux.mux(packet)
with av.open(str(dest)) as clip:
 assert clip.duration==15000000 and sum(1 for i in clip.decode(video=0))==360
print('orbit',dest.stat().st_size)
