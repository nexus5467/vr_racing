"""Generate repeatable, matched R14.38/R14.39 offscreen CPU-wall replay reports.
Run in the directory containing Perf179{Old,New}{Night,Dry,Wild} .log/.csv/_detail.csv.
Use --archive Raw179 to export the minimum inputs for an offline rerun. No packages.
"""
import os, argparse, csv, gzip, io, math, re, statistics
from pathlib import Path

CASES={'Night':'城市雨夜','Dry':'干地','Wild':'干地激烈'}
WINDOWS={
    'Bridge':('大桥',4,0,99999),
    'BridgeEntry':('桥头 0–200 m',4,0,200),
    'Plan':('下潜准备 280–569 m',5,280,569),
    'Dive':('入水 570–950 m',5,570,950),
    'Core':('入水核心 706–834 m',5,706,834),
    'Approach':('入水后 836–1200 m',5,836,1200),
    'Deep':('海底 1202 m 后',5,1202,99999),
    'Settled':('稳定水下 1202–4450 m',5,1202,4450),
    'Exit':('海底出口 4452 m 后',5,4452,99999),
    'Ocean':('海底全段',5,0,99999),
    'Course':('全程',None,0,99999),
    'Grid':('发车准备',None,0,99999),
}
ATTR=re.compile(r'(\w+)=([^\s]+)')
def flags(s):
    return dict(ATTR.findall(s))
def ensure(ok,message):
    if not ok:raise ValueError(message)
def one(lines,prefix):
    hits=[s for s in lines if s.startswith(prefix)]
    ensure(len(hits)==1,'missing or duplicate log line '+prefix)
    return hits[0]
def read_text(folder,name):
    path=folder/name
    if path.is_file():raw=path.read_bytes()
    elif name.endswith('.log'):raw=path.with_suffix('.txt').read_bytes()
    else:raw=gzip.decompress((folder/(name+'.gz')).read_bytes())
    return raw.decode('utf-8-sig',errors='replace')
def export(folder,name,data):
    if folder is None:return
    folder.mkdir(parents=True,exist_ok=True)
    if name.endswith('.log'):
        keep=('R160 BENCH name=','R161 EVENT ','R164 RESULT ','R165 DATA ','R166 CUT ','R166 HIT ','R167 ROAD ','R172 ACTIVE ','R173 ACTIVE ','R174 ACTIVE ','R175 ACTIVE ','R176 ACTIVE ','R177 ACTIVE ','R178 ACTIVE ','R179 ACTIVE ','R176 STREAM ','R177 REEF ','R178 ROAD ','R163 PILOTS ','ROUND BENCH ')
        selected=[s for s in data.splitlines() if s.startswith(keep) or 'Exception:' in s or 'Shader error' in s]
        (folder/(name[:-4]+'.txt')).write_bytes(('\n'.join(selected)+'\n').encode())
    else:(folder/(name+'.gz')).write_bytes(gzip.compress(data.encode(),compresslevel=5,mtime=0))
def csv_file(name,records):
    with Path(name).open('w',encoding='utf8',newline='') as out:
        writer=csv.DictWriter(out,fieldnames=list(records[0]),lineterminator='\n')
        writer.writeheader();writer.writerows(records)
def text_table(header,lines):
    return ['| '+' | '.join(header)+' |','|'+'---|'*len(header)]+['| '+' | '.join(map(str,row))+' |' for row in lines]+['']
def windows(data,key):
    if key=='Grid':return data[:120]
    if key=='Course':return data[120:]
    _,stage,lo,hi=WINDOWS[key]
    return [r for r in data[120:] if r['s']==stage and lo<=r['m']<=hi]
def collect(folder,stem,case,version,archive=None):
    log=read_text(folder,stem+'.log')
    lines=log.splitlines()
    ensure('Exception:' not in log and 'Shader error' not in log,stem+' runtime error')
    bench=one(lines,'R160 BENCH name=')
    spec=flags(bench)
    platform=re.search(r'backend=(.*?) gpu=(.*?) cpu=(.*?) vram=',bench)
    ensure(platform and spec['name']==stem and spec['tier']=='1' and spec['dimensions']=='1600x900' and spec['camera']=='True' and spec['xr']=='False' and spec['vsync']=='0',bench)
    result=flags(one(lines,'R164 RESULT '))
    race=flags(one(lines,'R165 DATA '))
    done=flags(one(lines,'ROUND BENCH '))
    ensure(done['done']=='True' and done['stage']=='6' and result['stageMask']=='127' and result['finished']=='True' and result['valid']=='True' and race['field']=='8' and race['active']=='7',stem+' incomplete eight car run')
    camera=[flags(s) for s in lines if s.startswith(('R172 ACTIVE ','R173 ACTIVE ','R174 ACTIVE ','R175 ACTIVE ','R176 ACTIVE ','R177 ACTIVE ','R178 ACTIVE ','R179 ACTIVE ')) and ' size=' in s and ' mode=' in s]
    ensure(camera and all(c['mode']=='0' and c['size']=='1600x900' and c['msaa']=='2' for c in camera),stem+' missing native 2xMSAA evidence')
    events={}
    for line in lines:
        if not line.startswith('R161 EVENT '):continue
        key=line.split()[2]
        if not key.startswith(('ocean.','bridge.')):continue
        a=flags(line)
        ensure(key not in events,stem+' duplicate '+key)
        events[key]=dict(case=stem,version=version,event=key,frame=int(a['f']),elapsed_real_s=a['real'],ms=a['ms'],count=int(a['count']))
    def n(k):return events[k]['count']
    def f(k):return events[k]['frame']
    ensure(n('ocean.plan')==n('ocean.children')>0 and n('ocean.exitIndex')>=n('ocean.cut')>0,stem+' incomplete object list')
    ensure(f('bridge.prepared')<f('bridge.swap')<f('ocean.plan')<f('ocean.cut') and n('ocean.primed')>0 and n('bridge.primed')>0,stem+' unprimed')
    if version in ('R14.38','R14.39'):
        ensure(n('ocean.planSlices')>1 and n('ocean.keepSky')==1 and n('bridge.core')>0,stem+' expected new stream events')
        ensure(n('ocean.waveStart')==n('ocean.plan') and f('ocean.plan')<f('ocean.waveStart')<=f('ocean.waterline')<=f('ocean.keepSky')<=f('ocean.cut'),stem+' inconsistent entry')
        ensure(n('ocean.escortOwned')==1 and n('ocean.plan')==392,stem+' escort or queue ownership changed')
    if version in ('R14.38','R14.39'):
        ensure(f('ocean.lampIndex')<f('ocean.waveStart') and f('ocean.sharedKey')==f('ocean.waterline') and f('ocean.fullDepth')>f('ocean.cut'),stem+' expected key transition and lamp index')
        ensure(0<=n('ocean.early')<=9 and n('ocean.rootPeakUs')>=0,stem+' parent timing')
    plain=read_text(folder,stem+'.csv')
    data=[]
    for i,row in enumerate(csv.DictReader(io.StringIO(plain))):
        frame=int(row['frame']);wall=float(row['wall_ms'])
        ensure(int(row['tick'])==i and math.isfinite(wall) and wall>0 and (not data or frame>data[-1]['f']),stem+' bad tick '+str(i))
        draw=float(row['draw_ms']);pending=int(row['stream_pending']);loading=int(row['stream_loading'])
        ensure(math.isfinite(draw) and draw>=0 and pending>=0 and loading>=0,stem+' invalid draw/streaming data')
        rear=float(row['rear_ms']);tail=float(row['tail_ms'])
        ensure(math.isfinite(rear) and rear>=0 and math.isfinite(tail) and tail>=0,stem+' invalid rear or tail')
        tex=int(row.get('texture_bytes',0)) if i%30==0 else 0
        data.append(dict(f=frame,i=i,tex=tex,rear=rear,tail=tail,s=int(row['stage']),m=int(row['metres']),v=wall,draw=draw,pending=pending,loading=loading,gc=int(row['gc0']),mirror=int(row['mirror_frames'])))
    ensure(len(data)==int(done['ticks']) and len(data)>12000,stem+' incomplete sample file')
    summaries=[];picked={};marks=[];mirrors=[]
    cuts={int(flags(line)['n']) for line in lines if line.startswith('R166 CUT n=')}
    for r in data:
        if r['i'] in cuts or r['i']-1 in cuts:picked.setdefault(r['f'],[]).append('Contact')
        if r['i']>120 and r['tail']>3:
            picked.setdefault(r['f'],[]).append('ProbeTail')
    for window in ('Bridge','Dive','Core','Approach','Deep','Ocean','Course'):
        group=windows(data,window)
        subset=[r for r in group if r['rear']>0]
        other=[r for r in group if r['rear']==0]
        ensure(len(subset)>0 and len(other)>0,stem+' no rear contrast '+window)
        samples=[r['rear'] for r in subset]
        avg=lambda items,key:round(statistics.mean(r[key] for r in items),5)
        worst=max(subset,key=lambda r:r['rear'])
        n=len(samples)
        q=statistics.quantiles(samples,n=100,method='inclusive') if n>1 else None
        differences=sum((r['rear']>0)!=(r['mirror']>data[r['i']-1]['mirror']) for r in group if r['i'])
        mirrors.append(dict(case=stem,version=version,scenario=case,window=window,section=WINDOWS[window][0],
              frames=len(group),refresh=n,disagreement=differences,rear_mean=avg(subset,'rear'),
              rear_median=round(statistics.median(samples),5),rear_p95=round(q[94],5) if q else '',
              rear_p99=round(q[98],5) if q else '',rear_max=worst['rear'],peak_frame=worst['f'],peak_m=worst['m'],
              amortized=avg(group,'rear'),draw_on=avg(subset,'draw'),draw_off=avg(other,'draw'),
              wall_on=avg(subset,'v'),wall_off=avg(other,'v'),tail_peak=max(r['tail'] for r in group)))
    # Retain direct samples at transition distances and their neighbouring peaks.
    for stage,mark in [(4,12),(4,136),(5,704),(5,706),(5,722),(5,746),(5,834),(5,924),(5,936),(5,968),(5,988),(5,1116)]:
        nearby=[r for r in data if r['s']==stage and abs(r['m']-mark)<=8]
        ensure(bool(nearby),stem+' missing transition '+str(mark))
        x=min(nearby,key=lambda r:(abs(r['m']-mark),r['f']))
        top=max(nearby,key=lambda r:r['v'])
        prev=data[x['i']-1]
        marks.append(dict(case=stem,version=version,scenario=case,stage=stage,target_m=mark,metres=x['m'],frame=x['f'],
            wall_ms=x['v'],draw_ms=x['draw'],rear_ms=x['rear'],tail_ms=x['tail'],prev_tail_ms=prev['tail'],stream_pending=x['pending'],stream_loading=x['loading'],
            mirror_delta=x['mirror']-prev['mirror'],gc0_delta=x['gc']-prev['gc'],
            local_peak_m=top['m'],local_peak_wall=top['v'],local_peak_draw=top['draw'],local_peak_pending=top['pending'],local_peak_loading=top['loading']))

    for key in WINDOWS:
        section=windows(data,key)
        ensure(len(section)>=20,stem+' missing '+key)
        times=[r['v'] for r in section]
        draw=[r['draw'] for r in section]
        pct=statistics.quantiles(times,n=100,method='inclusive')
        slow=sorted(section,key=lambda r:-r['v'])
        top=slow[0]
        summaries.append(dict(case=stem,version=version,scenario=case,window=key,section=WINDOWS[key][0],cars=8,frames=len(times),
            mean=round(statistics.fmean(times),5),median=round(statistics.median(times),5),p95=round(pct[94],5),p99=round(pct[98],5),peak=top['v'],
            peak_stage=top['s'],peak_metres=top['m'],peak_frame=top['f'],peak_draw=top['draw'],peak_pending=top['pending'],peak_loading=top['loading'],
            draw_mean=round(statistics.fmean(draw),5),draw_p99=round(statistics.quantiles(draw,n=100,method='inclusive')[98],5),
            pending_frames=sum(r['pending']>0 for r in section),loading_frames=sum(r['loading']>0 for r in section),
            over11=sum(v>11.11 for v in times),over16=sum(v>16 for v in times)))
        for rank,r in enumerate(slow,1):
            if rank>3 and r['v']<=11.11:break
            picked.setdefault(r['f'],[]).append(key)
    detail=read_text(folder,stem+'_detail.csv')
    loops={int(l['frame']):l for l in csv.DictReader(io.StringIO(detail))}
    ensure(all(r['f'] in loops for r in data),stem+' missing phase data')
    lines177=[flags(s) for s in lines if s.startswith('R176 STREAM ')]
    ensure(len(lines177)<=1,stem+' duplicate texture summary')
    config=lines177[0] if lines177 else {}
    ranges=[]
    runs=int(config.get('runs',1 if int(config.get('first',0))>0 else 0))
    ensure(0<=runs<=3,stem+' invalid scan interval count')
    for j in range(runs):
        lo=int(config[('first','beginB','beginC')[j]])
        hi=int(config[('endA','endB','last')[j]] if j<runs-1 else config['last'])
        ensure(0<lo<hi and (not ranges or lo>=ranges[-1][1]+48*j+15),stem+' inconsistent scan intervals')
        ranges.append((lo,hi))
    reef=[flags(line) for line in lines if line.startswith('R177 REEF ')]
    ensure(len(reef)<=1,stem+' duplicate reef stats')
    stats177=reef[0] if reef else {}
    if version=='R14.39':
        roads=[flags(line) for line in lines if line.startswith('R178 ROAD ')]
        ensure(len(roads)<=1,stem+' duplicate road stats')
        if roads:
            road=roads[0]
            ensure(road['external']=='0' and road['baseline']==road['restored'],stem+' road scan restoration')
            ensure(int(road['target'])<int(road['baseline']) and int(road['first'])<int(road['last']),stem+' road scan range')
        else:print(stem,'no R178 ROAD activation recorded')
    submits=[]
    textures=[]
    for r in data:
        d=loops[r['f']]
        # The sample timestamp precedes the end of LateUpdate. PresentAfterDraw
        # occurs after this point and belongs to the next measured wall interval.
        prev=data[r['i']-1] if r['i'] else None
        prevDetail=loops[prev['f']] if prev else {}
        r['prevTail']=prev['tail'] if prev else 0
        r['submit']=float(prevDetail.get('PresentAfterDraw',0))
        r['currSubmit']=float(d['PresentAfterDraw'])
        r['lateRest']=float(d['ScriptRunBehaviourLateUpdate'])-r['draw']-r['tail']
        r['rest']=r['v']-r['submit']-r['prevTail']
        r['skin']=float(d['UpdateAllSkinnedMeshes'])
        r['update']=float(d['ScriptRunBehaviourUpdate'])
        r['scan']=float(d['UpdateTextureStreamingManager'])
        ensure(math.isfinite(r['scan']) and r['scan']>=0,stem+' invalid texture scan sample')
    for w in ('Bridge','Dive','Core','Approach','Deep','Settled','Exit','Ocean','Course'):
        g=windows(data,w)
        avg=lambda k:round(statistics.fmean(r[k] for r in g),6)
        p99=lambda k:round(statistics.quantiles([r[k] for r in g],n=100,method='inclusive')[98],6)
        submits.append(dict(case=stem,version=version,scenario=case,window=w,section=WINDOWS[w][0],frames=len(g),
            wall_mean=avg('v'),wall_p99=p99('v'),draw_mean=avg('draw'),draw_p99=p99('draw'),update_mean=avg('update'),
            late_rest_mean=avg('lateRest'),skin_mean=avg('skin'),prev_present_mean=avg('submit'),
            prev_present_p99=p99('submit'),prev_present_max=max(r['submit'] for r in g),prev_present_over_half=sum(r['submit']>.5 for r in g),
            prev_tail_mean=avg('prevTail'),prev_tail_peak=max(r['prevTail'] for r in g),residual_mean=avg('rest'),residual_p99=p99('rest')))
        for k in ('handled','enabled','deferred','reached','checks','seeks','hidden','unresolved'):
            submits[-1][k]=stats177.get(k,'')
        for r in g:
            if r['submit']>3 and 'Submit' not in picked.get(r['f'],[]):picked.setdefault(r['f'],[]).append('Submit')
        times=[j['scan'] for j in g]
        pts=statistics.quantiles(times,n=100,method='inclusive')
        tex=[j['tex'] for j in g if j['tex']>0]
        top=max(g,key=lambda j:j['scan'])
        slow=max(g,key=lambda j:j['v'])
        q=sum(1 for j in g if any(lo<=j['f']<hi for lo,hi in ranges))
        row=dict(case=stem,version=version,scenario=case,window=w,section=WINDOWS[w][0],frames=len(g),
            scan_mean=round(statistics.mean(times),6),scan_p50=round(statistics.median(times),6),
            scan_p95=round(pts[94],6),scan_p99=round(pts[98],6),scan_max=top['scan'],scan_max_frame=top['f'],
            scan_max_metres=top['m'],wall_at_scan_max=top['v'],wall_max=slow['v'],scan_at_wall_max=slow['scan'],
            scan_over1=sum(t>1 for t in times),load_frames=sum(x['loading']>0 for x in g),
            pending_peak=max(x['pending'] for x in g),loading_peak=max(x['loading'] for x in g),
            texture_samples=len(tex),texture_min_bytes=min(tex) if tex else '',texture_mean_bytes=round(statistics.mean(tex)) if tex else '',
            texture_max_bytes=max(tex) if tex else '',budget_frames=q,
            span_count=runs,budget_share=round(q/len(g),6),spans='|'.join(f'{lo}-{hi}' for lo,hi in ranges))
        for key in ('baseline','target','population','first','last','restored','reason','peakPopulation','peakPending','queueStops','sizeStops'):row[key]=config.get(key,'')
        textures.append(row)
        for j in sorted(g,key=lambda x:-x['scan'])[:3]:picked.setdefault(j['f'],[]).append('Stream'+w)
        for j in g:
            if j['scan']>1 and 'StreamOver1' not in picked.get(j['f'],[]):picked.setdefault(j['f'],[]).append('StreamOver1')
    outliers=[]
    for r in data:
        if r['f'] not in picked:continue
        fid=r['f'];d=loops[fid]
        name=max((k for k in d if k!='frame'),key=lambda k:float(d[k]))
        prev=data[max(0,r['i']-1)]
        near=min(events.values(),key=lambda q:abs(fid-q['frame']))
        delta=fid-near['frame']
        outliers.append(dict(case=stem,version=version,windows='|'.join(picked[fid]),stage=r['s'],metres=r['m'],frame=fid,wall_ms=r['v'],cut_now=int(r['i'] in cuts),cut_prev=int(r['i']-1 in cuts),
            draw_ms=r['draw'],rear_ms=r['rear'],tail_ms=r['tail'],prev_tail_ms=prev['tail'],stream_pending=r['pending'],stream_loading=r['loading'],
            prev_present_ms=r['submit'],current_present_ms=r['currSubmit'],residual_ms=round(r['rest'],6),scan_ms=r['scan'],largest_phase=name,phase_ms=d[name],late_ms=d['ScriptRunBehaviourLateUpdate'],loading_ms=d['UpdatePreloading'],
            rendering_ms=d['FinishFrameRendering'],present_wait_ms=d['WaitForLastPresentationAndUpdateTime'],
            gc0_delta=r['gc']-prev['gc'],mirror_delta=r['mirror']-prev['mirror'],
            nearest_event_within_30=near['event'] if abs(delta)<=30 else '',offset_frames=delta if abs(delta)<=30 else ''))
    for suffix,src in [('.log',log),('.csv',plain),('_detail.csv',detail)]:export(archive,stem+suffix,src)
    return platform.groups(),summaries,list(events.values()),outliers,marks,mirrors,textures,submits

def render(platform,records,events,outliers,marks,mirrors,textures,submits,cases,baseline):
    backend,gpu,cpu=platform
    title='R14.38 同轮重建基线' if baseline else 'NEW R14.39 · 大桥与海底入水前后对照'
    md=['# '+title,'',f'{cpu}，{gpu}，{backend}。812 驾驶位，八车，1600 × 900，均衡档，原生 2× MSAA，垂直同步关闭。每组单独启动，固定 0.05 秒模拟步长，单次完整离屏重放。','',
        '下表单位为毫秒，数值越小越好。wall_ms 是相邻采样间的实时时间，包含相机绘制、CPU 提交、驱动等待和系统调度。它不代表显示屏刷新率、独立 GPU 耗时或头显帧率。城市雨夜指开局天气，后续路段仍遵循游戏自己的天气过渡。','',
        '全程排除开头 120 个发车准备样本，另行统计。大桥对应阶段 4，海底对应阶段 5。桥头、准备、入水和核心区间均按各阶段的赛道里程取闭区间。各窗口有重叠，不能相加。P95 与 P99 使用线性插值，核心区间只有约 66 帧，极端值应结合完整入水区间解读。','']
    rows={(r['scenario'],r['version'],r['window']):r for r in records}
    versions=['R14.38'] if baseline else ['R14.38','R14.39']
    fmt=lambda v:f'{v:.3f}'
    changes=[]
    if not baseline:
        md+=['## 同工况对照','','同轮重建的 R14.38 在前，R14.39 在后。变化率用新版减旧版后除以旧版，负值表示耗时下降。单轮数据允许观察局部变化，无法证明所有机器都能稳定复现。','']
        for key in WINDOWS:
            for case in cases:
                old,new=[rows[case,version,key] for version in versions]
                row=dict(scenario=case,window=key,old_n=old['frames'],new_n=new['frames'])
                for metric in ('mean','p95','p99','peak'):
                    row['old_'+metric]=old[metric];row['new_'+metric]=new[metric]
                    row['delta_pct_'+metric]=round((new[metric]/old[metric]-1)*100,3)
                changes.append(row)
        def arrow(r,k):return fmt(r['old_'+k])+' → '+fmt(r['new_'+k])
        md+=text_table(['区间','工况','均值','P95','P99','P99 变化','最慢帧'],
            [[WINDOWS[r['window']][0],CASES[r['scenario']],arrow(r,'mean'),arrow(r,'p95'),arrow(r,'p99'),f"{r['delta_pct_p99']:+.1f}%",arrow(r,'peak')] for r in changes if r['window'] in ('Bridge','Dive','Core','Course')])
        csv_file('Changes179.csv',changes)
    md+=['## 入水队列和提交等待','','本次两版重放都将车辆分级、刹车盘、接触、赛段等特定探针消息缓存在内存，完赛后输出。原先的场景事件计时仍可能含同步日志造成的等待。','']
    if not baseline:
        md+=text_table(['用例','处理项','直接唤醒','交给距离表','后续进入范围','快速检查','未能唤醒'],
           [[r['case']]+[r[k] or '—' for k in ('handled','enabled','deferred','reached','seeks','unresolved')] for r in submits if r['window']=='Ocean' and r['version']=='R14.39'])
        md+=['交给距离表的是已登记、已休眠且在原激活半径之外再远 64 米的物件。仅在达到原有范围时才按距离表启用。分岔路线和未进入的远区会使后续进入范围的数量小于交接数量。处理项还包括距离表已经启用的对象。未能唤醒表示实际尝试启用后本地状态仍为关闭的次数，无法代表视野内每个对象的可见性。','']
    md+=text_table(['区间','用例','帧均值','前帧提交','前帧尾段','两项以外','相机调用','Update 脚本'],
       [[r['section'],r['case']]+[fmt(r[k]) for k in ('wall_mean','prev_present_mean','prev_tail_mean','residual_mean','draw_mean','update_mean')] for key in ('Dive','Settled','Exit','Ocean') for r in submits if r['window']==key])
    md+=['[提交与尾段计时](Submit179.csv) 按相邻主时间戳关联前一帧的 PresentAfterDraw 和探针尾段。两项以外保留原始帧间隔减去这两段时间后的差值，仅用于定位。相机及 Update 调用包含在其它区间中，不能叠加为总耗时。提交等待不能单独归因于 GPU。','']
    md+=['## 纹理流送与下潜后段','','本表 budget_frames、spans 等参数仅计海底的 R176 STREAM，路面 R178 ROAD 在各场日志中另计。下表统计引擎中 UpdateTextureStreamingManager 的主线程阶段耗时。该阶段包括可能的等待，包含在 EarlyUpdate 内，不能与外层耗时相加。峰值里程对应流送阶段的最慢帧。纹理在载帧只表示采样时刻存在待处理资源，不等于独立贴图或 I/O 请求的数量。','']
    md+=text_table(['区间','用例','平均','P95','P99','最大','峰值米数','在载帧','区间帧数','纹理峰值 MiB'],
        [[r['section'],r['case'],fmt(r['scan_mean']),fmt(r['scan_p95']),fmt(r['scan_p99']),fmt(r['scan_max']),r['scan_max_metres'],r['load_frames'],r['frames'],
         f"{r['texture_max_bytes']/1048576:.1f}" if r['texture_max_bytes'] else '—'] for key in ('Settled','Exit','Ocean') for r in textures if r['window']==key])
    md+=['[纹理明细](Streaming179.csv) 中 texture_bytes 每 30 帧读取一次 Unity 的 Texture.currentTextureMemory，统计时只使用实际读取的采样点。它是引擎纹理内存总量，无法代替独立显存、峰值物理驻留或整机显卡占用。没有此列的日志记为缺测。','']
    if not baseline:
        md+=text_table(['用例','每帧原扫描数','调整后','启用时渲染器数','启用帧','恢复帧','恢复值','退出码'],
          [[r['case']]+[r[key] or '—' for key in ('baseline','target','population','first','last','restored','reason')] for r in textures if r['window']=='Ocean' and r['version']=='R14.39'])
        md+=text_table(['用例','有效窗口数','海底覆盖帧','稳定段覆盖帧','渲染器峰值','队列峰值','积压回退','规模回退'],
          [[r['case'],r['span_count'],r['budget_frames'],next(x['budget_frames'] for x in textures if x['case']==r['case'] and x['window']=='Settled')]+[r[k] or '—' for k in ('peakPopulation','peakPending','queueStops','sizeStops')] for r in textures if r['window']=='Ocean' and r['version']=='R14.39'])
        md+=['扫描窗口以设置写入帧为起点、恢复帧为开区间终点，中间恢复原值的冷却时间不计入覆盖。设置写入发生在 LateUpdate，实际 EarlyUpdate 管理器最早下一帧使用新值。峰值来自每八帧检查时的观测。多窗口运行的目标批次与启用时渲染器数记最后一次启用值。','']
        md+=['退出码 1 表示离开指定里程窗口，2 表示场景或行程中断，3 表示平台或帧间隔保护，4 表示外部设置接管，5 表示队列积压或渲染器增加，6 表示原扫描数无需变动。缺少汇总的场次记为破折号。','']
    md+=['## 海底实时后视镜','','rear_ms 计时涵盖后视镜灯光方向更新、URP 单相机调用和期间发生的等待。它嵌套在 draw_ms 内，两者不能相加。镜头位置及裁剪距离准备计入 draw_ms。计数以本帧 rear_ms 大于零为准，同时对照游戏的镜面刷新累计数。相机调用统计不能代替独立 GPU 计时。','',
       '下表每个区间同时列出实际刷新次数和区间总帧数。均值、P95 与峰值只看发生刷新的帧。摊到每帧的均值包含没有刷新的帧。短区间镜面样本较少，刷新位置取决于实时调度，峰值仅供复查。','']
    md+=text_table(['区间','用例','刷新 / 总帧','均值','P95','峰值','峰值米数','摊到每帧'],
        [[m['section'],m['case'],str(m['refresh'])+' / '+str(m['frames']),fmt(m['rear_mean']),fmt(m['rear_p95']) if m['rear_p95']!='' else '—',fmt(m['rear_max']),m['peak_m'],fmt(m['amortized'])] for key in ('Approach','Deep','Ocean') for m in mirrors if m['window']==key])
    md+=['[镜面明细](Mirrors179.csv) 的 disagreement 记录计时与镜面刷新计数不一致的帧数。tail_ms 从主时间戳取值到准备写下样本之间计时，包含探针现场记录和帧计时查询。上一帧该段耗时落入本帧 wall_ms。Slow179.csv 与 Marks179.csv 并列记录本帧与上一帧的该计时。','']
    md+=['## 过渡位置与相机绘制','','下表按赛道里程选择最接近的同位置样本。每个位置给出帧间隔和其中的相机调用时间，单位为毫秒。取点有偏差时以 Marks179.csv 中记录的实际米数为准，表内另列目标前后各 8 米内的最慢帧，便于检查峰值是否移位。','',
         'draw_ms 来自 DrawFrame 调用前后的主线程计时，包含相机绘制、提交和可能的等待，不能解读为独立 GPU 耗时。两列纹理计数是在采样时的全局待加载与加载中数量，零值不能排除两次采样之间的纹理或网格工作。','']
    md+=text_table(['用例','目标米数','实测米数','帧间隔','相机调用','待加载','加载中','邻域峰值','峰值位置'],
        [[r['case'],r['target_m'],r['metres'],fmt(r['wall_ms']),fmt(r['draw_ms']),r['stream_pending'],r['stream_loading'],fmt(r['local_peak_wall']),r['local_peak_m']] for r in marks if r['stage']==5])
    md+=['## 运行日志中的预热与交接','','主桥数量是主桥和海平面额外扫描的 MeshRenderer 数。预热两列是登记的材质变体数，无法据此断定驱动已缓存全部绘制管线。波次为子物件分批启用的帧数。单批峰值来自主线程计时，单位为微秒。','']
    by_event={(r['case'],r['event']):r for r in events}
    def count(stem,event):return by_event.get((stem,event),{}).get('count','—')
    def at(stem,event):return by_event.get((stem,event),{}).get('frame','—')
    md+=text_table(['用例','主桥数量','桥预热','海底预热','队列分帧','队列单帧峰值 μs','波次','启用峰值 μs','处理项','共用天空'],
        [[r['case']]+[count(r['case'],event) for event in ('bridge.core','bridge.primed','ocean.primed','ocean.planSlices','ocean.planPeakUs','ocean.waveFrames','ocean.peakMicroseconds','ocean.children','ocean.keepSky')] for r in records if r['window']=='Bridge'])
    md+=['下表给出各事件帧号。共用天空为 1 表示入水时走同一运行时天空材质，破折号表示旧版没有该观测点。队列完成的事件耗时只计最后一个切片，跨帧请求及准备耗时会包含调度等待。','']
    md+=text_table(['用例','桥预热','静态列表完成','桥面交接','海底队列完成','开始启用','越过水线','天空过渡','隐藏大桥','启用结束'],
        [[r['case']]+[at(r['case'],event) for event in ('bridge.primed','bridge.prepared','bridge.swap','ocean.plan','ocean.waveStart','ocean.waterline','ocean.keepSky','ocean.cut','ocean.children')] for r in records if r['window']=='Bridge'])
    if not baseline:
        md+=['R14.39 中，伴游独立、主光接力和深度到位三列为 1 时，分别表示队列避开了伴游、入水采用同一主光以及完全下潜时仍维持该路径。提前启用项来自原队列，已计入处理总数。主光列为 0 时已回退单独的海底灯。','']
        md+=text_table(['用例','伴游独立','车灯索引帧','主光接力','深度到位','到位帧','提前启用项','父组峰值 μs'],
            [[r['case'],count(r['case'],'ocean.escortOwned'),at(r['case'],'ocean.lampIndex'),count(r['case'],'ocean.sharedKey'),count(r['case'],'ocean.fullDepth'),at(r['case'],'ocean.fullDepth'),count(r['case'],'ocean.early'),count(r['case'],'ocean.rootPeakUs')] for r in records if r['window']=='Dive' and r['version']=='R14.39'])
    if not baseline:
        md+=['R14.39 的镜面事件记录发车区的材质提交数量、在水下绘制的镜面次数、启用局部细节距离限制的次数和为大型生物保留全距离的次数。局部距离事件不代表实际剔除物件数量。','']
        md+=text_table(['用例','镜面网格提交','水下镜面','限制远部细节','大型生物保护'],[[r['case']]+[count(r['case'],key) for key in ('ocean.mirrorGrid','ocean.mirrorViews','ocean.mirrorCulled','ocean.mirrorGuard')] for r in records if r['window']=='Ocean' and r['version']=='R14.39'])
    md+=['## 分段样本与慢帧','','所有样本均保留，含最慢帧。里程为该阶段的相对距离。超过阈值的帧数用于观察长尾，11.11 和 16 毫秒仅为统计阈值。','']
    md+=text_table(['区间','用例','帧数','均值','P95','P99','最大值','阶段 / 米','帧号','>11.11','>16'],
        [[r['section'],r['case'],r['frames'],fmt(r['mean']),fmt(r['p95']),fmt(r['p99']),fmt(r['peak']),f"{r['peak_stage']} / {r['peak_metres']}",r['peak_frame'],r['over11'],r['over16']] for key in WINDOWS for r in records if r['window']==key])
    md+=['[同位置样本](Marks179.csv)　[分段统计](Bridge179.csv)　[加载与预热](Events179.csv)　[慢帧明细](Slow179.csv)'+('' if baseline else '　[变化率](Changes179.csv)'),'',
        'Slow179.csv 每个区间列出最慢三帧以及超过 11.11 毫秒的全部帧，相同帧去重。另列 R166 CUT 对应的当次采样及其下一次采样，并标记采样尾部超过 3 毫秒的场次。循环计时按帧号关联，部分大项含有子阶段，不可相加。LateUpdate 含主动相机绘制，GC 和镜面计数差取相邻两次采样，事件偏移为当前帧号减最近事件帧号。帧号相邻只能说明时间关系，不能据此归因。']
    csv_file('Submit179.csv',submits);csv_file('Streaming179.csv',textures);csv_file('Mirrors179.csv',mirrors);csv_file('Marks179.csv',marks);csv_file('Bridge179.csv',records);csv_file('Events179.csv',events);csv_file('Slow179.csv',outliers)
    Path('Bridge179.md').write_bytes(('\n'.join(md)+'\n').encode('utf8'))
    for r in records:
        if r['window'] in ('Bridge','Dive','Core'):
            print(r['case'],r['window'],r['frames'],'mean',fmt(r['mean']),'P95',fmt(r['p95']),'P99',fmt(r['p99']),'max',fmt(r['peak']),'at',r['peak_metres'])
def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--inputs',type=Path,default=Path.cwd())
    parser.add_argument('--archive',type=Path,help='optional compressed reproducibility package')
    parser.add_argument('--baseline-only',action='store_true',help='produce R14.38 diagnostics only')
    parser.add_argument('--cases',choices=list(CASES),nargs='+',default=list(CASES))
    parser.add_argument('--retry',action='store_true',help='read Perf179OldRetry and Perf179Retry source names')
    parser.add_argument('--out',type=Path,help='directory for the eight CSV files and summary')
    args=parser.parse_args()
    args.inputs=args.inputs.resolve()
    if args.archive:args.archive=args.archive.resolve()
    if args.out:
        args.out.mkdir(parents=True,exist_ok=True)
        os.chdir(args.out)
    ensure(len(set(args.cases))==len(args.cases),'duplicate case')
    if args.archive:ensure(args.archive.resolve()!=args.inputs.resolve(),'archive needs a separate directory')
    records=[];events=[];outliers=[];marks=[];mirrors=[];textures=[];submits=[];platform=None
    for prefix,version in [('Old','R14.38'),('New','R14.39')]:
        if prefix=='New' and args.baseline_only:break
        for case in args.cases:
            chosen=('OldRetry' if prefix=='Old' else 'Retry') if args.retry else prefix
            stem='Perf179'+chosen+case
            hw,rec,log,slow,point,rear,scan,post=collect(args.inputs,stem,case,version,args.archive)
            if platform is None:platform=hw
            ensure(hw==platform,stem+' mixed hardware')
            records.extend(rec);events.extend(log);outliers.extend(slow);marks.extend(point);mirrors.extend(rear);textures.extend(scan);submits.extend(post)
    render(platform,records,events,outliers,marks,mirrors,textures,submits,args.cases,args.baseline_only)
if __name__=='__main__':main()
