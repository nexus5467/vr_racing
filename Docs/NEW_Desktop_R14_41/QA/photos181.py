from pathlib import Path
import re,sys,csv,shutil,json
import numpy as np
from PIL import Image
d=Path('../../VR_Art/R14_41_NEW')
q=d/'QA';frames=d/'Frames';rep=d/'Reports'
def out(p,s):
 p.write_bytes(('\n'.join(a.rstrip() for a in s.splitlines())+'\n').encode())
def log(n):
 a=Path(n+'.log').read_text('utf-8',errors='replace')
 assert 'ROUND BENCH done=True' in a and not re.search('^FAIL |Shader error|Exception:|error CS',a,re.M),n
 return a
def image(p,outp):
 with Image.open(p) as im:
  assert im.size[0]>=1000 and im.width*9==im.height*16,(p,im.size)
  pic=np.array(im.convert('RGB'),dtype=np.int16)
  assert pic.std()>5,p
 shutil.copyfile(p,outp)
 return pic
if 'frames' in sys.argv:
 groups=[]
 def group(title,nav,note):
  groups.append(dict(title=title,nav=nav,note=note,items=[]))
 def pair(title,name,key,suffix='jpg',note=''):
  rec=dict(title=title,note=note)
  for v in ['Old','New']:
   src=Path(name.format(v)+'.'+suffix)
   f=frames/(v+key+'.'+suffix)
   pic=image(src,f)
   rec[v.lower()]='Frames/'+f.name
   if v=='Old':old=pic
   else:
    changed=int((np.abs(pic-old).max(2)>8).sum())
    print(key,changed)
  groups[-1]['items'].append(rec)
 for v in ['Old','New']:
  for label in ('Gallery181'+v,'StreetCam181'+v+'ArcPhoto','Screen181'+v+'MeterQHDNightNative','StreetCam181'+v+'NightArcPhoto'):
   t=log(label)
   if label.startswith('StreetCam') and v=='New':assert 'R181 shops atlas=1024' in t
   out(rep/(label+'.txt'),'\n'.join(l for l in t.splitlines() if l.startswith(('R181 ','R180 ','R179 ','R178 ','R177 ','R176 ','R175 ','R174 ','R173 ','R172 ','R170 ','ROUND BENCH done'))))
 group('812 · 车身接缝与曲面','展厅','先看车身全貌，再用放大镜沿翼子板、轮眉和前保险杠查看高光。局部重接原有网格，未增加面数。')
 for key,title in [('Front','整车'),('Corner','前保险杠'),('Arch','轮眉'),('Gleam','前翼子板'),('Hood','引擎盖'),('TailLens','车尾'),('Haunch','后翼子板')]:
  pair(title,'Gallery181{}'+key,key,'png')
 group('812 · 赛道检视','局部网格','晴天室外检视机位，车辆处于比赛状态。赛道上的其他车辆可能遮挡部分轮廓。')
 for key,title in [('Bumper','前杠'),('Fender','前翼子板'),('RearHaunch','后轮拱'),('Hood150','车头'),('Lamp150','前大灯'),('Arch150','前轮侧视'),('Tail150','低角度车尾')]:
  pair(title,'StreetCam181{}ArcPhoto_'+key,'On'+key)
 for env,label in [('', '街道日景'),('Night','街道雨夜')]:
  group('城市 · '+label,label,'同一地点的赛道检查相机。查看店牌字形、橱窗商品、座凳和植栽，日景与雨夜共用同一批商铺。')
  for key,title in [('Row','街道全景'),('Florist','花店'),('Fizz','汽水店'),('Garage','车房'),('Cafe','咖啡店'),('Vinyl','唱片店'),('Boulevard76','出发区'),('Boulevard225','候坐区'),('Boulevard314','街角')]:
   pair(title,'StreetCam181{}'+env+'ArcPhoto_'+key,env+key)
 group('雨夜八车 · 驾驶席','驾驶位','计时画面使用 2560 × 1440 原生极致档，驾驶位与近景小图使用独立截图回放。按采样序号对齐，雨刮相位及左右车流可能不同。')
 for t,title in [(425,'起步'),(840,'入弯')]:
  pair(title,'Screen181{}MeterQHDNightNative_View'+str(t),'Rain'+str(t),'png')
 for env,title in [('Night','雨夜'),('','白天')]:
  for kind,name in [('Pilot','驾驶视角'),('Panel206','仪表')]:
   pair(title+name,'SeatWheel181'+env+'{}_0_'+kind,env+kind)
 out(Path('Groups181.json'),json.dumps(groups,ensure_ascii=False,indent=2))
