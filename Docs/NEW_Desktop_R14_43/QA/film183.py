from pathlib import Path
import numpy as np, av, csv, math,sys
from PIL import Image,ImageDraw,ImageFont
from fractions import Fraction
base='Perf183ReelSkidKeys812'
d=Path('../../VR_Art/R14_43_NEW/Frames');d.mkdir(exist_ok=True)
def read(name):return list(csv.DictReader(Path(name+'.csv').open()))
assert Path(base+'_slide.csv').read_bytes()==Path(base+'POV_slide.csv').read_bytes()
t={int(r['tick']):r for r in read(base+'_slide')}
rows=[t[i] for i in range(120,480)]
def font(size,b=False,mono=False):
 return ImageFont.truetype('C:/Windows/Fonts/'+('consolab.ttf' if mono else 'msyhbd.ttc' if b else 'msyh.ttc'),size)
small=font(19,True);cn=font(24,True);num=font(42,True,True);smallnum=font(21,False,True)
color='#59e1c6';light='#f4f7fa';dim='#a0b8c8';orange='#ffb460';bg='#091725'
intro=Image.new('RGB',(1440,1024),bg)
dd=ImageDraw.Draw(intro)
dd.rectangle((0,808,1440,811),fill=color)
dd.text((35,834),'812 GTS   /   城市三连弯',font=cn,fill=light)
dd.text((36,887),'脚本驾驶回放    ·    同步双视角',font=small,fill=dim)
dd.text((36,954),'R14.43     /     20 FPS',font=smallnum,fill=color)
x0,x1=813,1401
def px(i):return x0+round(i/359*(x1-x0))
def py(r):return 933-int(float(r['slip'])*1.81)
for i in range(3):
 xx=px([53,138,285][i]);dd.line((xx,874,xx,990),fill='#2c4256',width=1)
 dd.text((xx+5,869),str(i+1),font=smallnum,fill='#668598')
for i in [879,933,987]:
 dd.line((x0,i,x1,i),fill='#34485a' if i==933 else '#1b3144',width=1)
dd.text((x0,833),'车身侧滑角',font=small,fill=dim)
dd.text((x1-215,833),'车身朝向与车速方向夹角',font=small,fill=dim)
curve=[(px(i),py(r)) for i,r in enumerate(rows)]
dd.line(curve,fill='#536777',width=3)
a=Path(base+'_take')
snd=np.fromfile(a/'mix.f32',np.float32).reshape(-1,2)[:864000]
assert not np.isnan(snd).any() and len(snd)==864000
finish=d/'NEW_R14_43_812_Drift.mp4'
out=av.open(str(finish),'w',options={'movflags':'+faststart'})
v=out.add_stream('libx264',rate=20)
v.width=1440;v.height=1024;v.pix_fmt='yuv420p';v.options={'crf':'16','preset':'veryfast','threads':'4'}
sound=out.add_stream('aac',rate=48000);sound.layout='stereo';sound.bit_rate=192000
for i,r in enumerate(rows):
 frame=intro.copy()
 fn=f'F{i:04}.jpg'
 with Image.open(a/fn) as im:frame.paste(im,(0,0))
 with Image.open(Path(base+'POV_take')/fn) as im:
  im.thumbnail((416,234),Image.Resampling.LANCZOS);frame.paste(im,(1000,24))
 dr=ImageDraw.Draw(frame)
 dr.rectangle((997,21,1418,260),outline=light,width=3)
 dr.rectangle((998,260,1418,293),fill=bg)
 dr.text((1013,262),'驾驶位',font=small,fill=light)
 dr.text((1315,264),f'{i/20:05.2f} s',font=smallnum,fill=color)
 slip=float(r['slip']);speed=float(r['speed']);steer=float(r['steer']);gas=float(r['pedal'])
 for x,title,value,fill in [(365,'速度   km/h',f'{speed:.1f}',light),(572,'侧滑角   °',f'{slip:+.1f}',color)]:
  dr.text((x,833),title,font=small,fill=dim);dr.text((x,866),value,font=num,fill=fill)
 hb=int(r['hb'])
 dr.rounded_rectangle((365,937,468,989),radius=7,fill=orange if hb else '#21394d')
 dr.text((392,949),'手刹',font=cn,fill=bg if hb else dim)
 dr.text((488,931),'油门',font=small,fill=dim)
 dr.text((635,931),'转向',font=small,fill=dim)
 for x in [489,636]:dr.rounded_rectangle((x,971,x+124,982),radius=4,fill='#2b4051')
 if gas>0:dr.rectangle((489,971,489+124*gas,982),fill=color)
 dx=int(steer*61)
 dr.rectangle((698+min(0,dx),971,698+max(0,dx),982),fill=orange)
 dr.line((698,965,698,988),fill=light,width=2)
 if i:dr.line(curve[:i+1],fill=color,width=3)
 x,y=curve[i];dr.line((x,874,x,990),fill=light,width=2)
 dr.ellipse((x-7,y-7,x+7,y+7),fill=orange,outline=light,width=2)
 if i==63:frame.save(d/'812-preview.jpg',quality=94)
 vf=av.VideoFrame.from_image(frame);vf.pts=i;vf.time_base=Fraction(1,20)
 for p in v.encode(vf):out.mux(p)
 af=av.AudioFrame.from_ndarray(np.ascontiguousarray(snd[i*2400:(i+1)*2400].T),format='fltp',layout='stereo')
 af.pts=i*2400;af.sample_rate=48000;af.time_base=Fraction(1,48000)
 for p in sound.encode(af):out.mux(p)
for stream in [v,sound]:
 for p in stream.encode(None):out.mux(p)
out.close()
with av.open(str(finish)) as player:
 print(finish,finish.stat().st_size,player.duration/1000000,player.streams.video[0].frames,player.streams.audio[0].rate)
 assert sum(1 for _ in player.decode(video=0))==360
