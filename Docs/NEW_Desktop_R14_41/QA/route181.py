"""Run python -B route181.py <qa> <doc>. Read-only input CSV or CSV.GZ and LOG or TXT.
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
    ('HillZone','盘山 4500–4580 米',1,4500,4580),
    ('HillExact','盘山 4540 米所有采样',1,4540,4540),
    ('HillFirst','盘山 4540 米首帧',1,4540,4540),
    ('Mountain','盘山全段',1,0,99999),
    ('Stone','石林全段',2,0,99999),
    ('StonePass','石林 1880–2010 米',2,1880,2010),
    ('Bridge','大桥全段',4,0,99999),
    ('Dive','海底入水 570–950 米',5,570,950),
    ('Ocean','海底全段',5,0,99999),
    ('Exit','海底出口 4650–4766 米',5,4650,4766),
    ('Handoff','海底末段至终章 180 米',6,0,180),
    ('FinalEntry','终章入口 0–180 米',6,0,180),
    ('FinalGate','终章 90–108 米',6,90,108),
    ('Final','终章全段',6,0,99999),
    ('Course','全程',None,0,99999),
]
VE=('Old','New')
Frame=namedtuple('Frame','run frame stage metres wall draw rear fixed physics scan logic late prev_present gc pending loading alloc textures')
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
def load_run(qa,name):
    detail={}
    for r in read(qa/(name+'_detail.csv')):
        frame=int(r['frame'])
        check(frame not in detail,name+' duplicate detail')
        detail[frame]=tuple(float(r[t]) for t in ('FixedUpdate','PhysicsFixedUpdate','UpdateTextureStreamingManager','ScriptRunBehaviourUpdate','ScriptRunBehaviourLateUpdate','PresentAfterDraw'))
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
        row=Frame(name,f,int(r['stage']),int(r['metres']),float(r['wall_ms']),float(r['draw_ms']),float(r['rear_ms']),*detail[f][:5],detail[f-1][-1],0 if prevGC is None else gc-prevGC,int(r['stream_pending']),int(r['stream_loading']),0 if prevA is None else alloc-prevA,0 if prevT is None else textures-prevT)
        check(all(math.isfinite(x) for x in row[1:]) and row.wall>0,name+' invalid time')
        rows.append(row)
    check(len(rows)>=13000 and set(x.stage for x in rows)==set(range(7)) and rows[-1].stage==6 and rows[-1].metres>=4400,name+' short race')
    if required(qa/(name+'.log')):
        lines=logs(qa/(name+'.log'))
        hardware=benchmark(lines,name,'1','1600x900')
        done=flags(unique(lines,'ROUND BENCH '))
        resultLine=unique(lines,'R164 RESULT ')
        check(resultLine.startswith('R164 RESULT '+name+' '),name+' wrong race log')
        result=flags(resultLine)
        race=flags(unique(lines,'R165 DATA '))
        check(done['done']=='True' and done['stage']=='6' and int(done['ticks'])==len(rows),name+' incomplete')
        check(result['stageMask']=='127' and result['finished']==result['valid']=='True' and race['field']=='8' and race['active']=='7',name+' race invalid')
    return rows,route.hexdigest(),hardware
def summarise(name,ver,key,rows):
    check(rows,name+' empty '+key)
    times=[x.wall for x in rows]
    top=max(rows,key=lambda a:a.wall)
    data=dict(run=name,version=ver,window=key,frames=len(rows),mean=mean(times),p99=pct(times),peak=top.wall,
              over11=sum(x>11.11 for x in times),over16=sum(x>16 for x in times),
              peak_run=top.run,peak_frame=top.frame,peak_stage=top.stage,peak_m=top.metres)
    for field in ['draw','rear','fixed','physics','scan','logic','late','prev_present']:
        v=[getattr(r,field) for r in rows]
        data[field+'_mean']=mean(v)
        data[field+'_p99']=pct(v)
    data.update({'peak_'+k:getattr(top,k) for k in ('draw','rear','fixed','physics','scan','logic','late','prev_present','gc','pending','loading','alloc','textures')})
    data['peak_late_excl_draw']=top.late-top.draw
    mirrors=[x for x in rows if x.rear>0]
    singles=[x for x in rows if x.rear==0]
    data.update(mirror_frames=len(mirrors),mirror_interval=mean([x.wall for x in mirrors]) if mirrors else '',
                plain_interval=mean([x.wall for x in singles]) if singles else '')
    return data
def save(folder,name,data):
    with (folder/(name+'181.csv')).open('w',newline='',encoding='utf8') as h:
        w=csv.DictWriter(h,fieldnames=list(data[0]),lineterminator='\n')
        w.writeheader()
        for row in data:w.writerow({k:round(v,6) if isinstance(v,float) else v for k,v in row.items()})
CASES=[('首轮雨夜','','Night'),('首轮干地','','Dry'),('首轮干地激烈','','Wild'),
       ('复测干地激烈','Retry','Wild'),('复测干地','Retry','Dry'),('复测雨夜','Retry','Night')]
FOCUS=('Launch','MountainEntry','HillZone','HillFirst','Handoff','FinalEntry','FinalGate','Course')
TITLES={k:t for k,t,*_ in WINDOWS}
def build(qa,doc):
    signatures={};hw=set();stats=[];pooled=defaultdict(list);per={};result={}
    for label,prefix,weather in CASES:
        for v in VE:
            run='Perf181'+v+prefix+weather
            rows,sig,device=load_run(qa,run)
            check(signatures.setdefault(weather,sig)==sig,run+' different tick, stage, metres or speed')
            hw.add(device)
            rest=rows[120:]
            for k,title,stage,lo,hi in WINDOWS:
                if k=='Grid':window=rows[:120]
                elif k=='Course':window=rest
                elif k=='Handoff':
                    window=[r for r in rest if (r.stage==5 and r.metres>=4650) or (r.stage==6 and 0<=r.metres<=180)]
                else:
                    window=[r for r in rest if r.stage==stage and lo<=r.metres<=hi]
                    if k=='HillFirst':window=window[:1]
                pooled[v,k].extend(window)
                row=summarise(run,v,k,window)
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
    msg=['# NEW R14.41 · 八车离屏回放与长帧','',
        f'{cpu}，{gpu}，{api}。1600 × 900 均衡档，垂直同步关闭。按雨夜、干地、干地激烈三种条件分别运行两次。已核对十二份完成日志、赛段掩码、八车有效比赛与计时连续性。同工况四次回放的采样序号、赛段、里程和速度逐行一致。','',
        '箭头左侧为 R14.40，右侧为 R14.41。以毫秒表示时间，帧数为原始记录。发车前 120 个样本列入准备区，其余样本列入全程。P99 按从小到大排列的第 0.99 × (N − 1) 个下标线性插值。超限帧严格按大于阈值计。','',
        '## 六场合并','',
        '里程为当前赛段内记录的整数米，包含区间两端。海底末段从 4650 米起计，到终章 180 米为止。各窗口可能重叠，请勿相加。','',
        '| 区段 | 单版帧数 | 平均 | P99 | 最慢 | 超 11.11 | 超 16 |','|---|---:|---:|---:|---:|---:|---:|']
    for k,title,*_ in WINDOWS:
        msg.append('| '+title+' | '+str(result['Old',k]['frames'])+' | '+' | '.join(pair(k,f) for f in ('mean','p99','peak','over11','over16'))+' |')
    msg+=['','## 每场先统计，再取中位数','',
        '每对按同一工况、同一轮次比较，严格缩短才算改善。单帧窗口每场只有一个值，P99 与峰值相同。','',
        '| 区段 | P99 中位数 | 改善 | 峰值中位数 | 改善 |','|---|---:|---:|---:|---:|']
    for k in FOCUS:
        msg.append(f"| {TITLES[k]} | {medpair(k,'p99')} | {better(k,'p99')}/6 | {medpair(k,'peak')} | {better(k,'peak')}/6 |")
    msg+=['','## 盘山 4540 米首帧','',
         '同一整数米可能有相邻两个样本，逐场取最早到达 4540 米的一帧。全部匹配样本另见合并表。绘制调用已包含后视镜时间，固定更新已包含物理时间。','',
         '| 场次 | 引擎帧 | 间隔 | 绘制 | 其中后视镜 | 固定更新 | 其中物理 | 待加载纹理 | GC 变化 |','|---|---:|---:|---:|---:|---:|---:|---:|---:|']
    for label,*_ in CASES:
        msg.append('| '+label+' | '+' | '.join(perpair(label,'HillFirst',f) for f in ('peak_frame','peak','peak_draw','peak_rear','peak_fixed','peak_physics','peak_pending','peak_gc'))+' |')
    msg+=['','## 新版各区段最慢帧','',
          '| 区段 | 场次 | 引擎帧 | 赛段 | 米 | 间隔 | 绘制 | 含后视镜 | 固定更新 | 含物理 | 贴图扫描 |','|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|']
    for k in FOCUS:
        r=result['New',k]
        msg.append('| '+TITLES[k]+' | '+r['peak_run']+' | '+' | '.join(str(round(r[f],4)) for f in ('peak_frame','peak_stage','peak_m','peak','peak_draw','peak_rear','peak_fixed','peak_physics','peak_scan'))+' |')
    msg+=['','## 配对明细']
    for k in FOCUS:
        if k=='HillFirst':continue
        msg+=['','### '+TITLES[k],'','| 工况 | P99 | 最慢 | 最慢帧里程 |','|---|---:|---:|---:|']
        for label,*_ in CASES:
            msg.append('| '+label+' | '+' | '.join(perpair(label,k,f) for f in ('p99','peak','peak_m'))+' |')
    msg+=['','## 计时局限','',
        '这些间隔来自离屏诊断程序。主动绘制位于 LateUpdate，部分工作和提交会跨帧。各子项有嵌套，不能直接相加。镜面更新与长帧重合只能表明相关。探针、温度、后台负载与驱动等待也会影响结果。计数器为零不能排除全部 IO 或 GPU 等待。单个长帧的变化不能证明偶发卡顿已经消失。未据此换算前台、面板或头显帧率。','',
        '[逐场与合并统计](Sections181.csv) · [网页摘要](Tables181.json)','']
    cards=[]
    for title,field in [('离屏帧间隔 P99','p99'),('离屏平均帧间隔','mean'),('离屏最慢帧','peak'),('超过 11.11 毫秒','over11'),('超过 16 毫秒','over16')]:
        unit='单位为帧。' if field.startswith('over') else '单位为毫秒。'
        note='1600 × 900 均衡档。各版六场合并，区段有重叠。'+unit
        cards.append(dict(title=title,note=note,columns=['项目','R14.40','R14.41'],rows=[
            [TITLES[k],*[round(result[v,k][field],3) for v in VE]] for k in FOCUS]))
    cards.append(dict(title='六对回放的 P99',note='各场单独统计再取中位数，单位为毫秒。严格缩短计为改善。',
        columns=['项目','R14.40','R14.41','改善场次'],rows=[
            [TITLES[k],*[round(median(v,k,'p99'),3) for v in VE],str(better(k,'p99'))+'/6'] for k in FOCUS if k!='HillFirst']))
    folder=doc/'Reports'
    folder.mkdir(exist_ok=True,parents=True)
    save(folder,'Sections',stats)
    (folder/'Route181.md').write_bytes(('\n'.join(msg)).encode('utf8'))
    (folder/'Tables181.json').write_bytes((json.dumps(cards,ensure_ascii=False,indent=2)+'\n').encode('utf8'))
    print('Verified 12 races.',result['New','Course']['frames'],'frames per version.',len(stats),'sections.',len(cards),'web tables.')
    for k in FOCUS:print(TITLES[k],pair(k,'p99'),pair(k,'peak'),better(k,'p99'),better(k,'peak'))
if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument('qa',type=Path)
    p.add_argument('doc',type=Path)
    args=p.parse_args()
    build(args.qa.resolve(),args.doc.resolve())
