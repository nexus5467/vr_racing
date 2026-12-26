"""Build NEW R14.24 desktop timing summaries. Python 3.10+, standard library.

Run in QA or run the original copy in the capture directory. Use --input for
a separate folder of *164*.csv + .log or *164*.csv.gz + conditions.json.
--output points to the review root. --complete requires all eight completed runs.
Only the named inputs are read. A missing run is omitted, never synthesized.
"""
import argparse,csv,gzip,io,json,math,re,shutil,sys
from pathlib import Path

HERE=Path(__file__).resolve().parent
RUNS=['Base164_1','Base164_2','Base164_3','Try164_1','Lap164_1','Ship164_1','Ship164_2','Ship164_3']
STAGES=['City','Spiral','Stone','Exit','Bridge','Ocean','Finale']
AREAS=['城市','盘山','石林','山口','大桥','海底','终段']
RAW='tick,stage,metres,kmh,wall_ms,cpu_ms,gpu_ms,main_ms,render_ms,present_ms,stamp,allocated_bytes,mirror_frames,gc0'.split(',')
COLS='run,stage,frames,median_ms,p95_ms,p99_ms,avg_fps,cpu_ms,gpu_ms,over_11ms_pct,over_16ms_pct'.split(',')
COLS+='max_ms peak_tick peak_m peak_stage over_11ms_count over_16ms_count cpu_frames gpu_frames mirror_delta gc0_delta'.split()
WARMUP=120

def percentile(s,q):
    if not s:return None
    x=(len(s)-1)*q;i=int(x)
    return s[i]+(x-i)*(s[min(i+1,len(s)-1)]-s[i])

def summary(rows):
    s=sorted(r[4] for r in rows)
    med,p95,p99=(percentile(s,q) for q in (.5,.95,.99))
    cpu=sorted(r[5] for r in rows if r[10]>0 and r[5]>0)
    gpu=sorted(r[6] for r in rows if r[10]>0 and r[6]>0)
    def freq(t):return 100*sum(v>t for v in s)/len(s)
    return [len(s),med,p95,p99,len(s)*1000/math.fsum(s),percentile(cpu,.5),percentile(gpu,.5),freq(11),freq(16)],len(cpu),len(gpu)

def load(directory,name):
    file=directory/(name+'.csv')
    archive=directory/(name+'.csv.gz')
    meta={}
    if file.is_file():
        text=file.read_text(encoding='utf-8-sig')
        log=directory/(name+'.log')
        if log.is_file():
            report=log.read_text(encoding='utf-8-sig',errors='replace')
            bench=next((ln for ln in report.splitlines() if ' BENCH name=' in ln),'')
            if 'name='+name+' ' not in bench:raise ValueError(name+' label mismatch')
            for key in ('tier','target','dimensions','backend','xr','camera','vsync','timings'):
                m=re.search(r'\b'+key+r'=([0-9a-zA-Z]+)',bench)
                if m:meta[key]=m[1]
            meta['complete']='ROUND BENCH done=True' in report
            if not meta['complete']:return None
            spec=re.search(r' gpu=(.+?) cpu=(.+?) vram=(\d+MiB)',bench)
            if spec:meta.update(gpu=spec[1],cpu=spec[2],vram=spec[3])
            events=meta['events']={}
            for key,f,ms,count in re.findall(r'R161 EVENT ([\w.]+) f=(\d+) real=[\d.]+ ms=([\d.]+) count=(-?\d+)',report):
                events[key]=dict(frame=int(f),ms=float(ms),count=int(count))
            for key,f,tick in re.findall(r'R161 stream (\w+) frame=(\d+) seconds=[\d.]+ tick=(\d+)',report):
                events[key]=dict(frame=int(f),tick=int(tick))
        else:return None
    elif archive.is_file():
        text=gzip.decompress(archive.read_bytes()).decode('ascii')
        info=directory/'conditions.json'
        if info.is_file():meta=json.loads(info.read_text('utf-8'))[name]
    else:return None
    fields=RAW+(['frame'] if 'frame' in text.splitlines()[0].split(',') else [])
    rows=[];clean=io.StringIO()
    writer=csv.writer(clean,lineterminator='\n');writer.writerow(fields)
    origin=0;prev=0
    for index,item in enumerate(csv.DictReader(io.StringIO(text))):
        # Whitelist numeric columns. Preserve missing stamps, replace system
        # clock values with a relative counter. Strip any other input fields.
        row=[item[k].strip() for k in fields]
        if not all(re.fullmatch(r'-?[0-9]+(?:\.[0-9]+)?',x) for x in row):
            raise ValueError((name,index,'non-numeric data'))
        stamp=int(row[10])
        if stamp and not origin:origin=stamp
        if stamp:row[10]=str(stamp-origin+1)
        writer.writerow(row)
        r=[float(v) if 3<=j<=9 else int(v) for j,v in enumerate(row)]
        if r[0]!=index or not 0<=r[1]<7 or r[4]<=0 or not all(math.isfinite(x) for x in r):
            raise ValueError((name,index,'bad or incomplete sample'))
        # Keep wall samples even when FrameTimingManager repeats an entry.
        if r[10] and r[10]<=prev:r[10]=0
        prev=max(r[10],prev)
        rows.append(r)
    if len(rows)<=WARMUP or rows[-1][1]!=6 or rows[-1][2]<=4430 or set(r[1] for r in rows)!=set(range(7)):
        raise ValueError(name+' incomplete route')
    if rows[-1][12]<=rows[WARMUP-1][12] or not any(r[8]>0 or r[6]>0 for r in rows[WARMUP:]):
        raise ValueError(name+' has no mirror advances or graphics samples')
    if meta.get('xr','False')!='False' or meta.get('camera','True')!='True':
        raise ValueError(name+' unexpected viewpoint')
    if not meta['complete'] or meta['tier']!='1' or meta['vsync']!='0' or meta['timings']!='True':raise ValueError(name+' setup')
    if 'frame' in fields:
        by_frame={q[14]:q[0] for q in rows}
        for key,event in meta['events'].items():
            if key=='exit.skyReady' and event['frame']<rows[0][14]:
                event['tick']=-1
                continue
            tick=by_frame[event['frame']]
            if 'tick' in event and tick!=event['tick']:raise ValueError(name+' event mismatch')
            event['tick']=tick
        if 'Ocean_Tunnel_Track' not in meta['events']:raise ValueError(name+' missing ocean event')
    else:raise ValueError(name+' missing event frames')
    # Derived metrics are recomputed from the archived numeric records.
    # Hardware timestamps arrive later than the corresponding sample.
    city=[r for r in rows[120:] if r[1]==0]
    bridge=[r for r in rows[120:] if r[1]==4]
    head=[r for r in bridge if 20<=r[2]<200]
    activation=meta['events']['Ocean_Tunnel_Track']['tick']
    req=meta['events']['ocean.request']['tick']
    if not req<=activation or not head:raise ValueError(name+' invalid ocean events')
    meta['calc']={
       'city_main':percentile(sorted(r[7] for r in city if r[10]>0 and r[7]>0),.5),
       'city_gpu':percentile(sorted(r[6] for r in city if r[10]>0 and r[6]>0),.5),
       'mirror_no':percentile(sorted(r[4] for r in city if rows[r[0]-1][12]==r[12]),.5),
       'mirror_yes':percentile(sorted(r[4] for r in city if rows[r[0]-1][12]!=r[12]),.5),
       'mirror_count':city[-1][12]-rows[119][12],
       'head_peak':max(r[4] for r in head),
       'head_wait':max((r[9] for r in head if r[10]>0),default=None),
       'head_over':sum(r[4]>11 for r in head),
       'head_allocation':(max(r[11] for r in head)-bridge[0][11])/1048576,
       'total_allocation':(max(r[11] for r in bridge)-bridge[0][11])/1048576,
       'activation_m':rows[activation][2],
    }
    return rows,meta,clean.getvalue().encode('ascii')

def fmt(value,n=3):
    return f'{value:.{n}f}' if value is not None else '—'


def stats(run,key,rows,items):
    if not items:raise ValueError((run,key))
    stats,c,g=summary(items)
    peak=max(items,key=lambda r:r[4]);prev=rows[items[0][0]-1]
    stats.extend([peak[4],peak[0],peak[2],STAGES[peak[1]],sum(r[4]>11 for r in items),sum(r[4]>16 for r in items),
                  c,g,items[-1][12]-prev[12],items[-1][13]-prev[13]])
    return dict(zip(COLS,[run,key]+stats))

def groups(run,rows,meta):
    r=rows[WARMUP:]
    yield stats(run,'All',rows,r)
    for j,key in enumerate(STAGES):yield stats(run,key,rows,[x for x in r if x[1]==j])
    yield stats(run,'CityGate',rows,[x for x in r if x[1]==0 and x[2]>=1190])
    yield stats(run,'BridgeHandoff',rows,[x for x in r if (x[1]==3 and x[2]>=1180) or (x[1]==4 and x[2]<20)])
    yield stats(run,'BridgeLoad',rows,[x for x in r if x[1]==4 and x[2]<800])
    yield stats(run,'SpiralGate',rows,[x for x in r if x[1]==1 and x[2]<160])
    yield stats(run,'ExitFirst',rows,[x for x in r if x[1]==3 and 360<=x[2]<480])
    yield stats(run,'ExitSky',rows,[x for x in r if x[1]==3 and 620<=x[2]<740])
    yield stats(run,'SpanEnter',rows,[x for x in r if x[1]==3 and 860<=x[2]<1100])
    yield stats(run,'BridgeHead',rows,[x for x in r if x[1]==4 and 20<=x[2]<200])
    yield stats(run,'Entry',rows,[x for x in r if x[1]==6 and x[2]<=210])
    yield stats(run,'Harbor',rows,[x for x in r if x[1]==6 and x[2]>=2750])
    event=meta['events'].get('Ocean_Tunnel_Track')
    if event:yield stats(run,'OceanActivation',rows,[rows[event['tick']]])

def md(report,runs):
    book=[]
    def table(head,body):
        book.append('| '+' | '.join(head)+' |')
        book.append('|'+'|'.join(['---']*len(head))+'|')
        book.extend('| '+' | '.join(map(str,row))+' |' for row in body)
        book.append('')
    def val(run,stage,k='max_ms'):return report[(run,stage)][k]
    def peak(run,stage):
        r=report.get((run,stage))
        return '—' if not r else fmt(r['max_ms'],2)+' / '+str(r['peak_m'])
    book.extend(['# R14.24 桌面驾驶位实测','',
        'Base164 为上一轮 R14.23 的三次基线，Try164 和 Lap164 为两个开发版，Ship164 为本轮最后三次复测。保留所有峰值。下表按每组三次峰值的中位数比较 Base 与 Ship。',''])
    missing=[k for k in RUNS if k not in runs]
    if missing:book.extend(['尚未完成的记录为 '+'、'.join(missing)+'，下表仅列已通过终点检查的记录。',''])
    else:
        for key,title in [('SpiralGate','盘山入口 160 米内'),('Spiral','盘山全段'),('ExitFirst','山口 360–480 米'),('ExitSky','山口 620–740 米'),('SpanEnter','山口 860–1100 米'),('Exit','山口全段'),('BridgeHead','桥头 20–200 米'),('Bridge','大桥全段'),('OceanActivation','海底激活帧'),('Entry','终章入口前 210 米'),('Harbor','终章后段 2750 米后'),('Finale','整个终章')]:
            old=[val(k,key) for k in RUNS[:3]];new=[val(k,key) for k in RUNS[-3:]]
            book.append(f'- {title}峰值的中位数由 {fmt(sorted(old)[1],2)} ms 变为 {fmt(sorted(new)[1],2)} ms，变化 {(sorted(new)[1]/sorted(old)[1]-1)*100:+.1f}%。')
        book.append('')
    book.extend(['## 盘山与山口各窗口（ms / 峰值所在米数）',''])
    table(['运行','盘山入口','盘山全段','山口前段','山口天空过渡','接桥准备','山口全段'],[[k]+[peak(k,t) for t in ('SpiralGate','Spiral','ExitFirst','ExitSky','SpanEnter','Exit')] for k in runs])
    book.extend(['## 终章区间峰值（ms / 所在米数）',''])
    table(['运行','入场 210 米内','2750 米后','终章全程'],[[k,peak(k,'Entry'),peak(k,'Harbor'),peak(k,'Finale')] for k in runs])
    book.extend(['## 全程帧间隔',''])
    table(['运行','帧数','中位 ms','P95 ms','P99 ms','峰值 ms','平均 FPS','超过 11 ms','超过 16 ms'],
        [[k,val(k,'All','frames')]+[fmt(val(k,'All',key),3) for key in ['median_ms','p95_ms','p99_ms','max_ms']]+
         [fmt(val(k,'All','avg_fps'),1)]+[str(val(k,'All',f'over_{n}ms_count'))+' 帧 / '+fmt(val(k,'All',f'over_{n}ms_pct'),3)+'%' for n in (11,16)] for k in runs])
    book.extend(['## 城市持续耗时','',
      '单位为毫秒。主线程和 GPU 是有效硬件记录的中位数。无镜面更新与有镜面更新两列按同一行镜面计数是否增加分组，展示帧间隔中位数。分组差异也可能受场景位置、排队和回读时延影响。',''])
    def metric(k,key):return fmt(runs[k]['calc'][key],3)
    table(['运行','主线程','GPU','无镜面更新','有镜面更新','镜面更新次数'],
          [[k]+[metric(k,t) for t in ('city_main','city_gpu','mirror_no','mirror_yes')]+[runs[k]['calc']['mirror_count']] for k in runs])
    book.extend(['## 桥头 20 至 200 米','',
      '帧间隔峰值和呈现等待峰值分别取该窗口内的最大值，两者可能出现在不同采样行。内存为引擎分配量每 30 帧抽样的最大值减去桥段首行，不能单独归因为某个网格或显存。',''])
    table(['运行','峰值 ms','呈现等待峰值 ms','超过 11 ms 帧数','桥头增量 MiB','全桥增量 MiB'],
        [[k,metric(k,'head_peak'),metric(k,'head_wait'),runs[k]['calc']['head_over'],metric(k,'head_allocation'),metric(k,'total_allocation')] for k in runs])
    book.extend(['## 城市门、大桥换段和海底场景激活','',
        '各单元格按毫秒 / 赛段内米数列出。海底场景的加载发生在大桥行驶期间，激活列显示 sceneLoaded 所在的实际单帧。各版均以引擎帧号和相对采样号交叉校验事件。该列包含同帧其他工作。',''])
    table(['运行','城市门','大桥换段','大桥前 800 米','大桥全段','海底激活帧'],
           [[k]+[peak(k,stage) for stage in ('CityGate','BridgeHandoff','BridgeLoad','Bridge','OceanActivation')] for k in runs])
    book.extend(['城市门取城市 1190 米以后。大桥换段从出口段 1180 米至接桥后 20 米以内，峰值所在路段见 CSV 的 peak_stage 列。上述窗口相互重叠，不能叠加计数。',''])
    book.extend(['## 赛段 P95 / 峰值（ms）',''])
    table(['赛段']+list(runs),[[title]+[fmt(val(k,stage,'p95_ms'),2)+' / '+fmt(val(k,stage),2) for k in runs] for title,stage in zip(AREAS,STAGES)])
    book.extend(['## 海底加载事件','',
        '请求和恢复列为异步上传时间片设置（ms）。生物、声音、材质及根节点列为脚本局部同步耗时（ms）。声音和材质分别在后续帧完成准备。',''])
    def ev(k,s,field='ms'):
        v=runs[k]['events'].get(s,{}).get(field)
        return fmt(v,3 if field=='ms' else 0)
    table(['运行','请求','恢复','生物','声音','材质','根节点'],
           [[k]+([ev(k,'ocean.request','count'),ev(k,'ocean.restore','count')] if 'ocean.restore' in runs[k]['events'] else ['—','—'])+
            [ev(k,'ocean.'+q) for q in ('companion','voices','skins','roots')] for k in runs])
    book.extend(['## 硬件计时与记录覆盖',''])
    table(['运行','有效 CPU','有效 GPU','CPU 中位 ms','GPU 中位 ms','镜面更新','零代 GC 增量'],
           [[k,val(k,'All','cpu_frames'),val(k,'All','gpu_frames'),fmt(val(k,'All','cpu_ms'),3),fmt(val(k,'All','gpu_ms'),3),
             val(k,'All','mirror_delta'),val(k,'All','gc0_delta')] for k in runs])
    if runs:
        m=next(iter(runs.values()))
        book.extend(['## 复核口径','',
          f'Windows 独立运行，驾驶位均衡档，{m["dimensions"]}，{m["backend"]}，垂直同步关闭。采集设备为 {m["cpu"]}、{m["gpu"]}。','',
          '- 同路线回放使用 0.05 秒模拟步长。首 120 帧不计入统计，其余切段、加载、长帧均保留。终点须到达终章 4430 米。每轮都保留相同的摄像机、画质档位和场景事件打点。独立阶段诊断结果不混入主表。桌面回放吞吐不能推算实体头显的帧率或舒适度。',
          '- 帧间隔取相邻 LateUpdate 的真实时间差。平均 FPS 为有效帧数除以这些间隔之和。分位数使用排序后位置 (N−1) × p 线性插值。仅严格大于 11 或 16 ms 的帧计入对应超限列。',
          '- 仅保留时间戳递增且硬件耗时大于零的 CPU 和 GPU 读数。回读有延迟，两者可并行。镜面和 GC 使用窗口首帧之前到最后一帧的计数差。',
          '- 三轮对照可以定位重复尖峰，不能据此隔离缓存、驱动、场景激活和后台任务的全部影响。异步请求到完成的总历时、跨帧登记耗时不等于单帧卡顿。',
          '- 在 QA 目录执行 python performance164.py --complete 可由 PerformanceRaw 中的数值记录和事件摘要重新生成本报告。设备时间戳已按各自首个有效值重置为相对刻度。',''])
    return '\n'.join(book)

def main():
    p=argparse.ArgumentParser(description=__doc__)
    release=HERE.name=='QA'
    original=HERE.parent if HERE.name=='Hitch164' else HERE
    default=HERE.parent if release else original.parents[1]/'VR_Art'/'R14_24_NEW'
    p.add_argument('--input',type=Path,default=HERE/'PerformanceRaw' if release else original)
    p.add_argument('--output',type=Path,default=default)
    p.add_argument('--complete',action='store_true')
    opts=p.parse_args()
    target=opts.output/'Reports'
    raw=opts.output/'QA'/'PerformanceRaw'
    source=opts.output/'Source'/'Performance'
    runs={};packed={};table={}
    for run in RUNS:
        data=load(opts.input,run)
        if data is None:continue
        rows,meta,archive=data
        packed[run]=archive;runs[run]=meta
        for item in groups(run,rows,meta):table[(run,item['stage'])]=item
    if not runs or (opts.complete and len(runs)!=len(RUNS)):raise ValueError('Missing '+','.join(k for k in RUNS if k not in runs))
    if len(set(tuple(r.get(q) for q in ('cpu','gpu','dimensions','backend')) for r in runs.values()))!=1:raise ValueError('Mixed hardware or resolution')
    target.mkdir(parents=True,exist_ok=True);raw.mkdir(parents=True,exist_ok=True)
    copy=raw.parent/Path(__file__).name
    if copy.resolve()!=Path(__file__).resolve():shutil.copyfile(__file__,copy)
    for k,v in packed.items():
        dest=raw/(k+'.csv.gz')
        if not dest.is_file() or gzip.decompress(dest.read_bytes())!=v:dest.write_bytes(gzip.compress(v,compresslevel=9,mtime=0))
    (raw/'conditions.json').write_bytes((json.dumps(runs,indent=2,sort_keys=True,ensure_ascii=True)+'\n').encode('ascii'))
    with (target/'Performance.csv').open('w',encoding='utf8',newline='') as f:
        w=csv.writer(f,lineterminator='\n');w.writerow(COLS)
        for rec in table.values():
            w.writerow([fmt(v,5) if isinstance(v,float) else v for v in rec.values()])
    (target/'Performance.md').write_bytes(md(table,runs).encode('utf8'))
    print('Wrote',len(table),'rows for',', '.join(runs))
if __name__=='__main__':main()
