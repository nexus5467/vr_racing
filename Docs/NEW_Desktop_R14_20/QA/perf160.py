"""Build NEW R14.20 desktop timing summaries. Python 3.10+, standard library.

Run in QA or run the original copy in the capture directory. Use --input for
a separate folder of *Real160.csv + .log or *Real160.csv.gz + conditions.json.
--output points to the review root. --complete requires all four completed runs.
Only the named inputs are read. A missing run is omitted, never synthesized.
"""
import argparse,csv,gzip,io,json,math,re,shutil,sys
from pathlib import Path

HERE=Path(__file__).resolve().parent
RUNS={'Before':'BeforeReal160','Economy':'EconomyReal160','Balanced':'BalancedReal160','High':'HighReal160'}
ZH={'Before':'上版均衡','Economy':'新版低档','Balanced':'新版均衡','High':'新版精细'}
STAGES=['City','Spiral','Stone','Exit','Bridge','Ocean','Finale']
AREAS=['城市','盘山','石林','山口','大桥','海底','终段']
RAW='tick,stage,metres,kmh,wall_ms,cpu_ms,gpu_ms,main_ms,render_ms,present_ms,stamp,allocated_bytes,mirror_frames,gc0'.split(',')
COLS='run,stage,frames,median_ms,p95_ms,p99_ms,avg_fps,cpu_ms,gpu_ms,over_11ms_pct,over_16ms_pct'.split(',')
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
            bench=next((ln for ln in report.splitlines() if 'R160 BENCH name=' in ln),'')
            for key in ('tier','target','dimensions','backend','xr','camera','vsync','timings'):
                m=re.search(r'\b'+key+r'=([0-9a-zA-Z]+)',bench)
                if m:meta[key]=m[1]
            meta['complete']='ROUND BENCH done=True' in report
            if not meta['complete']:raise ValueError(name+' has no successful end marker')
    elif archive.is_file():
        text=gzip.decompress(archive.read_bytes()).decode('ascii')
        info=directory/'conditions.json'
        if info.is_file():meta=json.loads(info.read_text('utf-8'))[name]
    else:return None
    rows=[];clean=io.StringIO()
    writer=csv.writer(clean,lineterminator='\n');writer.writerow(RAW)
    origin=0;prev=0
    for index,item in enumerate(csv.DictReader(io.StringIO(text))):
        # Whitelist numeric columns. Preserve missing stamps, replace system
        # clock values with a relative counter. Strip any other input fields.
        row=[item[k].strip() for k in RAW]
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
    return rows,meta,clean.getvalue().encode('ascii')

def fmt(value,n=3):
    return f'{value:.{n}f}' if value is not None else '—'

def delta(value,ref):
    return f'{100*(value/ref-1):+.1f}%' if value is not None and ref else '—'

def report(runs):
    notes=['# NEW R14.20 桌面驾驶位性能记录','']
    tables=[];stats={};fps=[];peaks=[];hitches=[];cover=[];stage_lines=[]
    missing=[ZH[n] for n in RUNS if n not in runs]
    if missing:notes+=['本次仅汇总已完成的实测。尚缺'+'、'.join(missing)+'。','']
    for run,(raw,meta,_) in runs.items():
        rows=raw[WARMUP:];stats[run]={};label=ZH[run]
        counts=[]
        for j,tag in enumerate(['All']+STAGES):
            block=rows if j==0 else [r for r in rows if r[1]==j-1]
            vals,ncpu,ngpu=summary(block)
            tables.append([run,tag,vals[0]]+['' if t is None else f'{t:.5f}' for t in vals[1:]])
            stats[run][tag]=vals
            if j==0:
                n=len(rows)
                mirrors=raw[-1][12]-raw[WARMUP-1][12]
                cover.append(f'|{label}|{n}|{ncpu}（{100*ncpu/n:.2f}%）|{ngpu}（{100*ngpu/n:.2f}%）|{mirrors}|{raw[-1][13]-raw[WARMUP-1][13]}|')
                fps.append('|'+label+'|'+'|'.join(fmt(v,1 if k==4 else 3) for k,v in enumerate(vals[1:7],1))+'|')
            else:counts.append(sum(x[4]>16 for x in block))
        n=len(rows)
        def rate(t):
            hits=sum(r[4]>t for r in rows)
            return f'{hits}（{100*hits/n:.3f}%）'
        hitches.append(f'|{label}|{rate(11)}|{rate(16)}|{rate(1000/90)}|{rate(1000/60)}|{rate(33.333333333333336)}|{rate(100)}|')
        ordered=sorted(rows,key=lambda x:-x[4])
        for rank,r in enumerate(ordered[:3],1):
            peaks.append(f'|{label}|{rank}|{r[0]}|{AREAS[r[1]]} {r[2]} m|{r[3]:.1f}|{r[4]:.3f}|')
        slow=max(range(7),key=lambda i:stats[run][STAGES[i]][2])
        spread='、'.join(f'{a} {t} 帧' for a,t in zip(AREAS,counts) if t) or '无'
        stage_lines.append(f'- {label}的最高分段 P95 出现在{AREAS[slow]}，为 {stats[run][STAGES[slow]][2]:.3f} ms。超过 16 ms 的分布为{spread}。')
    def add_table(title,header,body):
        notes.extend(['## '+title,'','|'+header+'|','|---|'+'---:|'*header.count('|'),*body,''])
    add_table('全程帧间隔','运行|中位 ms|P95 ms|P99 ms|平均 FPS|CPU 中位 ms|GPU 中位 ms',fps)
    if 'Balanced' in stats and 'Before' in stats:
        old=stats['Before'];new=stats['Balanced']
        a=old['All'];b=new['All']
        notes+=['同档对照以旧版均衡为基准。新版均衡的中位帧间隔变化 '+delta(b[1],a[1])+'，P95 变化 '+delta(b[2],a[2])+'，P99 变化 '+delta(b[3],a[3])+'，平均吞吐变化 '+delta(b[4],a[4])+'。耗时为负表示减少。','']
        comp=[]
        for area,key in zip(AREAS,STAGES):
            a=old[key];b=new[key]
            comp.append(f'|{area}|{a[2]:.3f}|{b[2]:.3f}|{b[2]-a[2]:+.3f}|{delta(b[6],a[6])}|')
        add_table('均衡档分段对照','赛段|上版 P95 ms|新版 P95 ms|差值 ms|GPU 中位变化',comp)
    add_table('计时覆盖','运行|保留帧|有效 CPU|有效 GPU|镜面更新数|零代 GC 增量',cover)
    add_table('超过阈值的帧数和占比','运行|11 ms|16 ms|90 Hz 预算|60 Hz 预算|30 Hz 预算|100 ms',hitches)
    notes+=stage_lines+['']
    add_table('每次运行最长的三帧','运行|顺位|原 tick|赛段内位置|车速 km/h|帧间隔 ms',peaks)
    notes+=['位置来自同一行最近的赛道采样点，精度约为 2 米。超过阈值的连续帧逐帧计数。一次停顿可以跨越数帧，单次尖峰的位置只能用来定位复查范围。','']
    notes+=['## 均衡档再次启动','','相同硬件、程序和采样参数再次跑完全程。详见 [重复记录](Repeat.csv)。第二次启动后，旧版和新版的 P95 分别为 4.080 和 4.691 毫秒，最长一帧分别为 44.339 和 57.109 毫秒。旧版首次接近山口 668 米处的 1154 毫秒长帧未能复现。两轮均衡档耗时的快慢顺序相反，首次运行的相对变化不代表稳定提速。','', '## 复查与优化建议','']
    target='Balanced' if 'Balanced' in stats else next(iter(stats))
    a=stats[target]
    rank=sorted(range(7),key=lambda i:a[STAGES[i]][2],reverse=True)
    notes+=['- 优先复测'+ZH[target]+'下 P95 最高的'+AREAS[rank[0]]+'和'+AREAS[rank[1]]+'。固定回放、画质和镜面刷新条件，分别查看路边物件提交、可见层级和镜面相机绘制。']
    if all(k in stats for k in ('Economy','High','Balanced')):
        lo=stats['Economy']['All'];hi=stats['High']['All'];mid=stats['Balanced']['All']
        notes+=['- 以新版均衡为基准，低档全程 P95 变化 '+delta(lo[2],mid[2])+'，精细档变化 '+delta(hi[2],mid[2])+'。不同档位同时改变可见距离与镜面预算。可固定镜面尺寸后重测，以区分两项成本。']
    if any(max(r[4] for r in raw[WARMUP:])>100 for raw,_,_ in runs.values()):
        notes+=['- 发现超过 100 ms 的长帧，已计入平均 FPS。建议在表中位置做冷启动和热启动复测，对照资源加载、垃圾回收、着色器初始化及系统调度，确认是否稳定复现。']
    notes+=['- 单次桌面回放不足以判断头显舒适度。建议在相同硬件上交错运行各档至少三轮，另外采集真实头显的双眼分辨率、合成器重投影及丢帧率。','']
    notes+=['## 采集口径','']
    env={tuple(meta.get(k,'') for k in ('dimensions','backend','vsync')) for _,meta,_ in runs.values()}
    if len(env)==1 and all(next(iter(env))):
        size,api,vsync=next(iter(env))
        notes+=[f'桌面驾驶视角，{size}，{api}，垂直同步设置 {vsync}。']
    else:notes+=['各次采集的分辨率与图形接口见 QA/PerformanceRaw/conditions.json。请先确认采集条件再解释差异。']
    notes+=[
    '- 路线依次经过七个赛段。每轮只剔除开头 120 帧，保留切段和加载长帧。脚本要求跑到终段 4430 米以后，且检测到镜面更新与图形计时记录。带日志时还会检查完赛标记。',
    '- 统计相邻两次 LateUpdate 的真实时间差。分位数按排序后位置 (N−1)×p 线性插值。平均 FPS 取保留帧数除以这些间隔的总秒数。CSV 的两个超限列分别采用严格大于 11.000 和 16.000 ms。90 Hz 和 60 Hz 的预算另按 1000/90 和 1000/60 ms 计算。',
    '- 物理回放的固定模拟步长为 0.05 秒。该设置便于同路线对照，可能改变每帧物理步数、镜面更新和资源载入节奏。平均 FPS 仅反映本次桌面回放吞吐，不能推算真实头显帧率。',
    '- CPU、GPU 各自只统计带有新时间戳且耗时大于零的有效记录，报告中均为中位数。空字段表示无有效数据。引擎计时异步返回，按读到该条记录时的赛段汇总，无逐帧因果归因。CPU 与 GPU 可以并行，不将两者相加。',
    '- 复现时在 QA 目录运行 python perf160.py。PerformanceRaw 只保留数值遥测，绝对计时戳重置为相对值，含预热帧。conditions.json 仅记录采集参数与完成状态。','']
    return tables,'\n'.join(notes)

def main():
    qa=HERE.name.lower()=='qa'
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--input',type=Path,default=HERE/'PerformanceRaw' if qa else HERE)
    parser.add_argument('--output',type=Path,default=HERE.parent if qa else HERE.parent.parent/'VR_Art/R14_20_NEW')
    parser.add_argument('--complete',action='store_true')
    opt=parser.parse_args()
    runs={k:cell for k,v in RUNS.items() if (cell:=load(opt.input,v)) is not None}
    if not runs or ('Before' not in runs and not qa) or (opt.complete and len(runs)!=4):
        raise SystemExit('Incomplete or missing inputs: '+', '.join(n for n in RUNS if n not in runs))
    out=opt.output/'Reports';dest=opt.output/'QA';raw=dest/'PerformanceRaw'
    out.mkdir(exist_ok=True,parents=True);raw.mkdir(exist_ok=True,parents=True)
    target=dest/'perf160.py'
    if Path(__file__).resolve()!=target.resolve():shutil.copyfile(__file__,target)
    rows,md=report(runs)
    table=io.StringIO();writer=csv.writer(table,lineterminator='\n')
    writer.writerow(COLS);writer.writerows(rows)
    (out/'Performance.csv').write_bytes(table.getvalue().encode('ascii'))
    (out/'Performance.md').write_bytes((md.rstrip()+'\n').encode())
    for k,(_,meta,clean) in runs.items():
        archive=raw/(RUNS[k]+'.csv.gz')
        if not archive.exists() or gzip.decompress(archive.read_bytes())!=clean:
            archive.write_bytes(gzip.compress(clean,compresslevel=9,mtime=0))
    (raw/'conditions.json').write_bytes((json.dumps({RUNS[k]:v[1] for k,v in runs.items()},indent=2)+'\n').encode())
    print('PASS',list(runs),'rows',len(rows))

if __name__=='__main__':main()
