from pathlib import Path
import json,csv,shutil,re,sys
from PIL import Image,ImageStat
d=Path('../../VR_Art/R14_43_NEW');rep=d/'Reports';q=d/'QA';frames=d/'Frames'
def read(k):return json.loads((rep/(k+'.json')).read_text('utf8'))
def table(headers,rows):return dict(columns=headers,rows=rows)
def shot(p,a):
 with Image.open(p) as img:assert img.width>=1280 and sum(ImageStat.Stat(img.convert('RGB')).stddev)>12,p
 shutil.copyfile(p,frames/a)
v=read('Drift183');ns=['812 GTS','V8 Fastback','Electric GT','Hypercar','Pocket Rocket','Rally Hatch','Targa','Track Day','Widebody','PG86','S34','GMS 4×4']
c=dict(runs=[])
titles=dict(Early='提前轻点',Tap='同步轻点',Hold='持续手刹',Lift='中途收油',Power='松手刹保持油门',Flick='反打 400 ms',Sweep='反打 580 ms',Brake='同时踩脚刹',Release='松方向再手刹',Opposite='同时按 A 和 D',Late='超时转向',Base='不拉手刹')
for key,t in v['traces'].items():
 r=t['sample'];op=r['op'];old=r['version']=='Keys183BaseOld'
 kind=re.sub('(Keys|Safe|Raw|Deck)[0-9]+$','',op)
 title=('R14.42' if old else 'R14.43')+'  /  '+titles[kind]+'  ·  '+str(r['hz'])+' Hz'
 title+='  ·  '+('Standard' if 'Raw' in op else '模拟 VR' if 'Safe' in op else '平桥' if 'Deck' in op else 'Soft VR')
 c['runs'].append(dict(title=title,id=('old' if old else '')+op,hz=r['hz'],trace=t['values']))
def get(vn,op,i):return next(r for r in v['keys'] if r['version']==vn and r['slot']==i and r['op']==op)
grid=[]
for i,n in enumerate(ns):
 tap=get('Keys183Final','EarlyKeys120',i);hold=get('Keys183New','HoldKeys120',i);turn=get('Keys183New','SweepKeys120',i)
 grid.append([n,'%.1f'%tap['start_kmh'],'%.1f°'%tap['peak_deg'],'%.1f°'%hold['peak_deg'],'%.2f'%tap['min_grip'],'%.1f°'%hold['feedback'],'延长后通过' if not turn['transfers'] else '通过'])
c['grid']=table(['车型','入弯 km/h','短按峰值','长按峰值','短按最低抓地','长按方向盘修正峰值','换向'],grid)
def turn(row,j):
 a,b=(next(r for r in v['skids'] if r['case']=='ReelSkidKeys812' and r['turn']==j and r['version']==rev) for rev in (182,183))
 return [row,'%.1f km/h'%b['speed'],'%.1f°'%b['peak']]+[str(a[k])+' → '+str(b[k])+' ms' for k in ('above10_ms','recover_ms','sound90_ms')]
c['turns']=table(['弯道','新版车速','新版滑角','超过 10°','松手刹到恢复抓地','尖啸强度超过 90%'],[turn('0'+str(j),j) for j in (1,2,3)])
shot(Path('Perf183ReelSkidKeys812_take/F0064.jpg'),'Hero.jpg')
for n in ['Dry','Night']:
 stem='PerfCity183Portrait183New'+n
 raw=Path(stem+'.log').read_text('utf8',errors='replace').splitlines()
 c[n]=[]
 for line in raw:
  if not line.startswith('R183 SHOT '):continue
  k=dict(re.findall(r'(\w+)=([^ ]+)',line));i=k['id']
  for s in ['AI','Cabin']:shot(Path(stem+'_'+s+i+'.jpg'),n+s+i+'.jpg')
  c[n].append(dict(pic='Frames/'+n+'AI'+i+'.jpg',driver='Frames/'+n+'Cabin'+i+'.jpg',caption=f"镜头 {int(i)+1:02d}　·　{ns[int(k['slot'])]}　·　{float(k['speed'])*3.6:.0f} km/h　·　主动偏角 {float(k['deg']):+.1f}°"))
 assert len(c[n])==8
 (rep/(stem+'.txt')).write_bytes(('\n'.join(line for line in raw if line.startswith(('R183 ','R160 BENCH ','ROUND BENCH ')))+'\n').encode())
with (rep/'Race.csv').open('r',encoding='utf8') as src:
 raw=list(csv.DictReader(src))
 assert len(raw)==5
 c['finish']=table(['场次','完赛','玩家名次','主动漂移','收回','失控与恢复','峰值偏角'],[[title,r['finished']+' / '+r['field'],'P'+r['rank'],r['entries'],r['exits'],r['slides']+' / '+r['recovered'],'%.1f°'%float(r['peak'])] for title,r in zip(['雨夜 · 四车休闲','雨夜 · 六车标准','雨夜 · 八车激烈','干地 · 八车追尾','大雨 · 八车激烈'],raw)])
city=read('City183')
data=[]
for k,label in [('Full','城市回放'),('Dry','干地'),('Rain','雨夜'),('Launch','0–180 米'),('At116','104–128 米'),('At202','190–214 米')]:
 old,new=city['summary'][k]
 data.append([label,str(old['n'])+' / '+str(new['n'])]+['%.3f → %.3f'%(old[n],new[n]) for n in ('p99','peak','postP99','drawP99')]+[str(old['over11'])+' → '+str(new['over11'])])
c['timing']=table(['R14.42 → 43','帧数','P99 · ms','最大 · ms','上一帧 PostLate P99','绘制 P99','超过 11.11 ms'],data)
c['limits']='六对中的 '+str(sum(d<0 for d in city['pairedP99']))+' 对在新版录到较低的 P99。上表采用离屏回放，只含城市前约 430 米。下表为独立的原生 2560×1440 雨夜极致档窗口测试。两种口径不能直接相减。'
c['gpu']=read('Cross183')
(d/'data.js').write_bytes(('window.drift183='+json.dumps(c,separators=(',',':'),ensure_ascii=False)+';\n').encode())
print('views',len(c['runs']),len(c['grid']['rows']),len(c['Dry']),len(c['Night']))
