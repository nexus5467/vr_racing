"""Paired GPU event statistics, D3D11 timestamp queries + blocked ablations. No libraries required."""
import csv,json,gzip,statistics as st,re,math,sys
from pathlib import Path
qa,doc=map(Path,sys.argv[1:3]);rep=doc/'Reports';rep.mkdir(parents=True,exist_ok=True)
def table(p):
 with (p.open() if p.is_file()else gzip.open(p.with_suffix('.csv.gz'),'rt'))as f:
  return {int(r['frame']):r for r in csv.DictReader(f)}
def interval(r,s,e):return float(r[e])-float(r[s])
def sample(which,kind):
 root='Screen181'+which+kind+'QHDNightNative'
 src=qa/(root+'.log')
 text=(src if src.is_file() else src.with_suffix('.txt')).read_text('utf-8-sig',errors='replace')
 assert 'ROUND BENCH done=True' in text and not re.search('Exception:|Shader error|^FAIL ',text,re.M)
 if kind!='Meter':assert 'R181 targets spray=1 screen=1 glow=1 rain=1 panel=1' in text
 checks=[s for s in text.splitlines() if s.startswith('R173 CLOCK')]
 assert len(checks)==3 and all('actual=2560x1440' in s and 'ngx=False' in s and 'mode=0' in s and 'tier=3' in s for s in checks)
 a=table(qa/(root+'_gpu.csv'));b=table(qa/(root+'_clock.csv'))
 idx=tuple(range(460,831))+tuple(range(880,1281))
 valid={}
 for i in idx:
  t=float(b[i]['gpu_ms']);r=a[i]
  v=[float(r[k]) for k in ('opaque0','opaque1','transparent0','transparent1')]
  if t<=0 or min(v)<=0:continue
  assert v==sorted(v)and v[-1]<=t+.000002
  valid[i]=dict(r,gpu=t)
 assert len(valid)>730
 logs.append([which,kind,len(valid),sum('active=True' in x for x in checks),round(st.mean(x['gpu'] for x in valid.values()),5)])
 return valid
def term(r,key):
 if key=='frame':return r['gpu']
 if key=='copy':return interval(r,'opaque1','transparent0')
 return interval(r,key+'0',key+'1')
title=[('opaque','主相机不透明物体'),('mirror','后视镜'),('paint','812 漆面环境采样'),('wake','轮胎水波场'),('fleet','车辆倒影离屏图'),('copy','天空及不透明颜色拷贝'),('transparent','主相机透明物体'),('frame','整帧 GPU')]
effects=[(1,'挡风玻璃绘制','transparent'),(2,'路面积水与湿地着色','opaque'),(3,'路灯与车灯的湿路光斑','opaque'),(4,'路面采样车辆倒影','opaque'),(5,'轮胎水雾','transparent'),(6,'灯光光晕','transparent'),(7,'雨丝','transparent'),(8,'主仪表','opaque'),(9,'雨滴折射颜色拷贝','copy')]
logs=[];measures={};dif={};clock=[]; per_run={}
for v in ('Old','New'):
 full=sample(v,'Meter')
 m=measures[v]={}
 for key,label in title:
  x=[term(r,key) for r in full.values()]
  assert min(x)>=0
  live=[t for t in x if t>0]
  assert live,key
  m[key]=(st.mean(x),st.mean(live),len(live),len(x))
  clock.append([v,key,*m[key]])
 ctrl=dif[v]={n:[] for n,_,_ in effects}
 for kind in ('Bands','BandsSpin'):
  per_run[v,kind]={n:[] for n,_,_ in effects}
  frames=sample(v,kind)
  # The two frame ranges contain two partial end strata, intentionally ignored.
  for i in list(range(460,830,10))+list(range(880,1280,10)):
   a={int(frames[k]['cut']):frames[k] for k in range(i,i+10) if k in frames}
   if len(a)!=10:continue
   for k,_,name in effects:
    diff=term(a[0],name)-term(a[k],name)
    ctrl[k].append(diff);per_run[v,kind][k].append(diff)
assert all(len(arr)>=120 for d in dif.values()for arr in d.values())
out=['# NEW R14.41 · 分项 GPU 时间','','2560 × 1440 原生极致档，八车城市雨夜。D3D11 时间戳以每帧的有效频率换算成毫秒。32 槽延后读取，不强制冲刷 GPU 队列。每次取第 460–830、880–1280 帧，避开两次截屏。保留焦点状态，正式性能结论请结合独立交替实验。','','## 直接测量','','每帧列包含未更新时的零值。更新列只计算正时间间隔，极短指令可能落在同一个时间戳刻度内。后视镜和车漆每次刷新都重新渲染，雨夜水波和倒影使用专用绘制命令。主相机按 URP 的不透明、天空及拷贝、透明三个区间计时。区间外还包括准备、其他管线工作与收尾，分项不会完整覆盖整帧。','','| 项目 | R14.40 每帧 | R14.41 每帧 | R14.40 更新 | R14.41 更新 | 有正耗时的帧数 |','|---|---:|---:|---:|---:|---|']
tiers=[];rows=[]
for key,label in title:
 a,b=(measures[v][key]for v in ('Old','New'))
 out.append(f'| {label} | {a[0]:.4f} | {b[0]:.4f} | {a[1]:.4f} | {b[1]:.4f} | {a[2]} → {b[2]} |')
 if key!='frame':rows.append([label,f'{a[0]:.4f}',f'{b[0]:.4f}',f'{a[2]} → {b[2]}'])
tiers.append(dict(title='各环节 GPU 耗时',note='插桩版按全部有效帧均摊。最后一列为有正耗时的帧数，未刷新帧计零。详见分项报告。',chart=True,columns=['渲染环节','R14.40','R14.41','帧数变化'],rows=rows))
out+=['','## 开关差值','','每版另外两轮，按十帧一组轮换完整绘制与九种单项关闭。第二轮调整顺序。逐组从完整区间耗时减去关闭该项时的相同区间耗时。区间变化也受相邻车辆和指令并行影响。括号内为均值的两倍标准误，用于判断噪声量级。微小值及负数应视为分辨不出稳定增量。','','湿地着色已包含湿路光斑与倒影的路面读取。折射颜色拷贝测量不透明物体与透明物体之间的增量，挡风玻璃测量透明区间。仪表开关会改变后方像素的遮挡。各行有重叠，禁止累加。','','| 单项 | R14.40 | R14.41 | 配对组数 |','|---|---:|---:|---:|']
def calc(x):return st.mean(x),2*st.stdev(x)/math.sqrt(len(x))
ab=[];rows=[]
for n,label,key in effects:
 a,b=(dif[v][n] for v in ('Old','New'));(x,e),(y,f)=calc(a),calc(b)
 out.append(f'| {label} | {x:.4f} (±{e:.4f}) | {y:.4f} (±{f:.4f}) | {len(a)} → {len(b)} |')
 rows.append([label,f'{x:.4f}',f'{y:.4f}'])
 ab.append([n,key,x,e,y,f,len(a),len(b)])
tiers.append(dict(title='单项开关差值 · 毫秒',note='关闭一项前后的相应区间差。负值和极小值不能解释为节省，项目有重叠，不能累加。',columns=['效果','R14.40','R14.41'],rows=rows))
out+=['','## 两版焦点一致的开关样本','','主分项计时两版均为前台。上面的开关差值保留两轮，以检查顺序敏感性。下表只列同一轮两版都通过三处前台检查的差值。','']
valid=[tag for tag in ('Bands','BandsSpin') if sum(a[1]==tag and a[3]==3 for a in logs)==2]
out+=['| 单项 | R14.40 | R14.41 |','|---|---:|---:|']
if valid:
 rows=[]
 for k,label,_ in effects:
  a,b=([e for tag in valid for e in per_run[v,tag][k]]for v in ('Old','New'))
  (x,e),(y,f)=calc(a),calc(b)
  out.append(f'| {label} | {x:.4f} (±{e:.4f}) | {y:.4f} (±{f:.4f}) |')
  rows.append([label,f'{x:.4f}',f'{y:.4f}'])
 tiers[1]['rows']=rows
 tiers[1]['note']='取两版均位于前台的开关样本。其余原始读数与误差见报告。接近零和负数表示未分辨出稳定成本，不能累加。'
out+=['','## 采集检查','','| 版本 | 录制 | 有效帧 | 前台检查 | GPU 均值 |','|---|---|---:|---:|---:|']
for v,k,n,s,t in logs:out.append(f'| {"R14.40" if v=="Old" else "R14.41"} | {k} | {n} | {s}/3 | {t:.4f} |')
out+=['','Meter 为完整分项计时。Bands 和 BandsSpin 为诊断开关轮次。测试用开关、GPU 插件和时间戳均不打入正式版。']
(rep/'GPU181.md').write_bytes(('\n'.join(out)+'\n').encode())
(rep/'GPU181.json').write_bytes((json.dumps(tiers,ensure_ascii=False,indent=2)+'\n').encode())
for f,head,data in [('GPU181.csv','version section per_frame when_positive positive_frames all_frames',clock),('Ablations181.csv','cut section old old_error new new_error old_n new_n',ab)]:
 with (rep/f).open('w',encoding='utf8',newline='')as file:
  writer=csv.writer(file,lineterminator='\n');writer.writerow(head.split());writer.writerows(data)
print('\n'.join(l for l in out if l.startswith('| ')))
