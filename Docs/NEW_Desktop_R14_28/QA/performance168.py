"""Compare identical desktop replays. Run at the QA folder to regenerate."""
from pathlib import Path
import csv,statistics as stat,gzip,io,math,re
root=Path(__file__).resolve().parent
runtime=root.name!='QA'
dest=(root/'../../VR_Art/R14_28_NEW').resolve() if runtime else root.parent
raw=dest/'QA/PerformanceRaw';raw.mkdir(parents=True,exist_ok=True)
report=dest/'Reports';stages=['城市','盘山','石林','山口','大桥','海底','终章']
rows=[];events=[]
cases=['BaseWild','BaseEight','Four','Six','Eight','Wild','WildB','SixClean','OldWildSolo','WildSolo','EightSolo','OldEightSolo','SixSolo']
for k in cases:
 n='Perf168'+k
 if runtime:
  txt=(root/(n+'.log')).read_text('utf-8',errors='replace')
  assert not re.search(r'Shader error|Exception:|^FAIL ',txt,re.M)
  lines=[x for x in txt.splitlines() if x.startswith(('R160 BENCH name=','R165 DATA','R166 HIT','R168 CLOSE','R161 EVENT bridge.','R161 EVENT ocean.','ROUND BENCH done='))]
  (raw/(n+'.txt')).write_bytes(('\n'.join(lines)+'\n').encode())
  (raw/(n+'.csv.gz')).write_bytes(gzip.compress((root/(n+'.csv')).read_bytes(),mtime=0,compresslevel=4))
 txt=(raw/(n+'.txt')).read_text('utf8')
 assert 'dimensions=1600x900' in txt and 'tier=1' in txt and 'ROUND BENCH done=True' in txt
 count=4 if k=='Four' else 6 if k.startswith('Six') else 8
 assert 'field='+str(count)+' ' in txt
 a=list(csv.DictReader(io.StringIO(gzip.decompress((raw/(n+'.csv.gz')).read_bytes()).decode('ascii'))))
 assert all(float(v['wall_ms'])>0 and int(v['tick'])==j for j,v in enumerate(a))
 assert len(a)>12300 and int(a[-1]['mirror_frames'])>300 and 'draws='+str(len(a)-3)+' ' in txt
 for st in range(-1,7):
  sub=[r for r in a[120:] if st<0 or int(r['stage'])==st]
  w=[float(r['wall_ms']) for r in sub];p=stat.quantiles(w,n=100,method='inclusive')
  rows.append([k,st,'全程' if st<0 else stages[st],count,len(w),*[round(x,3) for x in [stat.median(w),p[94],p[98],max(w)]],sum(x>11.11 for x in w),sum(x>16 for x in w),int(sub[-1]['mirror_frames'])-int(sub[0]['mirror_frames']),sub[w.index(max(w))]['metres']])
 for line in txt.splitlines():
  if line.startswith('R161 EVENT '):
   att=dict(tok.split('=',1) for tok in line.split() if '=' in tok)
   events.append([k,line.split()[2],att['f'],att['ms'],att.get('count',0)])
def out(name,keys,data):
 with (report/(name+'.csv')).open('w',encoding='utf8',newline='') as f:
  w=csv.writer(f,lineterminator='\n');w.writerow(keys.split());w.writerows(data)
out('Performance','case stage name cars frames median p95 p99 peak over11 over16 mirrors peakMetres',rows)
out('Streaming','case event frame wall_ms count',events)
md=['# NEW R14.28 · 桌面性能回放','','Windows 64 位，i7-12650H，RTX 4060 Laptop，Direct3D 11，均衡档，1600 × 900，2× MSAA。每场用 812、相同路线和限速脚本，自城市到终章，剔除开头 120 帧。驾驶位主动绘制到离屏纹理。固定模拟步长 50 毫秒，以 LateUpdate 的实际时间差计帧间隔，单位毫秒。','','Base、Old 为上版，其余为本版。Wild 为激烈对抗。首轮有构建、文件核验或打包等后台进程。六车首测在山口 2 米处录到 6011.463 毫秒帧间隔，其时尚未发出大桥加载请求，尚无法确定归因。SixClean 和 Solo 是主构建、录制及打包完成后逐个重跑的结果。SixClean 的山口峰值为 10.906 毫秒，但大桥 276 米处和海底 1256 米处另有 125.962 和 1194.424 毫秒长帧，不能认定所有卡顿已经解决。镜面按实时时钟调度，实际更新次数有差异。表格用于查找波动，不能作为显示器或头显帧率。','','| 用例 | 赛段 | 车数 | 帧数 | 中位数 | P95 | P99 | 峰值 | >11.11 | >16 | 镜面更新 |','|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|']
for r in rows:
 if r[1] in [-1,2,3,4]:
  md.append('| '+' | '.join(map(str,[r[0]]+r[2:12]))+' |')
 if r[1]==-1:print(r)
md+=['','Streaming.csv 中 bridge.swap 是接缝上切换渲染器的耗时。bridge.prefilter 的 count 为切换前已分帧处理数量。bridge.lods、bridge.ready 与 ocean.ready 包含异步等待，不能视为单帧卡顿。']
(report/'Performance.md').write_bytes(('\n'.join(md)+'\n').encode())
