"""Generate R14.27 performance report from the standalone timing traces."""
from pathlib import Path
import csv,statistics as stats,math,gzip,io,re,shutil
root=Path(__file__).resolve().parent
export=root.name!='QA'
d=(root/'../../VR_Art/R14_27_NEW').resolve() if export else root.parent
q=d/'QA/PerformanceRaw';q.mkdir(exist_ok=True,parents=True)
rows=[]
for key in ['Four','Six','Eight','Wild','WildClean']:
 name='Perf167'+key
 if export:
    t=(root/(name+'.log')).read_text('utf8',errors='replace')
    assert 'Exception:' not in t and 'Shader error' not in t and 'ROUND BENCH done=True' in t,name
    labels=[l for l in t.splitlines() if l.startswith(('R160 BENCH name=','R165 DATA','R166 HIT','R167 ROAD','R167 TOW','R167 DAMAGE','R161 EVENT bridge.','R161 EVENT ocean.','ROUND BENCH done='))]
    (q/(name+'.txt')).write_bytes(('\n'.join(labels)+'\n').encode())
    data=(root/(name+'.csv')).read_text().splitlines();stamp=0
    for i in range(1,len(data)):
        v=data[i].split(',')
        if int(v[10])>0:
            if not stamp:stamp=int(v[10])
            v[10]=str(int(v[10])-stamp+1)
        data[i]=','.join(v)
    (q/(name+'.csv.gz')).write_bytes(gzip.compress(('\n'.join(data)+'\n').encode(),compresslevel=5,mtime=0))
 labels=(q/(name+'.txt')).read_text('utf8').splitlines()
 assert 'dimensions=1600x900' in labels[0] and 'tier=1' in labels[0]
 t=list(csv.DictReader(io.StringIO(gzip.decompress((q/(name+'.csv.gz')).read_bytes()).decode('ascii'))))
 count=4 if key=='Four' else 6 if key.startswith('Six') else 8
 assert all(int(v['tick'])==i and math.isfinite(float(v['wall_ms'])) and float(v['wall_ms'])>0 for i,v in enumerate(t))
 assert any('draws='+str(len(t)-3)+' ' in l and 'field='+str(count)+' ' in l for l in labels)
 assert int(t[-1]['mirror_frames'])>200 and {int(x['stage']) for x in t}==set(range(7))
 assert any('R166 HIT mode='+('2' if key.startswith('Wild') else '1') in l for l in labels)
 for stage in [-1,0,1,2,3,4,5,6]:
    a=[v for v in t[120:] if stage<0 or int(v['stage'])==stage]
    w=[float(v['wall_ms']) for v in a];parts=stats.quantiles(w,n=100,method='inclusive')
    rows.append([name,count,'激烈' if key.startswith('Wild') else '标准',stage,len(a),*[f'{v:.3f}' for v in [stats.median(w),parts[94],parts[98],max(w)]],int(a[-1]['mirror_frames'])-int(a[0]['mirror_frames']),sum(x>11 for x in w),sum(x>16 for x in w),sum(float(v['gpu_ms'])>0 for v in a),a[w.index(max(w))]['metres']])
with (d/'Reports/Performance.csv').open('w',encoding='utf8',newline='') as f:
 w=csv.writer(f,lineterminator='\n');w.writerow('run field contact stage frames median p95 p99 peak mirrors above11 above16 gpu peakAtM'.split());w.writerows(rows)
md=['# NEW R14.27 · 八车性能回放','','团结引擎 Windows 独立测试程序，i7-12650H、RTX 4060 Laptop、Direct3D 11。驾驶位均衡档，1600 × 900，2× MSAA 离屏，关闭垂直同步。每组用相同的 812 控制器和标准难度。前四组逐个运行，同机有团结编辑器检查。正式程序构建与压缩结束后，再单独回放一场八车激烈对抗（WildClean）。所有场景切换帧保留。','','| 车数与对抗 | 帧数 | 中位帧间隔 | P95 | P99 | 峰值 | 后视镜更新 | 超过 11 ms | 超过 16 ms |','|---|---|---|---|---|---|---|---|---|']
for v in rows:
 if v[3]!=-1:continue
 md.append('| '+('复测 ' if v[0].endswith('Clean') else '')+str(v[1])+' 车 · '+v[2]+' | '+' | '.join(map(str,v[4:12]))+' |')
md+=['','单位为毫秒。只排除每轮最初的 120 帧。采用固定 50 ms 模拟步长，主动调用驾驶位相机渲染。以相邻 LateUpdate 时间差计算实际帧间隔。每个赛段的记录和大于阈值的帧数详见 Performance.csv。跨场景载入帧和波动均保留。','','这组数据便于观察同一配置下车数变化和长帧分布。后台离屏未得到独立 GPU 计时，不能换算成显示器刷新率或 VR 头显帧率。启动程序时的加载时间另计。可在 QA 目录运行 python performance167.py 复算。']
(d/'Reports/Performance.md').write_bytes(('\n'.join(md)+'\n').encode())
p={r[0]:r for r in rows if r[3]==2 and r[0] in ('Perf167Wild','Perf167WildClean')}
first,last=p['Perf167Wild'],p['Perf167WildClean']
md+=['','## 石林复测','',f'在八车激烈对抗中，石林段超过 16 毫秒的帧数从 {first[11]} 帧变为 {last[11]} 帧，P95 从 {first[6]} 毫秒变为 {last[6]} 毫秒。两次共用同一测试程序，复测时编辑器和压缩任务均已结束。各一次回放无法确定具体瓶颈或证明长帧已消失。']
(d/'Reports/Performance.md').write_bytes(('\n'.join(md)+'\n').encode())
print('\n'.join(md[6:11]+md[-1:]))
