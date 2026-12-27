from pathlib import Path
import re,sys,csv,shutil,json
import numpy as np
from PIL import Image
d=Path('../../VR_Art/R14_40_NEW')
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
if 'panel' in sys.argv:
 rows=[];details=[]
 for i,id in enumerate((0,1,3,4,6,7,9,10,12,13,15,17)):
  for mode,env in (('D',''),('N','Night')):
   samples={}
   for v in ['Old','New']:
    n='SeatWheel180'+env+('Old' if v=='Old' else '')+'_'+str(i)
    t=log(n)
    assert f'R170 DATA slot={i} mode={4 if mode=="N" else 0} ' in t,n
    eye=[line for line in t.splitlines() if line.startswith('R179 eye ')]
    assert len(eye)==4 and all('camera=True' in x for x in eye),n
    if 1<=i<=8:assert all('generated=True' in x for x in eye),n
    assert f'R179 instruments cabin={id} ' in t,(n,id)
    details+=['['+n+']']+[line for line in t.splitlines() if line.startswith(('R179 instruments','R179 dial sample','R178 cabin id','R179 eye ','R170 DATA','ROUND BENCH done'))]
    for tick in (58,115,206,'Pilot'):
     name='Pilot' if tick=='Pilot' else 'Panel'+str(tick)
     pic=image(Path(n+'_'+name+'.jpg'),frames/f'{v}{mode}{i}_{tick}.jpg')
     if v=='Old':samples[tick]=pic;continue
     dif=np.abs(pic-samples[tick])
     line=next(l for l in t.splitlines() if l.startswith('R179 dial sample ') and 'tick='+str(115 if tick=='Pilot' else tick)+' ' in l)
     rows.append([i,id,mode,tick,int((dif.max(2)>8).sum()),round(float(dif.mean()),4),*re.findall(r'(?:kmh|brake|throttle)=([\d.]+)',line)])
 assert len(rows)==96 and min(r[4] for r in rows)>0
 with (rep/'Dials180.csv').open('w',encoding='utf8',newline='') as f:
  w=csv.writer(f,lineterminator='\n');w.writerow(['slot','cabin','lighting','view','changed_pixels_gt8','mean_rgb_abs','kmh','brake','throttle']);w.writerows(rows)
 out(rep/'Dials180.txt','\n'.join(details))
 print('Confirmed 96 pairs including 24 panoramas, 48 successful cockpit runs')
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
  for label in ('Gallery180'+v,'StreetCam180'+v+'ArcPhoto','Screen180'+v+'QHDNightNative'):
   t=log(label)
   if label.startswith('StreetCam') and v=='New':assert 'R180 planters=26 benches=26 leafBlades=364 furnishingTriangles=2028' in t
   out(rep/(label+'.txt'),'\n'.join(l for l in t.splitlines() if l.startswith(('R180 ','R179 ','R178 ','R177 ','R176 ','R175 ','R174 ','R173 ','R172 ','R170 ','ROUND BENCH done'))))
 group('812 · 展厅灯带下的反射','812 展厅','同一展厅机位和车辆。灯带经过引擎盖、前翼子板和车门，可以用来观察高光是否连续。')
 for key,title in [('Front','整车'),('Hood','引擎盖'),('Corner','翼子板'),('Gleam','车门'),('Arch','轮拱'),('Lens','前灯'),('TailLens','尾灯'),('Tail','车尾')]:
  pair(title,'Gallery180{}'+key,key,'png')
 group('812 · 日照与车漆','室外车漆','晴天赛道上的外部检视镜头。车灯边缘、漆面和轮眉位于真实车流和市区环境中。')
 for key,title in [('Hood150','迎光'),('Lamp150','灯组'),('Arch150','前轮'),('Coat114','侧前方'),('Tail150','车尾')]:
  pair(title,'StreetCam180{}ArcPhoto_'+key,'On'+key)
 group('城市 · 门店与车流','城市','街道全景为赛道辅助相机，雨夜为驾驶位。镜头角度、车辆遮挡和渲染时序会影响局部比较。')
 for key,title in [('Boulevard76','发车直街'),('Boulevard225','街边长凳'),('Boulevard314','连续橱窗'),('Low375','街角')]:
  pair(title,'StreetCam180{}ArcPhoto_'+key,key)
 pair('雨夜车流','Screen180{}QHDNightNative_View425','Rain425','png')
 out(Path('Groups180.json'),json.dumps(groups,ensure_ascii=False,indent=2))
