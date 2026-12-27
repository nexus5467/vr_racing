"""Recompute the interleaved 1440p experiment. Keep all entries, including those without foreground focus."""
import csv,gzip,json,math,statistics as st,sys,re
from pathlib import Path
from perf180 import read,logs,benchmark,flags,pct
qa,doc=map(Path,sys.argv[1:3])
rep=doc/'Reports'
rep.mkdir(parents=True,exist_ok=True)
rows=[];hw=set()
for i,k in enumerate("ABBABAAB",1):
 ver={'A':'Old','B':'New'}[k]
 n=f'Screen180Cross{i}{ver}QHDNightNative'
 text=logs(qa/(n+'.log'))
 hw.add(benchmark(text,n,'3','2560x1440'))
 assert any(x.startswith('ROUND BENCH done=True') for x in text)
 checks=[flags(x) for x in text if x.startswith('R173 CLOCK ')]
 assert len(checks)==3
 for c in checks:
  assert all(c.get(key)==value for key,value in dict(actual='2560x1440',cam='True',mode='0',ngx='False',tier='3',vsync='0').items())
 frames=[r for r in read(qa/(n+'_clock.csv')) if 460<=int(r['frame'])<=830 or 880<=int(r['frame'])<=1280]
 assert [int(r['frame']) for r in frames]==list(range(460,831))+list(range(880,1281))
 gpu=[float(r['gpu_ms'])for r in frames if float(r['gpu_ms'])>0]
 ms=[float(r['ms']) for r in frames]
 assert len(gpu)>740 and all(math.isfinite(x) and x>0 for x in gpu+ms)
 rows.append(dict(index=i,version=ver,focus=sum(c['active']=='True' for c in checks),frames=len(ms),gpu_n=len(gpu),fps=1000/st.mean(ms),gpu=st.mean(gpu),p99=pct(ms),peak=max(ms),over11=sum(t>11.11 for t in ms)))
assert len(hw)==1
pairs=[rows[i:i+2]for i in range(0,8,2)]
valid=[p for p in pairs if all(r['focus']==3 for r in p)]
message=['# NEW R14.40 · 交替复测城市雨夜八车','','保留首次分组测试和失焦记录后，用同一主工程另行重建旧版诊断程序。两版的驾驶脚本、计时器、截帧窗口、档位及路线一致。固定顺序为旧、新、新、旧、新、旧、旧、新。每两次为一对，以减轻整段温度或频率变化的干扰。显示分辨率 2560 × 1440，桌面极致档，原生渲染，垂直同步关闭，每场 772 帧。','','| 轮次 | 版本 | 前台检查 | FPS | GPU 毫秒 | P99 毫秒 | 峰值毫秒 | 超 11.11 |','|---|---|---:|---:|---:|---:|---:|---:|']
def name(v):return 'R14.39' if v=='Old' else 'R14.40'
for r in rows:
 message.append('| {index} | '+name(r['version'])+' | {focus}/3 | {fps:.2f} | {gpu:.3f} | {p99:.3f} | {peak:.3f} | {over11} |')
 message[-1]=message[-1].format(**r)
message+=['',f'共 {len(valid)}/4 对满足两次各三处前台检查。下表使用满足条件的配对，按场次分别取中位数，逐项列出改善的配对数。','']
table=dict(title='交替复测 · 城市雨夜八车',note=f'四组交替，各轮 772 帧。共 {len(valid)} 对符合前台要求。每版的有效场次按指标分别取中位数。',columns=['项目','R14.39','R14.40'],rows=[])
if valid:
 message+=['| 指标 | R14.39 | R14.40 | 改善对数 |','|---|---:|---:|---:|']
 for title,key,digits in [('应用循环 FPS','fps',2),('GPU 毫秒','gpu',3),('P99 毫秒','p99',3),('峰值毫秒','peak',3)]:
  a,b=[[r[key]for p in valid for r in p if r['version']==v] for v in ['Old','New']]
  x,y=[f'{st.median(z):.{digits}f}'for z in (a,b)]
  better=sum((v>u if key=='fps' else v<u) for u,v in zip(a,b))
  message.append(f'| {title} | {x} | {y} | {better}/{len(valid)} |')
  table['rows'].append([title,x,y])
message+=['','两组前台实验的安排不同，分开报告。测量包含整机负载变化，不足以判定单一着色器的代价或真实头显表现。']
(rep/'Cross180.md').write_bytes(('\n'.join(message)+'\n').encode())
(rep/'Cross180.json').write_bytes((json.dumps(table,ensure_ascii=False,indent=2)+'\n').encode())
with (rep/'Cross180.csv').open('w',encoding='utf8',newline='')as f:
 w=csv.DictWriter(f,fieldnames=list(rows[0]),lineterminator='\n');w.writeheader();w.writerows(rows)
print('\n'.join(message[4:]))
