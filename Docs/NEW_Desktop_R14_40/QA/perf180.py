"""Run python -B perf180.py <qa> <doc>. Read-only input CSV or CSV.GZ and LOG or TXT.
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
    ('Mountain','盘山全段',1,0,99999),
    ('Stone','石林全段',2,0,99999),
    ('StonePass','石林 1880–2010 米',2,1880,2010),
    ('Bridge','大桥全段',4,0,99999),
    ('Dive','海底入水 570–950 米',5,570,950),
    ('Ocean','海底全段',5,0,99999),
    ('Exit','海底出口 4650–4766 米',5,4650,4766),
    ('FinalEntry','终章入口 0–180 米',6,0,180),
    ('FinalGate','终章 90–108 米',6,90,108),
    ('Final','终章全段',6,0,99999),
    ('Course','全程',None,0,99999),
]
VE=('Old','New')
Frame=namedtuple('Frame','run frame stage metres wall draw rear fixed physics scan logic late prev_present gc')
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
def screen(qa,ver,r):
    name='Screen180'+ver+'QHDNightNative'
    folder=qa/('Clock'+str(r))
    lines=logs(folder/(name+'.log'))
    hardware=benchmark(lines,name,'3','2560x1440')
    markers=[flags(x) for x in lines if x.startswith('R173 CLOCK ')]
    check(len(markers)==3 and unique(lines,'ROUND BENCH ').startswith('ROUND BENCH done=True'),str(folder/name)+' incomplete')
    for row in markers:
        expected=dict(active='True',actual='2560x1440',cam='True',mode='0',ngx='False',tier='3',vsync='0')
        check(all(row.get(k)==v for k,v in expected.items()),str(folder/name)+' '+str(row))
    x=[r for r in read(folder/(name+'_clock.csv')) if 460<=int(r['frame'])<=830 or 880<=int(r['frame'])<=1280]
    check([int(r['frame']) for r in x]==list(range(460,831))+list(range(880,1281)),name+' clock continuity')
    ms=[float(r['ms']) for r in x]
    gpu=[float(r['gpu_ms']) for r in x if float(r['gpu_ms'])>0]
    check(len(gpu)>740 and all(math.isfinite(v) and v>0 for v in ms+gpu),name+' invalid GPU samples')
    return dict(version=ver,run=r,focus=len(markers),frames=len(ms),gpu_n=len(gpu),fps=1000/mean(ms),gpu_ms=mean(gpu),p99_ms=pct(ms),peak_ms=max(ms),over11=sum(v>11.11 for v in ms),over16=sum(v>16 for v in ms)),hardware
def load_run(qa,name):
    detail={}
    for r in read(qa/(name+'_detail.csv')):
        frame=int(r['frame'])
        check(frame not in detail,name+' duplicate detail')
        detail[frame]=tuple(float(r[t]) for t in ('FixedUpdate','PhysicsFixedUpdate','UpdateTextureStreamingManager','ScriptRunBehaviourUpdate','ScriptRunBehaviourLateUpdate','PresentAfterDraw'))
    route=hashlib.sha256()
    rows=[]
    gc=None
    for j,r in enumerate(read(qa/(name+'.csv'))):
        f=int(r['frame'])
        check(int(r['tick'])==j and f==j+1 and f in detail and f-1 in detail,name+' sample continuity')
        route.update(('/'.join(r[k] for k in ('tick','stage','metres','kmh'))+'\n').encode())
        prevGC=gc;gc=int(r['gc0'])
        row=Frame(name,f,int(r['stage']),int(r['metres']),float(r['wall_ms']),float(r['draw_ms']),float(r['rear_ms']),*detail[f][:5],detail[f-1][-1],0 if prevGC is None else gc-prevGC)
        check(all(math.isfinite(x) for x in row[1:]) and row.wall>0,name+' invalid time')
        rows.append(row)
    check(len(rows)>=13000 and set(x.stage for x in rows)==set(range(7)) and rows[-1].stage==6 and rows[-1].metres>=4400,name+' short race')
    hardware=None
    if native(qa/(name+'.log')):
        lines=logs(qa/(name+'.log'))
        hardware=benchmark(lines,name,'1','1600x900')
        done=flags(unique(lines,'ROUND BENCH '))
        result=flags(unique(lines,'R164 RESULT '))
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
    return data
def save(folder,name,data):
    with (folder/(name+'180.csv')).open('w',newline='',encoding='utf8') as h:
        w=csv.DictWriter(h,fieldnames=list(data[0]),lineterminator='\n')
        w.writeheader()
        for row in data:w.writerow({k:round(v,6) if isinstance(v,float) else v for k,v in row.items()})
def build(qa,doc):
    trials=[]
    hw=set()
    for ver in VE:
        for r in (1,2,3):
            trial,device=screen(qa,ver,r)
            trials.append(trial)
            hw.add(device)
    med={v:{k:stat.median(x[k] for x in trials if x['version']==v) for k in ['fps','gpu_ms','p99_ms','peak_ms']} for v in VE}
    stats=[];tracks=[];peaks=[]
    pooled=defaultdict(list)
    signatures={}
    for weather in ('Night','Dry','Wild'):
        for attempt in ('','Retry'):
            for ver in VE:
                stem='Perf180'+ver+attempt+weather
                if attempt and ver=='New' and not native(qa/(stem+'.csv')):
                    stem='Perf180Retry'+weather
                run,signature,device=load_run(qa,stem)
                if device:hw.add(device)
                check(signatures.setdefault(weather,signature)==signature,stem+' route mismatch in tick, stage, metres or kmh')
                tracks.append(dict(run=stem,version=ver,group=weather,repeat=int(bool(attempt)),frames=len(run),logged=int(device is not None),route_sha256=signature))
                rest=run[120:]
                for key,title,stage,lo,hi in WINDOWS:
                    window=run[:120] if key=='Grid' else (rest if stage is None else [x for x in rest if x.stage==stage and lo<=x.metres<=hi])
                    row=summarise(stem,ver,key,window)
                    pooled[ver,key].extend(window)
                    stats.append(row)
                selected={r['peak_frame'] for r in stats if r['run']==stem and r['window']!='Grid'}
                peaks.extend(x._asdict() for x in rest if x.wall>11.11 or x.frame in selected)
    check(len(hw)==1,'changed hardware '+str(hw))
    api,gpu,cpu=hw.pop()
    result={}
    for key,title,*_ in WINDOWS:
        for ver in VE:
            row=summarise('All',ver,key,pooled[ver,key])
            stats.append(row)
            result[ver,key]=row
    def cmp(key,field,dec=3):
        return [round(result[v,key][field],dec) for v in VE]
    def pair(key,field):
        return ' → '.join(str(x) for x in cmp(key,field))
    def card(title,note,rows):
        return dict(title=title,note=note,columns=['项目','R14.39','R14.40'],rows=rows)
    cards=[card('雨夜八车','原生 1440p 极致档。桌面前台三轮中位数，每轮 772 帧。',[
        [label,*[round(med[v][k],places) for v in VE]] for label,k,places in [('应用循环 FPS','fps',2),('GPU 毫秒','gpu_ms',3),('P99 毫秒','p99_ms',3),('峰值毫秒','peak_ms',3)]])]
    focus={'Launch','MountainEntry','FinalEntry','FinalGate','Dive','Exit','Course'}
    for name,field in [('帧间隔 P99','p99'),('平均帧间隔','mean'),('最长帧间隔','peak'),('超过 11.11 毫秒','over11'),('超过 16 毫秒','over16')]:
        note='每版六场离屏回放。' + ('单位为帧，各区间有重叠。' if field.startswith('over') else '单位为毫秒，逐帧合并统计。')
        cards.append(card(name,note,[[title,*cmp(key,field)] for key,title,*_ in WINDOWS if key in focus]))
    city=result['New','Course']
    message=['# NEW R14.40 · 桌面雨夜与赛段切换对照','',
        f'{cpu}，{gpu}，{api}。旧版为 R14.39，新版为 R14.40。两组实验均为诊断版桌面测量，无法据此判定显示器呈现帧率、双眼延迟或头显帧率。','',
        '## 1440p 原生极致档雨夜八车','',
        '各版三轮。每轮读取第 460–830 和 880–1280 帧，避开截图。三次状态检查均须位于前台，实际分辨率为 2560 × 1440，关闭超分和垂直同步。帧率为 1000 除以平均帧间隔。GPU 仅取正数样本。各指标分别取三轮中位数。','',
        '| 指标 | R14.39 | R14.40 |','|---|---:|---:|']
    message.extend('| '+' | '.join(map(str,r))+' |' for r in cards[0]['rows'])
    message+=['',f'应用循环帧率变化 {(med["New"]["fps"]/med["Old"]["fps"]-1)*100:+.2f}%，GPU 均值中位数变化 {med["New"]["gpu_ms"]-med["Old"]["gpu_ms"]:+.4f} 毫秒。三轮结果不足以单独归因。','',
        '| 版本 | 轮次 | 有效 GPU 帧 | FPS | GPU 毫秒 | P99 毫秒 | 超 11.11 | 超 16 |',
        '|---|---:|---:|---:|---:|---:|---:|---:|']
    for r in trials:
        ver='R14.39' if r['version']=='Old' else 'R14.40'
        message.append(f'| {ver} | {r["run"]} | {r["gpu_n"]} | {r["fps"]:.2f} | {r["gpu_ms"]:.3f} | {r["p99_ms"]:.3f} | {r["over11"]} | {r["over16"]} |')
    message+=['','## 1600 × 900 均衡档离屏八车回放','',
        f'雨夜、干地和干地激烈各两场。按采样序号、赛段、里程与时速逐行计算指纹。同工况的两版两轮完全一致。每版统计 {city["frames"]:,} 帧，已单独列出每场前 120 帧的发车准备。共 {sum(r["logged"] for r in tracks)} 场已核对运行日志。','',
        '箭头从旧版指向新版。帧间隔单位为毫秒。把原始帧合并后按线性插值计算 P99。里程为当前赛段记录的整数米，两端都计入。长帧计数为严格大于阈值的帧数。区间有重叠，避免相加。','',
        '| 区间 | 单版样本 | 平均 | P99 | 峰值 | 超 11.11 | 超 16 |','|---|---:|---:|---:|---:|---:|---:|']
    for key,title,*_ in WINDOWS:
        n=result['New',key]['frames']
        message.append(f'| {title} | {n:,} | '+' | '.join(pair(key,f) for f in ('mean','p99','peak','over11','over16'))+' |')
    message+=['','## 重点区间的峰值位置','',
        '新版峰值的引擎帧号与子系统数据可在 Peaks180.csv 对照。绘制调用包含后视镜并位于 LateUpdate 内，不能直接相加。采样间隔包含上一帧提交的部分工作。单次峰值很容易受系统负载、运行次序与探针自身影响。','',
        '| 区间 | 场次 | 引擎帧 | 赛段号 | 里程 | 毫秒 | P99 下降的场次 |','|---|---|---:|---:|---:|---:|---:|']
    for key,title,*_ in WINDOWS:
        if key not in focus:continue
        row=result['New',key]
        group=[r for r in stats if r['window']==key and r['run']!='All']
        better=sum(y['p99']<x['p99'] for x,y in zip(group[::2],group[1::2]))
        message.append(f'| {title} | {row["peak_run"]} | {row["peak_frame"]} | {row["peak_stage"]} | {row["peak_m"]} | {row["peak"]:.3f} | {better}/6 |')
    message+=['','[前台三轮](Triple180.csv) · [逐场与合并数据](Sections180.csv) · [峰值与长帧](Peaks180.csv) · [同路线校验](Routes180.csv)','']
    folder=doc/'Reports'
    folder.mkdir(exist_ok=True,parents=True)
    for name,data in [('Triple',trials),('Sections',stats),('Routes',tracks),('Peaks',peaks)]:
        save(folder,name,data)
    (folder/'Performance180.md').write_bytes('\n'.join(message).encode('utf8'))
    (folder/'Tables180.json').write_bytes((json.dumps(cards,ensure_ascii=False,indent=2)+'\n').encode('utf8'))
    print('Verified 6 clocks and 12 races. Per-version route frames',city['frames'])
    print('\n'.join(line for line in message if any(line.startswith('| '+v) for v in ('应用循环','GPU 毫秒','P99 毫秒','城市起步','盘山入口','终章入口','终章 90','海底入水','全程'))))

if __name__=='__main__':
    ap=argparse.ArgumentParser(description=__doc__)
    ap.add_argument('qa',type=Path);ap.add_argument('doc',type=Path)
    args=ap.parse_args()
    build(args.qa.resolve(),args.doc.resolve())
