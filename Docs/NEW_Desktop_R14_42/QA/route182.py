"""Run python -B route182.py <qa> <doc>. Read-only input CSV or CSV.GZ and LOG or TXT.
Outputs are written only beneath <doc>/Reports after both versions match.
"""
import argparse,csv,gzip,hashlib,json,math,re,statistics as stat
from collections import namedtuple,defaultdict
from pathlib import Path

WINDOWS=[
    ('Grid','发车准备',0,0,99999),
    ('Launch','城市起步 0–180 米',0,0,180),
    ('City','城市全段',0,0,99999),
    ('MountainEntry','盘山入口 0–180 米',1,0,180),
    ('Hill380Zone','盘山 340–420 米',1,340,420),
    ('Hill380Exact','盘山 380 米所有采样',1,380,380),
    ('Hill380First','盘山 380 米首帧',1,380,380),
    ('HillZone','盘山 4500–4580 米',1,4500,4580),
    ('HillExact','盘山 4540 米所有采样',1,4540,4540),
    ('HillFirst','盘山 4540 米首帧',1,4540,4540),
    ('Mountain','盘山全段',1,0,99999),
    ('Stone','石林全段',2,0,99999),
    ('StonePass','石林 1880–2010 米',2,1880,2010),
    ('Pass','山口全段',3,0,99999),
    ('Bridge','大桥全段',4,0,99999),
    ('Dive','海底入水 570–950 米',5,570,950),
    ('Ocean','海底全段',5,0,99999),
    ('Exit','海底出口 4650–4766 米',5,4650,4766),
    ('Handoff','海底末段至终章 180 米',6,0,180),
    ('FinalEntry','终章入口 0–180 米',6,0,180),
    ('FinalGate','终章 90–108 米',6,90,108),
    ('Final96Exact','终章 96 米所有采样',6,96,96),
    ('Final96First','终章 96 米首帧',6,96,96),
    ('FinalSwitch','终章切换事件帧',6,0,99999),
    ('Final','终章全段',6,0,99999),
    ('Course','全程',None,0,99999),
]
VE=('Old','New')
Frame=namedtuple('Frame','run frame stage metres wall draw rear fixed physics scan logic late script_fixed prev_present gc pending loading alloc textures')
def check(condition,reason):
    if not condition:raise ValueError(reason)
def native(path):
    if path.is_file():return path
    alt=path.with_suffix('.txt') if path.suffix=='.log' else path.with_suffix('.csv.gz')
    return alt if alt.is_file() else None
def required(path):
    result=native(path)
    if not result:raise FileNotFoundError(path)
    return result
def read(path):
    f=required(path)
    op=gzip.open if f.suffix=='.gz' else open
    with op(f,'rt',encoding='utf-8-sig',newline='') as stream:
        yield from csv.DictReader(stream)
def mean(x):return math.fsum(x)/len(x)
def pct(vals):
    x=sorted(vals);p=.99*(len(x)-1);j=int(p)
    return x[j]+(p-j)*(x[min(j+1,len(x)-1)]-x[j])
def flags(s):return dict(re.findall(r'(\w+)=(\S+)',s))
def logs(path):
    lines=required(path).read_text('utf-8-sig',errors='replace').splitlines()
    check(not any('Exception:' in l or 'Shader error' in l for l in lines),str(path)+' runtime problem')
    return lines
def unique(lines,prefix):
    hits=[s for s in lines if s.startswith(prefix)]
    check(len(hits)==1,'Expected one '+prefix)
    return hits[0]
def benchmark(lines,stem,level,res):
    bench=unique(lines,'R160 BENCH ')
    fields=flags(bench)
    check(all(fields.get(k)==v for k,v in dict(name=stem,tier=level,dimensions=res,vsync='0',camera='True',xr='False').items()),bench)
    spec=re.search(r'backend=(.*?) gpu=(.*?) cpu=(.*?) vram=',bench)
    check(spec,bench)
    return spec.groups()
def events(lines,rows,name):
    events=defaultdict(list)
    for line in lines:
        if not line.startswith('R161 EVENT finale.'):continue
        e=flags(line)
        key=line.split()[2].split('.')[1]
        if key not in ('switch','prepared','prechecked'):continue
        frame=int(e['f'])
        ms=float(e['ms'])
        count=int(e['count'])
        check(1<=frame<=len(rows) and rows[frame-1].frame==frame and math.isfinite(ms) and ms>=0 and count>=0,name+' invalid event '+key)
        events[key].append((frame,ms,count))
    check(len(events['switch'])==len(events['prepared'])==1,name+' invalid switch markers')
    frame,ms,count=events['switch'][0]
    check(all(x[0]==frame for key in ('prepared','prechecked') for x in events[key]),name+' unpaired switch trace')
    check(events['prepared'][0][1]<=ms,name+' timing reversed')
    row=rows[frame-1]
    check(row.stage==6 and row.metres<=180,name+' switch outside entry')
    return dict(switch_frame=frame,switch_m=row.metres,switch_ms=ms,switch_hidden=count,
                prepared_ms=events['prepared'][0][1],prechecked_events=len(events['prechecked']),
                prechecked_skipped=sum(x[2] for x in events['prechecked']) if events['prechecked'] else None)
def load_run(qa,name):
    detail={}
    for r in read(qa/(name+'_detail.csv')):
        frame=int(r['frame'])
        check(frame not in detail,name+' duplicate detail')
        detail[frame]=tuple(float(r[t]) for t in ('FixedUpdate','PhysicsFixedUpdate','UpdateTextureStreamingManager','ScriptRunBehaviourUpdate','ScriptRunBehaviourLateUpdate','ScriptRunBehaviourFixedUpdate','PresentAfterDraw'))
    route=hashlib.sha256()
    rows=[]
    gc=alloc=textures=None
    for j,r in enumerate(read(qa/(name+'.csv'))):
        f=int(r['frame'])
        check(int(r['tick'])==j and f==j+1 and f in detail and f-1 in detail,name+' sample continuity')
        route.update(('/'.join(r[k] for k in ('tick','stage','metres','kmh'))+'\n').encode())
        prevGC=gc;gc=int(r['gc0'])
        prevA=alloc;alloc=int(r['allocated_bytes'])
        prevT=textures;textures=int(r['texture_bytes'])
        row=Frame(name,f,int(r['stage']),int(r['metres']),float(r['wall_ms']),float(r['draw_ms']),float(r['rear_ms']),*detail[f][:6],detail[f-1][-1],0 if prevGC is None else gc-prevGC,int(r['stream_pending']),int(r['stream_loading']),0 if prevA is None else alloc-prevA,0 if prevT is None else textures-prevT)
        check(all(math.isfinite(x) for x in row[1:]) and row.wall>0,name+' invalid time')
        rows.append(row)
    check(len(rows)>=13000 and set(x.stage for x in rows)==set(range(7)) and rows[-1].stage==6 and rows[-1].metres>=4400,name+' short race')
    if required(qa/(name+'.log')):
        lines=logs(qa/(name+'.log'))
        hardware=benchmark(lines,name,'1','640x360')
        targets=[flags(line) for line in lines if line.startswith('R172 ACTIVE ')]
        check([int(x['tick']) for x in targets]==[175,385,7450,12000],name+' missing R172 ACTIVE')
        check(all(q.get(k)==v for q in targets for k,v in dict(tier='1',mode='0',size='1600x900',msaa='2').items()),name+' offscreen mismatch')
        check((int(targets[0]['wet'])>0)==name.endswith('Night'),name+' wet surface mismatch')
        done=flags(unique(lines,'ROUND BENCH '))
        resultLine=unique(lines,'R164 RESULT ')
        check(resultLine.startswith('R164 RESULT '+name+' '),name+' wrong race log')
        result=flags(resultLine)
        race=flags(unique(lines,'R165 DATA '))
        check(done['done']=='True' and done['stage']=='6' and int(done['ticks'])==len(rows),name+' incomplete')
        check(result['stageMask']=='127' and result['finished']==result['valid']=='True' and race['field']=='8' and race['active']=='7',name+' race invalid')
    return rows,route.hexdigest(),hardware,events(lines,rows,name)
def summarise(name,ver,key,rows):
    check(rows,name+' empty '+key)
    times=[x.wall for x in rows]
    top=max(rows,key=lambda a:a.wall)
    data=dict(run=name,version=ver,window=key,frames=len(rows),mean=mean(times),p99=pct(times),peak=top.wall,
              over11=sum(x>11.11 for x in times),over16=sum(x>16 for x in times),
              peak_run=top.run,peak_frame=top.frame,peak_stage=top.stage,peak_m=top.metres)
    for field in ['draw','rear','fixed','physics','scan','logic','late','script_fixed','prev_present']:
        v=[getattr(r,field) for r in rows]
        data[field+'_mean']=mean(v)
        data[field+'_p99']=pct(v)
        if field in ('fixed','physics','script_fixed'):
            peak=max(rows,key=lambda a:getattr(a,field))
            data.update({field+'_max':getattr(peak,field),field+'_max_run':peak.run,
                         field+'_max_frame':peak.frame,field+'_max_stage':peak.stage,
                         field+'_max_m':peak.metres,field+'_max_interval':peak.wall})
    data.update({'peak_'+k:getattr(top,k) for k in ('draw','rear','fixed','physics','scan','logic','late','script_fixed','prev_present','gc','pending','loading','alloc','textures')})
    data['peak_late_excl_draw']=top.late-top.draw
    mirrors=[x for x in rows if x.rear>0]
    singles=[x for x in rows if x.rear==0]
    data.update(mirror_frames=len(mirrors),mirror_interval=mean([x.wall for x in mirrors]) if mirrors else '',
                plain_interval=mean([x.wall for x in singles]) if singles else '')
    # Only per-run FinalSwitch rows contain the actual trace values.
    data.update({k:None for k in ('switch_frame','switch_m','switch_ms','switch_hidden',
                                   'prepared_ms','prechecked_events','prechecked_skipped')})
    return data
def save(folder,name,data):
    with (folder/(name+'182.csv')).open('w',newline='',encoding='utf8') as h:
        w=csv.DictWriter(h,fieldnames=list(data[0]),lineterminator='\n')
        w.writeheader()
        for row in data:w.writerow({k:round(v,6) if isinstance(v,float) else v for k,v in row.items()})
CASES=[('首轮雨夜','','Night'),('首轮干地','','Dry'),('首轮干地激烈','','Wild'),
       ('复测干地激烈','Retry','Wild'),('复测干地','Retry','Dry'),('复测雨夜','Retry','Night')]
FIRST=('Hill380First','HillFirst','Final96First')
FOCUS=('Launch','MountainEntry','Hill380Zone','Hill380First','HillZone','HillFirst',
       'Handoff','FinalEntry','FinalGate','Final96First','FinalSwitch','Course')
TITLES={k:t for k,t,*_ in WINDOWS}
def build(qa,doc):
    signatures={};hw=set();stats=[];pooled=defaultdict(list);per={};result={}
    for label,prefix,weather in CASES:
        for v in VE:
            run='Perf182'+v+prefix+weather
            rows,sig,device,trace=load_run(qa,run)
            check(signatures.setdefault(weather,sig)==sig,run+' different tick, stage, metres or speed')
            hw.add(device)
            rest=rows[120:]
            for k,title,stage,lo,hi in WINDOWS:
                if k=='Grid':window=rows[:120]
                elif k=='Course':window=rest
                elif k=='FinalSwitch':window=[rows[trace['switch_frame']-1]]
                elif k=='Handoff':
                    window=[r for r in rest if (r.stage==5 and r.metres>=4650) or (r.stage==6 and 0<=r.metres<=180)]
                else:
                    window=[r for r in rest if r.stage==stage and lo<=r.metres<=hi]
                    if k in FIRST:window=window[:1]
                pooled[v,k].extend(window)
                row=summarise(run,v,k,window)
                if k=='FinalSwitch':row.update(trace)
                per[v,k,label]=row
                stats.append(row)
    check(len(hw)==1,'Hardware changed during test')
    api,gpu,cpu=hw.pop()
    for k,*_ in WINDOWS:
        check(len(pooled['Old',k])==len(pooled['New',k]),'Sample count mismatch '+k)
        for v in VE:
            row=summarise('All',v,k,pooled[v,k])
            stats.append(row);result[v,k]=row
    def pair(k,field):
        return ' → '.join(str(round(result[v,k][field],3)) for v in VE)
    def median(v,k,field):
        return stat.median(per[v,k,l][field] for l,*_ in CASES)
    def better(k,field):
        return sum(per['New',k,l][field]<per['Old',k,l][field] for l,*_ in CASES)
    def medpair(k,field):
        return ' → '.join(f'{median(v,k,field):.3f}' for v in VE)
    def perpair(l,k,field):
        return ' → '.join(str(round(per[v,k,l][field],4)) for v in VE)
    msg=['# NEW R14.42 · 八车离屏回放与长帧','',
        f'{cpu}，{gpu}，{api}。均衡档，垂直同步关闭，桌面 812 驾驶位。程序窗口为 640 × 360，离屏渲染目标为 1600 × 900、2× MSAA。每场以 4 条 R172 ACTIVE 记录核对目标尺寸、抗锯齿与模式。已核对十二份完成日志、七段路线、八车有效比赛与计时连续性。同工况四次回放的采样序号、赛段、里程和速度逐行一致。','',
        '先运行 R14.41 六场，再运行 R14.42 六场，每版按雨夜、干地、干地激烈、复测干地激烈、复测干地、复测雨夜的次序。旧版首轮期间同时准备部分场景资产。当地时间 13:55:04–13:55:48 的单线程着色器预检还与旧版首轮干地后段及激烈场开场有重叠。保留全部样本，并单列三对复测。运行顺序、温度、后台任务和缓存可能影响两版差距。','',
        '箭头左侧为 R14.41，右侧为 R14.42。以毫秒表示时间，帧数为原始记录。发车前 120 个样本列入准备区，其余样本列入全程。P99 按从小到大排列的第 0.99 × (N − 1) 个下标线性插值。超限帧严格按大于阈值计。','',
        '## 六场合并','',
        '里程为当前赛段内记录的整数米，包含区间两端。海底末段从 4650 米起计，到终章 180 米为止。终章 96 米首帧按里程取样，切换事件帧按引擎帧号匹配。窗口可能重叠，请勿相加。仅六帧的小样本优先看逐场值和中位数。','',
        '| 区段 | 单版帧数 | 平均 | P99 | 最慢 | 超 11.11 | 超 16 |','|---|---:|---:|---:|---:|---:|---:|']
    for k,title,*_ in WINDOWS:
        msg.append('| '+title+' | '+str(result['Old',k]['frames'])+' | '+' | '.join(pair(k,f) for f in ('mean','p99','peak','over11','over16'))+' |')
    msg+=['','## 每场先统计，再取中位数','',
        '每对按同一工况、同一轮次比较，严格缩短才算改善。单帧窗口每场只有一个值，P99 与峰值相同。','',
        '| 区段 | P99 中位数 | 改善 | 峰值中位数 | 改善 |','|---|---:|---:|---:|---:|']
    for k in FOCUS:
        msg.append(f"| {TITLES[k]} | {medpair(k,'p99')} | {better(k,'p99')}/6 | {medpair(k,'peak')} | {better(k,'peak')}/6 |")
    msg+=['','## 三对复测','',
          '单独观察各版后三场。每项为三场统计量的中位数，仍受版本先后顺序影响。','',
          '| 区段 | P99 中位数 | 峰值中位数 | 原生物理最大值中位数 |','|---|---:|---:|---:|']
    for k in FOCUS:
        values=[' → '.join(f'{stat.median(per[v,k,l][field] for l,tag,_ in CASES if tag):.3f}' for v in VE)
                for field in ('p99','peak','physics_max')]
        msg.append('| '+TITLES[k]+' | '+' | '.join(values)+' |')
    msg+=['','## 固定更新与物理','',
          'FixedUpdate 记录整个固定更新组，PhysicsFixedUpdate 为其中的引擎物理，ScriptRunBehaviourFixedUpdate 为脚本固定更新。每个引擎帧可能有多个固定步，表内为各自的帧内累计值。最大值独立取样，和最长帧不一定同帧。','',
          '| 区段 | 固定更新 P99 | 脚本固定更新 P99 | 原生物理 P99 | 固定更新最大 | 脚本固定更新最大 | 原生物理最大 |','|---|---:|---:|---:|---:|---:|---:|']
    for k in FOCUS:
        msg.append('| '+TITLES[k]+' | '+' | '.join(pair(k,f) for f in ('fixed_p99','script_fixed_p99','physics_p99','fixed_max','script_fixed_max','physics_max'))+' |')
    msg+=['','### 盘山 340–420 米各场物理最高点','',
          '上一轮一场激烈复测在 380 米出现过原生物理长帧。这里保留六对窗口内的峰值位置和对应帧间隔，再单独检查 380 米首帧。单次尖峰不足以认定有固定热点。','',
          '| 场次 | 引擎帧 | 米 | 原生物理 | 对应帧间隔 | 窗口间隔 P99 |','|---|---:|---:|---:|---:|---:|']
    for label,*_ in CASES:
        msg.append('| '+label+' | '+' | '.join(perpair(label,'Hill380Zone',f) for f in ('physics_max_frame','physics_max_m','physics_max','physics_max_interval','p99'))+' |')
    for key in FIRST:
        msg+=['','### '+TITLES[key],'',
             '逐场取到达该整数米的第一个记录。若同一米有连续多帧，全部样本见合并表。','',
             '| 场次 | 引擎帧 | 间隔 | 绘制 | 后视镜 | 固定更新 | 原生物理 | 脚本固定更新 | 待加载纹理 | GC 变化 |','|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|']
        for label,*_ in CASES:
            msg.append('| '+label+' | '+' | '.join(perpair(label,key,f) for f in ('peak_frame','peak','peak_draw','peak_rear','peak_fixed','peak_physics','peak_script_fixed','peak_pending','peak_gc'))+' |')
    def path_count(v):
        return sum(bool(per[v,'FinalSwitch',label]['prechecked_events']) for label,*_ in CASES)
    def tracepair(label,field):
        return ' → '.join('—' if x is None else str(round(x,4))
                          for x in [per[v,'FinalSwitch',label][field] for v in VE])
    msg+=['','## 终章切换路径','',
          '以 R161 EVENT finale.switch 的 f 关联主表 frame 与固定更新计时。切换计时从启动终章局部显示起算，已包含 finale.prepared。两者之差覆盖准备完成后的场景遮蔽等操作。finale.prechecked 是走预检路径时的标记，count 记录跳过的对象数，标记本身的 ms 不代表提前检查总开销。无标记时跳过数留空。','',
          f"每版六场，预检路径记录 {path_count('Old')} → {path_count('New')} 场。切换本身耗时中位数为 {medpair('FinalSwitch','switch_ms')} 毫秒，事件所在帧的间隔中位数为 {medpair('FinalSwitch','peak')} 毫秒。", '',
          '| 场次 | 引擎帧 | 米 | 帧间隔 | 准备 | 切换全段 | 已隐藏数 | 预检标记数 | 跳过数 |','|---|---:|---:|---:|---:|---:|---:|---:|---:|']
    for label,*_ in CASES:
        msg.append('| '+label+' | '+' | '.join(tracepair(label,f) for f in ('switch_frame','switch_m','peak','prepared_ms','switch_ms','switch_hidden','prechecked_events','prechecked_skipped'))+' |')
    msg+=['','## 新版各区段最慢帧','',
          '| 区段 | 场次 | 引擎帧 | 赛段 | 米 | 间隔 | 绘制 | 含后视镜 | 固定更新 | 含物理 | 贴图扫描 |','|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|']
    for k in FOCUS:
        r=result['New',k]
        msg.append('| '+TITLES[k]+' | '+r['peak_run']+' | '+' | '.join(str(round(r[f],4)) for f in ('peak_frame','peak_stage','peak_m','peak','peak_draw','peak_rear','peak_fixed','peak_physics','peak_scan'))+' |')
    msg+=['','## 配对明细']
    for k in FOCUS:
        if k in FIRST or k=='FinalSwitch':continue
        msg+=['','### '+TITLES[k],'','| 工况 | P99 | 最慢 | 最慢帧里程 |','|---|---:|---:|---:|']
        for label,*_ in CASES:
            msg.append('| '+label+' | '+' | '.join(perpair(label,k,f) for f in ('p99','peak','peak_m'))+' |')
    msg+=['','## 计时局限','',
        '这些间隔来自离屏诊断程序。主动绘制位于 LateUpdate，部分工作和提交会跨帧。各子项有嵌套，不能直接相加。镜面更新与长帧重合只能表明相关。探针、温度、后台负载与驱动等待也会影响结果。计数器为零不能排除全部 IO 或 GPU 等待。单个长帧的变化不能证明偶发卡顿已经消失。未据此换算前台、面板或头显帧率。','',
        '[逐场与合并统计](Sections182.csv) · [网页摘要](Tables182.json)','']
    cards=[]
    for title,field in [('离屏帧间隔 P99','p99'),('离屏平均帧间隔','mean'),('离屏最慢帧','peak'),('超过 11.11 毫秒','over11'),('超过 16 毫秒','over16')]:
        unit='单位为帧。' if field.startswith('over') else '单位为毫秒。'
        note='1600 × 900 均衡档。各版六场合并，区段有重叠。'+unit
        cards.append(dict(title=title,note=note,columns=['项目','R14.41','R14.42'],rows=[
            [TITLES[k],*[round(result[v,k][field],3) for v in VE]] for k in FOCUS]))
    cards.append(dict(title='六对回放的 P99',note='各场单独统计再取中位数，单位为毫秒。严格缩短计为改善。',
        columns=['项目','R14.41','R14.42','改善场次'],rows=[
            [TITLES[k],*[round(median(v,k,'p99'),3) for v in VE],str(better(k,'p99'))+'/6'] for k in FOCUS if k not in FIRST and k!='FinalSwitch']))
    cards.append(dict(title='盘山物理与终章切换',note='各版六场。总耗时与物理更新有嵌套，不可相加。预检路径按有标记的场数统计。',
        columns=['计量项','R14.41','R14.42'],rows=[
            ['340–420 米原生物理 P99（毫秒）',*[round(result[v,'Hill380Zone']['physics_p99'],4) for v in VE]],
            ['380 米首帧原生物理中位数（毫秒）',*[round(median(v,'Hill380First','peak_physics'),4) for v in VE]],
            ['380 米首帧间隔中位数（毫秒）',*[round(median(v,'Hill380First','peak'),4) for v in VE]],
            ['终章切换时长中位数（毫秒）',*[round(median(v,'FinalSwitch','switch_ms'),4) for v in VE]],
            ['终章切换帧间隔中位数（毫秒）',*[round(median(v,'FinalSwitch','peak'),4) for v in VE]],
            ['预检路径（场）',*[path_count(v) for v in VE]]]))
    folder=doc/'Reports'
    folder.mkdir(exist_ok=True,parents=True)
    save(folder,'Sections',stats)
    (folder/'Route182.md').write_bytes(('\n'.join(msg)).encode('utf8'))
    (folder/'Tables182.json').write_bytes((json.dumps(cards,ensure_ascii=False,indent=2)+'\n').encode('utf8'))
    print('Verified 12 races.',result['New','Course']['frames'],'frames per version.',len(stats),'sections.',len(cards),'web tables.')
    for k in FOCUS:print(TITLES[k],pair(k,'p99'),pair(k,'peak'),better(k,'p99'),better(k,'peak'))
    print('340–420m physics max',pair('Hill380Zone','physics_max'),'380m median',medpair('Hill380First','peak'))
    print('Switch median',medpair('FinalSwitch','switch_ms'),'prechecked races',[path_count(v) for v in VE])
if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument('qa',type=Path)
    p.add_argument('doc',type=Path)
    args=p.parse_args()
    build(args.qa.resolve(),args.doc.resolve())
