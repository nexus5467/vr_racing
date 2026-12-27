"""python -B robust180.py <qa> <doc>. Paired eight-car runs, no clock or log dependency."""
from pathlib import Path
import argparse,csv,gzip,math,statistics
from collections import namedtuple

# Stage, inclusive metres and warmup follow perf180.py. Compare the full route
# before excluding warmup. No clipping, dropping, imputation or winsorization.
WINDOWS=[('城市起步',0),('盘山入口',1),('终章入口',6),('全程',None)]
STAGES=['城市','盘山','石林','第 4 段','大桥','海底','终章']
CASES=[('首轮雨夜','','Night'),('首轮干地','','Dry'),('首轮干地激烈','','Wild'),
       ('复测干地激烈','Retry','Wild'),('复测干地','Retry','Dry'),('复测雨夜','Retry','Night')]
Frame=namedtuple('Frame','frame stage metres wall')
def check(ok,msg):
    if not ok:raise ValueError(msg)
def source(qa,version,repeat,weather):
    names=['Perf180'+version+repeat+weather]
    if version=='New' and repeat:names.append('Perf180Retry'+weather)
    for stem in names:
        for suffix in ('.csv','.csv.gz'):
            path=qa/(stem+suffix)
            if path.is_file():return path
    raise FileNotFoundError(qa/(names[0]+'.csv'))
def load(path):
    op=gzip.open if path.suffix=='.gz' else open
    route=[];data=[]
    with op(path,'rt',encoding='utf-8-sig',newline='') as stream:
        for j,row in enumerate(csv.DictReader(stream)):
            check(int(row['tick'])==j and int(row['frame'])==j+1,f'{path} missing sample {j}')
            route.append(tuple(row[k] for k in ('tick','stage','metres','kmh')))
            t=Frame(int(row['frame']),int(row['stage']),int(row['metres']),float(row['wall_ms']))
            check(math.isfinite(t.wall) and t.wall>0,f'{path} invalid frame time {j}')
            data.append(t)
    check(len(data)>=13000 and {r.stage for r in data}==set(range(7)) and data[-1].stage==6 and data[-1].metres>=4400,str(path)+' truncated route')
    return route,data[120:]
def summary(data,stage):
    selected=data if stage is None else [r for r in data if r.stage==stage and 0<=r.metres<=180]
    check(selected,'empty window '+str(stage))
    a=sorted(r.wall for r in selected)
    pos=.99*(len(a)-1);j=int(pos)
    p99=a[j]+(pos-j)*(a[min(j+1,len(a)-1)]-a[j])
    return (p99,a[-1])
def pair(x,y):return f'{x:.3f} → {y:.3f}'
def build(qa,doc):
    records={key:[] for key,_ in WINDOWS}
    routes={}; group_peaks={};total=0
    for label,rep,weather in CASES:
        group=[]
        for ver in ('Old','New'):
            path=source(qa,ver,rep,weather)
            route,data=load(path)
            check(routes.setdefault(weather,route)==route,f'{path.name} mismatched route')
            group.append(data)
            peak=max(data,key=lambda r:r.wall)
            if ver not in group_peaks or peak.wall>group_peaks[ver][1].wall:
                group_peaks[ver]=(label,peak)
        total+=len(group[0])
        for name,stage in WINDOWS:
            records[name].append((label,*(summary(run,stage) for run in group)))
    lines=['# NEW R14.40 · 六组成对回放的帧间隔','','同一工况按首轮、复测分别配对。箭头由 R14.39 指向 R14.40，单位为毫秒。城市、盘山与终章均取各段 0–180 米，含两端。全程包含所有七段。', '',
           f'每版合计 {total:,} 帧。与主报告口径一致，每场前 120 个准备样本单列在主报告，以下从第 121 个样本开始。各组已逐行核对采样序号、赛段、里程和时速。保留所有计入区间的离群帧。','',
           '## 每场先算指标，再取中位数','',
           '各场 P99 使用原始帧间隔线性插值。下表分别取六场 P99 和六场峰值的中位数，因此与主报告合并逐帧样本后的 P99 和最大值可能不同。改善组数按未舍入数值严格下降计，持平不计入。','',
           '| 区间 | P99 中位数 | P99 改善 | 峰值中位数 | 峰值改善 |','|---|---:|---:|---:|---:|']
    for name,rows in records.items():
        cells=[name]
        for k in (0,1):
            before=[a[k] for _,a,b in rows]
            after=[b[k] for _,a,b in rows]
            cells.extend([pair(statistics.median(before),statistics.median(after)),f'{sum(y<x for x,y in zip(before,after))}/6'])
        lines.append('| '+' | '.join(cells)+' |')
    lines+=['','## 每组的 P99 和峰值','']
    for name,rows in records.items():
        lines+=['### '+name,'','| 工况 | P99 | 峰值 |','|---|---:|---:|']
        lines.extend(f'| {label} | {pair(a[0],b[0])} | {pair(a[1],b[1])} |' for label,a,b in rows)
        lines.append('')
    lines+=['## 两版全程最慢帧','']
    for ver,rev in [('Old','R14.39'),('New','R14.40')]:
        label,peak=group_peaks[ver]
        lines.append(f'- {rev} {label}，{STAGES[peak.stage]} {peak.metres} 米，引擎帧 {peak.frame}，耗时 {peak.wall:.4f} 毫秒。')
    lines+=['','单次峰值对运行环境敏感。仅凭这六组回放无法区分程序改动、后台负载及其他因素各自的影响，也不足以判断偶发卡顿是否消失。','']
    path=doc/'Reports'/'Robust180.md'
    path.parent.mkdir(parents=True,exist_ok=True)
    path.write_bytes('\n'.join(lines).encode('utf8'))
    print('\n'.join(lines[12:16]+lines[-5:-3]))
    return records
if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('qa',type=Path);parser.add_argument('doc',type=Path)
    args=parser.parse_args()
    build(args.qa.resolve(),args.doc.resolve())
