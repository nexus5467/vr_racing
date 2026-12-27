"""Desktop A/B replay summary. All times in ms; frame_id joins the late update and player-loop samples."""
from pathlib import Path
import csv,statistics as stats,gzip,io
root=Path(__file__).resolve().parent
export=root.name!='QA'
d=(root/'../../VR_Art/R14_32_NEW').resolve() if export else root.parent
raw=d/'QA/PerformanceRaw';raw.mkdir(exist_ok=True)
cases=['OldDry','OldNight','OldWild','Dry','Night','Wild','NightFullHD','NightFullHDDQuality']
rows=[];markers=[];events=[]
stageNames=['城市','盘山','石林','山口','大桥','海底','终章','入水','发车准备','全程']
for k in cases:
 name='Perf172'+k
 if export:
  t=(root/(name+'.log')).read_text('utf8',errors='ignore')
  assert 'ROUND BENCH done=True' in t and 'Exception:' not in t and 'Shader error' not in t
  logs=[s for s in t.splitlines() if s.startswith(('R160 BENCH name=','R161 EVENT','R161 stream ','R164 RESULT','R165 DATA','R171 SUMMARY','R172 ','R169 TYRE','R169 FX','STAGE ','ROUND BENCH'))]
  (raw/(name+'.txt')).write_bytes(('\n'.join(logs)+'\n').encode())
  for ending in ['.csv','_detail.csv']:
   (raw/(name+ending+'.gz')).write_bytes(gzip.compress((root/(name+ending)).read_bytes(),compresslevel=5,mtime=0))
 t=(raw/(name+'.txt')).read_text('utf8')
 def read(ext):return list(csv.DictReader(io.StringIO(gzip.decompress((raw/(name+ext+'.csv.gz')).read_bytes()).decode('ascii'))))
 a=read('');sub={int(e['frame']):e for e in read('_detail')}
 cars=4 if k=='Four' else 6 if 'Six' in k else 8
 hd='FullHD' in k
 assert ('dimensions=1920x1080' if hd else 'dimensions=1600x900') in t and ('tier=3 ' if hd else 'tier=1 ') in t and f'field={cars} ' in t and len(a)>12000
 if 'DQuality' in k:assert 'R172 NGX valid=True mode=1' in t and 'R172 ACTIVE tick=12000 tier=3 mode=1 valid=True' in t and 'fallback' not in t
 if not k.startswith("Old"):assert 'bridge.primed' in t
 assert all(float(v['wall_ms'])>0 and int(v['tick'])==j for j,v in enumerate(a))
 for s in t.splitlines():
  if not s.startswith('R161 EVENT '): continue
  attr=dict(m.split('=',1) for m in s.split() if '=' in m)
  if s.split()[2].startswith(('bridge.','ocean.')):
   events.append([k,s.split()[2],attr['f'],attr['real'],attr['ms'],attr['count']])
 for st in [-2,-1,0,1,2,3,4,5,6,7]:
  v=a[:120] if st==-2 else [x for x in a[120:] if st==-1 or (st==7 and x['stage']=='5' and 570<=int(x['metres'])<=950) or int(x['stage'])==st]
  w=[float(r['wall_ms']) for r in v];parts=stats.quantiles(w,n=100,method='inclusive')
  top=v[w.index(max(w))]
  rows.append([k,st,stageNames[st],cars,len(w),*[round(y,3) for y in [stats.median(w),parts[94],parts[98],max(w)]],sum(y>11.11 for y in w),sum(y>16 for y in w),top['metres'],top['frame'],int(v[-1]['mirror_frames'])-int(v[0]['mirror_frames'])])
  for rec in sorted(v,key=lambda x:-float(x['wall_ms']))[:3]:
   loop=sub.get(int(rec['frame']),{})
   phase=max((f for f in loop if f!='frame'),key=lambda f:float(loop[f]),default='')
   markers.append([k,st,rec['frame'],rec['metres'],rec['wall_ms'],phase,loop.get(phase,''),loop.get('UpdatePreloading',''),loop.get('ScriptRunBehaviourLateUpdate','')])
def save(n,h,data):
 with (d/'Reports'/(n+'.csv')).open('w',encoding='utf8',newline='') as f:
  w=csv.writer(f,lineterminator='\n');w.writerow(h.split());w.writerows(data)
save('Performance','case stage name cars frames median p95 p99 peak over11 over16 at frame mirrors',rows)
save('Streaming','case event frame elapsed_real_s ms count',events)
save('LongFrames','case stage frame metres wall_ms largestPhase phase_ms loading_ms late_ms',markers)
md=['# NEW R14.32 · 原生、DLSS 与桥面测试','','i7-12650H，RTX 4060 Laptop，D3D11。812 驾驶位八车离屏重放，固定 0.05 秒捕获步长，帧间隔包含 CPU、GPU 提交和系统调度。捕获不排除后台负载，无法换算为头显帧率。每组单独启动。前 120 个采样点单独列为发车准备，入水段取海底 570 至 950 米。','','Old 使用同轮重建的 R14.31，Dry 干地、Night 雨夜、Wild 为干地激烈。六组 1600 × 900 使用均衡档和两倍采样目标。FullHD 使用 1920 × 1080 极致档，原生四倍 MSAA 与 DLSS 质量档使用不同抗锯齿方法。相机、路线输入及输出分辨率相同。','','| 用例 | 区间 | 车数 | 帧数 | 中位数 | P95 | P99 | 最大值 | 超过 11.11 | 超过 16 |','|---|---|---:|---:|---:|---:|---:|---:|---:|---:|']
for st in [4,0,-1,7,5,3,-2]:
 for v in rows:
  if v[1]==st:md.append('| '+' | '.join(map(str,[v[0]]+v[2:11]))+' |')
md+=['','Streaming.csv 记录发起和完成请求的帧号。ready、lods 等跨帧耗时包含多帧等待时间。LongFrames.csv 给出相同帧号上最耗时的玩家循环阶段，无法据此单独判定根因。每次运行都保留时间戳、GC 和后视镜更新计数。直入赛道的测量使用发车区兜底加载，上车预载时间另见 Board172Verify.txt。桥面预热只覆盖部分绘制变体，首次显示、贴图上传与系统调度仍可能影响长帧。']
(d/'Reports/Performance.md').write_bytes(('\n'.join(md)+'\n').encode())
for r in rows:
 if r[1]==-1:print(r)
