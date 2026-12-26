"""Build original bilingual signs. Python 3.10+, Pillow, Microsoft YaHei Bold,
Bahnschrift. Optional font paths can be supplied explicitly. No fonts packaged."""
from PIL import Image,ImageDraw,ImageFont
from pathlib import Path
import sys,zlib
dst=Path(sys.argv[1])
zh=ImageFont.truetype(sys.argv[2] if len(sys.argv)>2 else 'msyhbd.ttc',136)
en=ImageFont.truetype(sys.argv[3] if len(sys.argv)>3 else 'bahnschrift.ttf',45)
W,H=768,256
im=Image.new('L',(W,H*4))
for row,(han,latin) in enumerate([('观景','VISTA'),('直行','MAIN'),('飞跃','JUMP'),('平桥','BRIDGE')]):
 board=Image.new('L',(W,H));d=ImageDraw.Draw(board)
 def line(pts,w,c=255):d.line(pts,fill=c,width=w,joint='curve')
 def label(x,y,phrase,font,gap):
  sizes=[font.getlength(a) for a in phrase]
  x-=(sum(sizes)+(len(sizes)-1)*gap)*.5
  for ch,adv in zip(phrase,sizes):
   d.text((x+adv*.5,y),ch,fill=255,font=font,stroke_width=1,anchor='mm')
   x+=adv+gap
 label(375,92,han,zh,20)
 label(375,193,latin,en,11)
 # Distinct symbols allow the player to read the panels without text.
 if row==0:
  line([(36,176),(102,80),(170,176),(36,176)],10)
  line([(119,106),(147,70),(203,176),(168,176)],9)
  line([(75,124),(92,118),(106,127),(120,115)],9)
  d.ellipse((40,63,70,93),fill=255)
 elif row==1:
  line([(57,191),(85,61)],14);line([(176,191),(149,61)],14)
  for u in range(67,190,46):line([(117,u),(117,u+25)],11)
 elif row==2:
  d.polygon([(36,171),(97,136),(97,184),(36,184)],fill=255)
  d.polygon([(153,153),(207,171),(207,184),(153,184)],fill=255)
  line([(49,125),(84,103),(116,94),(151,96),(185,112)],9)
  d.polygon([(191,120),(161,120),(182,94)],fill=255)
 else:
  line([(31,132),(203,132)],14)
  for i in (56,176):line([(i,73),(i,180)],12)
  line([(35,117),(56,81),(89,106),(117,112),(145,106),(176,81),(201,117)],8)
 # Lane arrows
 if row==1:line([(642,199),(642,65)],27);d.polygon([(575,121),(642,47),(709,121),(675,121),(642,86),(609,121)],255)
 else:
  pts=[(571,65),(699,65),(699,193),(670,193),(670,116),(585,201),(564,180),(649,95),(571,95)]
  d.polygon([(1265-x if row==0 else x,y) for x,y in pts],fill=255)
 im.paste(board,(0,row*H))
dst.mkdir(exist_ok=True)
raw=im.transpose(Image.Transpose.FLIP_TOP_BOTTOM).tobytes()
enc=zlib.compressobj(9,zlib.DEFLATED,-15)
(dst/'R161Waymark.bytes').write_bytes(enc.compress(raw)+enc.flush())
if '--proof' in sys.argv:im.save(dst/'waymark.png')
