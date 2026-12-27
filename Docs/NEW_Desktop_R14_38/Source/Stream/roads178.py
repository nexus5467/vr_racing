"""R14.38 road/reef review from the frames178.py archives. No third-party packages.
Run once after both groups are archived. Output is independent of the nine legacy reports.
"""
import argparse,csv,gzip,io,math,re,statistics
from collections import namedtuple,defaultdict
from pathlib import Path
Fields='case frame stage metres wall draw rear scan fixed physics update late prevPresent prevTail pending loading gc'
Frame=namedtuple('Frame',Fields)
Segments=[
    ('Launch','发车后至 180 米',0,0,180),
    ('City','城市',0,0,99999),
    ('Mountain','盘山',1,0,99999),
    ('Stone','石林',2,0,99999),
    ('StoneBend','石林 1880–2010 米',2,1880,2010),
    ('OceanStart','海底 570–950 米',5,570,950),
    ('Contact','海底 592–800 米',5,592,800),
    ('Last','海底 4650–4766 米',5,4650,4766),
    ('Ocean','海底',5,0,99999),
    ('Course','全程',None,0,99999),
]
Modes={'Night':'城市雨夜','Dry':'干地','Wild':'干地激烈'}
def need(ok,msg):
    if not ok:raise ValueError(msg)
def flags(line):
    return dict(re.findall(r'(\w+)=([^\s]+)',line))
def read(base,stem,ext):
    p=base/(stem+ext)
    if p.exists():return p.read_text(encoding='utf-8-sig',errors='replace')
    if ext=='.log':return p.with_suffix('.txt').read_text(encoding='utf-8-sig',errors='replace')
    return gzip.decompress((base/(p.name+'.gz')).read_bytes()).decode('utf-8-sig')
def get(base,stem):
    lines=read(base,stem,'.log').splitlines()
    def event(key):
        candidates=[r for r in lines if r.startswith(key+' ')]
        need(len(candidates)==1,stem+' '+key+' missing or duplicate')
        return flags(candidates[0])
    result=event('R164 RESULT')
    need(result['finished']=='True' and result['valid']=='True' and result['stageMask']=='127',stem+' race')
    need(event('R165 DATA')['field']=='8',stem+' field')
    reef=event('R177 REEF')
    need(reef['handled']=='392' and reef['unresolved']=='0',stem+' reef checks')
    scans=[flags(r) for r in lines if r.startswith('R178 ROAD ')]
    need(len(scans)<=1,stem+' duplicate road stats')
    if scans:
        t=scans[0]
        need(t['baseline']==t['restored'] and t['external']=='0',stem+' ownership')
    loops={int(x['frame']):x for x in csv.DictReader(io.StringIO(read(base,stem,'_detail.csv')))}
    terms='UpdateTextureStreamingManager FixedUpdate PhysicsFixedUpdate ScriptRunBehaviourUpdate ScriptRunBehaviourLateUpdate'.split()
    a=[];last=None
    for i,r in enumerate(csv.DictReader(io.StringIO(read(base,stem,'.csv')))):
        f=int(r['frame'])
        need(int(r['tick'])==i and f in loops and (last is None or f==int(last['frame'])+1),stem+' frame '+str(f))
        if i>=120:
            t=loops[f]
            a.append(Frame(stem,f,int(r['stage']),int(r['metres']),float(r['wall_ms']),float(r['draw_ms']),float(r['rear_ms']),
                *(float(t[k]) for k in terms),float(loops[f-1]['PresentAfterDraw']),float(last['tail_ms']),
                int(r['stream_pending']),int(r['stream_loading']),int(r['gc0'])-int(last['gc0'])))
            need(math.isfinite(a[-1].wall) and a[-1].wall>0,stem+' invalid interval')
        last=r
    need(len(a)+120==int(event('ROUND BENCH')['ticks']) and len(a)>12000,stem+' incomplete')
    return a,scans[0] if scans else {}
def summary(data):
    peak=max(data,key=lambda r:r.wall)
    wall=[r.wall for r in data]
    d=dict(frames=len(data))
    for key in ('wall','draw','scan','fixed','physics','update','late','prevPresent'):
        values=[getattr(x,key) for x in data]
        d[key+'_mean']=round(statistics.fmean(values),6)
        d[key+'_p99']=round(statistics.quantiles(values,n=100,method='inclusive')[98],6)
    d.update(peak=peak.wall,peak_case=peak.case,peak_stage=peak.stage,peak_m=peak.metres,peak_frame=peak.frame,
             over11=sum(t>11.11 for t in wall),over16=sum(t>16 for t in wall),
             pending=sum(r.pending>0 for r in data),loading=sum(r.loading>0 for r in data),
             garbage=sum(r.gc>0 for r in data))
    return d
def output(folder,name,rows):
    with (folder/name).open('w',newline='',encoding='utf8') as file:
        w=csv.DictWriter(file,fieldnames=list(rows[0]),lineterminator='\n')
        w.writeheader();w.writerows(rows)
def main():
    parser=argparse.ArgumentParser(description=__doc__)
    src=parser.add_mutually_exclusive_group(required=True)
    src.add_argument('--qa',type=Path,help='QA archive containing Raw178 and Repeats')
    src.add_argument('--inputs',type=Path,help='directory with the twelve original Perf178 runs')
    parser.add_argument('--out',type=Path,required=True)
    args=parser.parse_args()
    collected=defaultdict(list)
    report=[];outliers=[];configs=[]
    for label,old,new,where in [('首轮','Old','New','Raw178'),('反序','OldRetry','Retry','Repeats')]:
        for mode in Modes:
            for ver,br in [('R14.37',old),('R14.38',new)]:
                stem='Perf178'+br+mode
                rows,stats=get(args.inputs if args.inputs else args.qa/where,stem)
                if ver=='R14.38':
                    keys='first last baseline target runs city mountain forest peakPopulation peakPending stops external restored'.split()
                    configs.append(dict(case=stem,**{name:stats.get(name,'') for name in keys}))
                selected=defaultdict(list)
                for key,name,stage,lo,hi in Segments:
                    section=[x for x in rows if (stage is None or x.stage==stage) and lo<=x.metres<=hi]
                    need(len(section)>=30,stem+' '+key+' too few samples')
                    collected[ver,key].extend(section)
                    report.append(dict(case=stem,version=ver,order=label,mode=mode,window=key,**summary(section)))
                    for rank,x in enumerate(sorted(section,key=lambda r:-r.wall)):
                        if rank>=3 and x.wall<=11.11:break
                        selected[x.frame].append(key)
                for x in rows:
                    if x.frame in selected:outliers.append(dict(windows='|'.join(selected[x.frame]),**x._asdict()))
    findings=['# R14.38 城市发车、石林与海底逐帧复核','',
        '共十二次八车离屏重放，每版分别合并首轮和反序三种工况的原始帧。下表单位为毫秒，箭头左侧为同轮重建的 R14.37，右侧为 R14.38。每场前 120 个样本另计，发车窗口从第 121 个样本开始。各区间按阶段内的里程划分，可互相重叠。','',
        '| 区间 | 帧数 | 均值 | P99 | 峰值 | 超 11.11 | 超 16 | 扫描均值 | 物理 P99 |',
        '|---|---|---|---|---|---|---|---|---|']
    paired={}
    for key,name,*_ in Segments:
        a,b=[summary(collected[v,key]) for v in ('R14.37','R14.38')]
        for ver,d in [('R14.37',a),('R14.38',b)]:
            report.append(dict(case='All',version=ver,order='Both',mode='All',window=key,**d))
        cols=[]
        for k in ('frames','wall_mean','wall_p99','peak','over11','over16','scan_mean','physics_p99'):
            cols.append(f'{a[k]} → {b[k]}' if k in ('frames','over11','over16') else f'{a[k]:.3f} → {b[k]:.3f}')
        findings.append('| '+name+' | '+' | '.join(cols)+' |')
        paired[key]=a,b
    findings+=['','## 逐场变化','',
        '下列次数以同工况、同运行顺序逐对比较，数值为新版耗时下降的场次。相同或上升的场次未计入。极端值应结合单帧详情复查。','',
        '| 区间 | 均值下降 | P99 下降 | 峰值下降 | 扫描均值下降 | 物理 P99 下降 |',
        '|---|---|---|---|---|---|']
    for key,name,*_ in Segments:
        lines=[d for d in report if d['window']==key and d['case']!='All']
        scores=[sum(lines[j+1][k]<lines[j][k] for j in range(0,len(lines),2)) for k in ('wall_mean','wall_p99','peak','scan_mean','physics_p99')]
        findings.append('| '+name+' | '+' | '.join(f'{s}/6' for s in scores)+' |')
    findings+=['','## 新版桌面纹理扫描','',
        '压缩样本内的 R178 ROAD 记录来自停用或退出时的汇总。目标值为最近一次启用时每帧扫描的渲染器数量。城市、盘山、石林列为启用帧计数，包含全程统计另计的发车准备。未记录新策略启用的场次以破折号表示。','',
        '| 场次 | 原值 | 目标 | 城市 | 盘山 | 石林 | 中断 | 恢复值 |','|---|---|---|---|---|---|---|---|']
    for c in configs:
        findings.append('| '+' | '.join(c[k] or '—' for k in ('case','baseline','target','city','mountain','forest','stops','restored'))+' |')
    findings+=['','## 长帧定位','',
        '全程超过 11.11 毫秒的样本如下。固定步包含物理模拟，后视镜绘制包含在相机调用中，前一帧的 PresentAfterDraw 影响本次相邻时间戳差值。表内各列不能直接相加。','',
        '| 场次 | 阶段 | 米 | 引擎帧 | 总间隔 | 绘制 | 固定步 | 物理 | 前帧提交 | 扫描 |',
        '|---|---|---|---|---|---|---|---|---|---|']
    for row in sorted(outliers,key=lambda x:-x['wall']):
        if row['wall']<=11.11:break
        findings.append('| '+' | '.join([str(row[k]) for k in ('case','stage','metres','frame')]+[f'{row[k]:.3f}' for k in ('wall','draw','fixed','physics','prevPresent','scan')])+' |')
    findings+=['','[逐场与合并数据](Road178.csv) · [峰值明细](Peaks178.csv) · [扫描记录](RoadBudget178.csv)','',
        'P99 使用含端点的线性插值。合并结果按帧加权，单次峰值无法归因于具体物件或驱动。测量包含脚本和系统调度等待，无法代替显示器实显或实体头显测试。各项优化同时启用，不能单独分摊耗时变化。','']
    args.out.mkdir(parents=True,exist_ok=True)
    output(args.out,'Road178.csv',report)
    output(args.out,'Peaks178.csv',outliers)
    output(args.out,'RoadBudget178.csv',configs)
    (args.out/'Road178.md').write_bytes('\n'.join(findings).encode('utf8'))
    for key,(a,b) in paired.items():print(key,a['frames'],b['frames'],'mean',a['wall_mean'],b['wall_mean'],'P99',a['wall_p99'],b['wall_p99'])
if __name__=='__main__':main()
