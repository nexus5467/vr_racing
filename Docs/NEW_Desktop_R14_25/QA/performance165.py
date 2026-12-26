"""Reproduce the R14.25 paired scene-load test from numeric captures."""
import gzip, csv, statistics as s, sys, re, json, io, math, shutil
from pathlib import Path
root=Path(__file__).resolve().parent
capture=root.name!='QA'
d=(root/'../../VR_Art/R14_25_NEW').resolve() if capture else root.parent
q=d/'QA/PerformanceRaw'
q.mkdir(parents=True,exist_ok=True)
rep=d/'Reports'
zones=[('Spiral','盘山',1,0,9999),('Exit','山口全段',3,0,9999),('Loading','山口接桥',3,860,1100),('BridgeHead','桥头 20–200 m',4,20,200),('BridgeEarly','大桥前 800 m',4,0,800),('Bridge','大桥全段',4,0,9999),('Finale','终章',6,0,9999),('All','全程',-1,0,99999)]
table=[]
marks={}
def entry(k):
 if capture:
  log=(root/f'{k}.log').read_text(encoding='utf8',errors='ignore')
  assert 'ROUND BENCH done=True' in log and 'Exception:' not in log
  info=[l for l in log.splitlines() if l.startswith(('R160 BENCH name','R161 EVENT bridge.','R161 EVENT ocean.', 'R165 DATA','R164 RESULT','ROUND BENCH done='))]
  assert 'dimensions=1600x900' in info[0] and 'tier=1' in info[0]
  text=(root/f'{k}.csv').read_text()
  # Save timestamps relative to first hardware sample.
  lines=text.splitlines(); start=0
  for i in range(1,len(lines)):
   row=lines[i].split(',');t=int(row[10])
   if t and not start:start=t
   if t:row[10]=str(t-start+1)
   lines[i]=','.join(row)
  data=('\n'.join(lines)+'\n').encode()
  (q/f'{k}.csv.gz').write_bytes(gzip.compress(data,mtime=0,compresslevel=5))
  (q/f'{k}.txt').write_bytes(('\n'.join(info)+'\n').encode())
 info=(q/f'{k}.txt').read_text(encoding='utf8').splitlines()
 rows=list(csv.DictReader(io.StringIO(gzip.decompress((q/f'{k}.csv.gz').read_bytes()).decode())))
 assert len(rows)>12600 and int(rows[-1]['mirror_frames'])>200
 assert all(int(i['tick'])==j and math.isfinite(float(i['wall_ms'])) and float(i['wall_ms'])>0 for j,i in enumerate(rows))
 assert {int(i['stage']) for i in rows}==set(range(7)) and int(rows[-1]['metres'])>=4430
 assert any('draws='+str(len(rows)-3)+' ' in t and 'field=6' in t and 'safe=True' in t for t in info)
 events={e.split()[2]:int(e.split()[3][2:]) for e in info if e.startswith('R161 EVENT ')}
 marks[k]=[(name,next((int(i['metres']),float(i['wall_ms'])) for i in rows if int(i['frame'])==events[name])) for name in ('bridge.ready','bridge.lods','ocean.request','ocean.ready')]
 for code,_,stage,lo,hi in zones:
  m=[v for v in rows[120:] if (stage==-1 or stage==int(v['stage'])) and lo<=int(v['metres'])<hi]
  top=max(m,key=lambda i:float(i['wall_ms']))
  v=sorted(float(i['wall_ms']) for i in m)
  p=s.quantiles(v,n=100,method='inclusive')[94]
  table.append([k,code,len(m),f'{s.median(v):.4f}',f'{p:.4f}',f'{v[-1]:.4f}',top['stage'],top['metres'],sum(x>11 for x in v),sum(x>16 for x in v),int(m[-1]['mirror_frames'])-int(m[0]['mirror_frames']),sum(float(i['gpu_ms'])>0 for i in m)])
for arm in ['A','B']:
 for i in range(1,4):entry('Perf165'+arm+str(i))
with (rep/'Performance.csv').open('w',encoding='utf8',newline='') as f:
 w=csv.writer(f,lineterminator='\n')
 w.writerow('run,area,frames,median,p95,peak,stage,m,over11,over16,mirrors,gpuSamples'.split(','))
 w.writerows(table)
def f(a):return ' / '.join(f'{x:.2f}' for x in a)
summary=['# NEW R14.25 · 驾驶位六车加载对照','','A 保留 R14.24 的场景打包与初始化方法，B 换用本轮桥梁模板、分批恢复和共享水下材质。两组使用相同的本轮六车、驾驶位、软接触保护、同一路线的 812 控制脚本和标准难度。每组保留三次完整回放，执行顺序 A1、B1、B2、A2、A3、B3。','',
'每组取三次单轮峰值的中位数，越小越好。所有单位为毫秒。','','| 区间 | A 三轮峰值 | B 三轮峰值 | A → B | 变化 |','|---|---|---|---|---|']
for code,label,*_ in zones:
 def values(arm,col=5):return [float(r[col]) for r in table if arm in r[0] and r[1]==code]
 x,y=values('A'),values('B');a,b=s.median(x),s.median(y)
 summary.append(f'| {label} | {f(x)} | {f(y)} | {a:.2f} → {b:.2f} | {(b/a-1)*100:+.1f}% |')
summary+=['','## 逐轮事件所在帧','','下表为事件完成时车辆所在赛段的里程与实际帧间隔，单位 m / ms。异步加载跨过的时间不等同于这一帧的耗时。','','| 回放 | 桥梁激活 | 桥梁细节全部就绪 | 请求海底 | 海底激活 |','|---|---|---|---|---|']
for k,items in marks.items():summary.append('| '+k+' | '+' | '.join(f'{m} / {v:.2f}' for name,(m,v) in items)+' |')
a=[r for r in table if r[1]=='All']
summary+=['','## 采样条件','',
'团结引擎 Windows x64 独立测试程序，Direct3D 11，1600 × 900，均衡画质，关闭垂直同步。平台为 i7-12650H、RTX 4060 Laptop。后台运行会省略窗口绘制，所以测试探针逐帧调用实际驾驶位相机，写入 2× MSAA 的离屏目标。镜面继续按游戏逻辑刷新。每轮先剔除开头 120 帧，后续所有长帧保留。相邻 LateUpdate 之间的实际耗时作为帧间隔。模拟步长为 0.05 秒。不能据此推算真实游玩或头显帧率。',
'',
f'每轮计入统计的镜面刷新为 {min(x[10] for x in a)}–{max(x[10] for x in a)} 次。GPU 硬件计时的非零样本总数为 {sum(x[11] for x in a)}，不据此报告 GPU 时间。桥头从 20 米计至 200 米前，另列前 800 米与全桥，以检查耗时是否转移。',
'',
'在 QA 目录运行 python performance165.py 即可从 PerformanceRaw 中的原始记录复算。日志中异步操作所用总毫秒数与单帧比较分开处理。']
(rep/'Performance.md').write_bytes(('\n'.join(summary)+'\n').encode())
if capture:shutil.copy(__file__,d/'QA')
print('\n'.join(summary[7:15]))
