from pathlib import Path
import re,sys,csv,shutil,json
import numpy as np
from PIL import Image
d=Path('../../VR_Art/R14_42_NEW')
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
  for label in ('Gallery182Live'+v,'StreetCam182'+v+'ArcPhoto','StreetCam182'+v+'NightArcPhoto','Alpine182'+v):
   t=log(label)
   out(rep/(label+'.txt'),'\n'.join(l for l in t.splitlines() if l.startswith(('R181 ','R180 ','R179 ','R178 ','R177 ','R176 ','R175 ','R174 ','R173 ','R172 ','R170 ','ROUND BENCH done'))))
 group('812 · 车身曲面','展厅','从展台全景切换到车侧。可以沿顶灯的倒影看车门和后翼子板，再看轮眉下方的接缝。两版使用同一检查机位，反射随采样时刻略有差别。')
 for k,t in [('Front','整车'),('Side','侧面'),('Door','车门'),('Haunch','后翼子板'),('Seam','接缝'),('Apron','尾部下沿'),('Pipes','排气口'),('Wheel','轮胎与制动盘'),('Glass','风挡'),('Open','开门')]:
  pair(t,'Gallery182Live{}'+k,k,'png')
 group('812 · 局部网格','重拓扑','实测网格投影。只改变漆面局部的顶点位置和内部对角线。四处的顶点数和面数均保持不变。')
 for k,t in [('Quarter','后翼子板'),('Door','车门外板'),('Rocker','侧裙上沿'),('Apron','后保险杠')]:
  pair(t,'../../Body/Topology/{}'+k,'Wire'+k,'png')
 for env,label in [('', '日间'),('Night','雨夜')]:
  group('城市 · '+label+'近景',label,'比赛中的车外检查镜头。门缝、轮胎和漆面使用同一套着色逻辑。云、雨滴、反射和其他车辆可能随采样时刻变化。')
  for k,t in [('Tail150','跟车'),('Door182','左门'),('RearHaunch','后轮拱'),('Tail182','后保险杠'),('Skirt182','侧裙'),('Rim182','轮盘'),('Seal182','风挡边缘')]:
   pair(t,'StreetCam182{}'+env+'ArcPhoto_'+k,env+'Drive'+k)
 group('盘山 · 驾驶位','驾驶位','812 坐姿实拍。380 米是外侧高架，保留山谷留白。靠近岩壁后，观察坡脚林地、草丛和岩层。距离按盘山赛段起点计算。')
 for k in [380,913,1250,1810,3870,4540]:
  pair(f'{k} 米','Alpine182{}_Road'+str(k),'Road'+str(k))
 group('盘山 · 路边地貌','山路近景','前方检查机位，视野避开 A 柱。岩壁、碎石及植被合入原有山体地块，没有增加道路碰撞。')
 for k in [625,913,1250,1810,3870,4540,4860]:
  pair(f'{k} 米','Alpine182{}_View'+str(k),'Ridge'+str(k))
 group('雨夜八车 · 原生 1440p','雨夜驾驶','极致画质，展示交替计时中第一对回放。按相同采样序号截取，截图帧未计入 GPU 对照窗口。')
 for k,t in [(425,'出发'),(840,'街道')]:
  for v,n in [('Old',1),('New',2)]:
   f=f'Screen182Visual{n}{v}QHDNightNative_View{k}.png'
   image(Path(f),frames/f'{v}City{k}.png')
  groups[-1]['items'].append(dict(title=t,note='',old=f'Frames/OldCity{k}.png',new=f'Frames/NewCity{k}.png'))
 out(Path('Groups182.json'),json.dumps(groups,ensure_ascii=False,indent=2))
 print('pairs',sum(len(g['items']) for g in groups))
