"""Recompute desktop 1x, no-readback frame data. Python 3, no custom modules."""
from pathlib import Path
import math,gzip,sys,re,io,csv,statistics as st
base=Path(__file__).resolve().parent
rep=base.parent/'Reports'
out=[]
areas=[]
hitches=[]
runs=[]
series=[]
regions=[]
events=[]
encounters=[]
spikes=[]
aux=[]
def emit(tag,head,data):
    buf=io.StringIO()
    w=csv.writer(buf,lineterminator='\n')
    w.writerow(head.split());w.writerows(data)
    file=rep/(tag+'192.csv')
    if '--emit' in sys.argv:file.write_bytes(buf.getvalue().encode())
    else:assert file.read_text('utf8')==buf.getvalue(),tag
def select(text,prefix):
    return [dict(item.split('=',1) for item in line.split() if '=' in item) for line in text.splitlines() if line.startswith(prefix)]
def report(tag,group):
    w=[float(r['wall_ms']) for r in group]
    dt=sum(w)/1000
    q=st.quantiles(w,n=100)
    gpu=[float(r['gpu_ms']) for r in group if float(r['gpu_ms'])>0]
    cpu=[float(r['render_cpu_ms']) for r in group if float(r['render_cpu_ms'])>0]
    assert len(gpu)>=len(group)*.95,(tag,len(group),len(gpu))
    pg=st.quantiles(gpu,n=100)
    return [tag,len(w),round(dt,3),round(len(w)/dt,3),round(st.median(w),4),round(q[94],4),round(q[98],4),round(max(w),4),group[w.index(max(w))]['metres'],*[sum(v>bound for v in w) for bound in (13.89,16.67,22.22,33.33)],int(group[-1]['mirror_frames'])-int(group[0]['mirror_frames']),len(gpu),round(st.mean(gpu),4),round(st.median(gpu),4),round(pg[94],4),round(pg[98],4),round(max(gpu),4),sum(t>16.67 for t in gpu),round(st.median(cpu),4),round(max(cpu),4)]
def rows(name):return list(csv.DictReader(gzip.decompress((base/'Raw192'/(name+'.csv.gz')).read_bytes()).decode().splitlines()))
def measure(name,dst,mode,tier):
    tag=['4K',mode,'R14.52']
    log=(rep/(name+'.txt')).read_text('utf8')
    final=select(log,'R192 COMPLETE')[0]
    assert final['splits']=='7' and final['finished']=='8' and final['park']=='True'
    assert final['duplicates']==final['sizeMismatch']=='0'
    assert 'ROUND BENCH done=True driver=real-time' in log
    assert 'OFFSCREEN '+dst+' samples=2' in log
    live=select(log,'R192 LIVE')
    assert all(row['speed']=='1' and row['capture']=='0' and row['cap']=='90' for row in live)
    assert len(live)>12 and all(int(r['tier'])==tier for r in live if int(r['frame'])>=180)
    assert f'tier={tier} target={tier}' in log and 'xr=False' in log and 'backend=Direct3D11' in log
    configs=[r for r in select(log,'R192 CONFIG') if int(r['frame'])>=180]
    assert len(configs)>=8 and final['mismatch']=='0' and final['dst']==final['src']==dst
    assert all(q['valid']=='True' and q['dst']==dst and q['selected']=='0' and q['src']==dst for q in configs)
    green=int(next(q['ticks'] for q in select(log,'R165 START') if q['signal']=='4'))
    data=rows(name)
    assert len(data)==int(final['count']) and int(final['renders'])==int(final['manualDraws'])==len(data)-3
    assert all(int(p['frame'])+1==int(q['frame']) for p,q in zip(data,data[1:]))
    assert all(int(q['rendered'])==i-2 for i,q in enumerate(data) if i>=3)
    finish=next(i for i,row in enumerate(data) if row['afterFinish']=='1')
    race=data[green+1:finish+1]
    origin=float(data[green]['seconds'])
    for row in race:row['seconds']=round(float(row['seconds'])-origin,6)
    wall=race[-1]['seconds'];sim=float(race[-1]['sim_s'])-float(data[green]['sim_s'])
    assert 565<wall<780 and abs(sim-wall)/wall<.02
    assert int(race[-1]['mirror_frames'])>500
    labels='City Mountain Stone Exit Bridge Ocean Finale'.split()
    split=report('Full',race)
    print(*tag,*split)
    out.append(tag+split)
    for i,label in enumerate(labels):
        out.append(tag+report(label,[r for r in race if int(r['stage'])==i]))
    out.append(tag+report('Grid',data[1:green+1]))
    out.append(tag+report('Dock',data[finish+1:]))
    runs.append(tag+[final.get('src',dst),dst,final.get('updates',0),final['renders'],green,finish,round(sim,4),wall,final['elapsed'],final['totalReal'],round(origin,4),data[3]['render_cpu_ms']])
    for label,centre,rad in [('185',185,60),('14812',14812,60),('15102',15102,60),('18056',18056,60),('6414',6414,100),('10670',10670,100),('Gate',1224,105),('Mountain4540',5764,100),('Stone',6890,140),('Bridge',10694,150),('Dive',13296,220),('Tunnel',13600,130),('Rift',18090,160)]:
        window=[r for r in race if abs(float(r['metres'])-centre)<=rad]
        assert len(window)>50
        line=tag+[centre,rad]+report(label,window)
        areas.append(line)
        if label in ('185','14812','15102','18056'):print(label,'peak',line[12],'over16',line[15])
    for idx in sorted(range(len(race)),key=lambda j:-float(race[j]['wall_ms']))[:30]:
        row=race[idx];pre=race[max(0,idx-1)]
        hitches.append(tag+[row['frame'],labels[int(row['stage'])],row['metres'],row['seconds'],row['wall_ms'],int(row['stage']!=pre['stage']),int(row['gc0'])-int(pre['gc0']),int(row['mirror_frames'])-int(pre['mirror_frames']),row['gpu_ms'],row['render_cpu_ms'],pre['gpu_ms']])
    for idx in (i for i,r in enumerate(race) if float(r['wall_ms'])>16.67):
        for offset in range(-2,3):
            if 0<=idx+offset<len(race):
                rec=race[idx+offset]
                spikes.append([mode,race[idx]['frame'],offset,labels[int(rec['stage'])]]+[rec[k] for k in 'frame metres wall_ms gpu_ms render_thread_ms render_cpu_ms urp_cpu_ms gc0 starts stops mirror_frames pending loading mirror_cpu_ms paint_cpu_ms culler_cpu_ms'.split()])
    bins={}
    for r in race:bins.setdefault(int(r['seconds']),[]).append(r)
    for second,group in bins.items():
        w=[float(r['wall_ms']) for r in group]
        series.append(tag+[second,labels[int(group[-1]['stage'])],group[-1]['metres'],group[-1]['kmh'],len(w),round(1000*len(w)/sum(w),2),round(st.median(w),3),round(max(w),3),round(st.median([float(r['gpu_ms']) for r in group]),3),round(max(float(r['gpu_ms']) for r in group),3)])
    print('GPU',split[14:],'wait',origin)
    stream=select(log,'R192 STREAM')[0]
    assert int(stream['missed'])==0 and int(stream['retire'])>0 and float(stream['light'])>=0
    life=select(log,'R192 CREATURE')[0]
    load=select(log,'R192 LOAD')[0]
    assert int(life['escortCount'])>=1 and int(life['leadCount'])>=1
    ocean=[r for r in race if r['stage']=='5']
    for kind in ['mirror_cpu_ms','paint_cpu_ms','culler_cpu_ms']:
        times=[float(row[kind]) for row in ocean if float(row[kind])>0]
        if kind!='paint_cpu_ms' or tier==3:assert times,kind
        aux.append([mode,kind,len(times),round(st.median(times),4) if times else 0,round(st.quantiles(times,n=100)[98],4) if len(times)>1 else 0,max(times,default=0),sum(float(r['paint_cpu_ms'])>0 and float(r['mirror_cpu_ms'])>0 for r in ocean),load['cruise'],load['stagger'],stream['quiet']])
    for who,actor in [('Escort','escort'),('Lead','lead')]:
        encounters.append([mode,who,*[life[actor+k] for k in ('Count','M','Look','Eye','Lung','Tail')],stream['light'],stream['scenery'],stream['retire'],load['mirrorMoved'],load['wakeReuse']])
    for lo,hi in [(125,245),(14950,15225),(15092,15112),(15042,15162),(17996,18116),(0,22590)]:
        chunk=[r for r in race if lo<=float(r['metres'])<=hi]
        sample=max(chunk,key=lambda r:float(r['wall_ms']))
        assert len(chunk)>35
        def med(field):
            n=[float(r[field]) for r in chunk if float(r[field])>0]
            return round(st.median(n),4) if n else ''
        events.append([mode,lo,hi,len(chunk),sum(float(r['wall_ms'])>16.67 for r in chunk),med('gpu_ms'),med('render_thread_ms'),med('urp_cpu_ms')]+[sample[k] for k in 'frame metres wall_ms gpu_ms render_thread_ms urp_cpu_ms starts stops pending loading'.split()]+[stream[k] for k in 'paced retire kept dropPeak missed light'.split()])
    for mark in (185,14812,15102,18056):
        for rec in race:
            if abs(float(rec['metres'])-mark)<=60:
                regions.append(tag+[mark]+[rec[k] for k in 'frame stage metres kmh seconds wall_ms gpu_ms render_cpu_ms urp_cpu_ms pending loading texture_bytes mirror_frames gc0 render_thread_ms pre_urp_ms context_begin_ms post_urp_ms starts stops mirror_cpu_ms paint_cpu_ms culler_cpu_ms'.split()])
tests=[('Real192UHDHighNightPark','3840x2160','High',2),('Real192UHDUltraNightPark','3840x2160','Ultra',3),('Real192UHDHighRepeatNightPark','3840x2160','HighRepeat',2),('Real192UHDUltraRepeatNightPark','3840x2160','UltraRepeat',3)]
for args in tests:
    if '--partial' in sys.argv and not (rep/(args[0]+'.txt')).is_file():continue
    measure(*args)
if '--partial' in sys.argv:sys.exit()
assert len(runs)==4 and len(regions)>200
key='resolution mode build '
fields='stage frames seconds fps median_ms p95_ms p99_ms max_ms max_at_m over13_89 over16_67 over22_22 over33_33 mirrors gpu_samples gpu_mean gpu_median gpu_p95 gpu_p99 gpu_max gpu_over16 cpu_submit_median cpu_submit_max'
emit('Realtime',key+fields,out)
emit('Sectors',key+'centre_m radius_m '+fields,areas)
emit('Timeline',key+'second stage m speed samples fps median_ms max_ms gpu_median gpu_max',series)
emit('Clock',key+'source target ngxReads renders green finish sim_s wall_s scored_s total_s green_wall_s first_render_cpu_ms',runs)
emit('SlowFrames',key+'frame sector m seconds ms change gc0 mirror gpu_ms render_cpu_ms prior_gpu_ms',hitches)
emit('Aux','mode action samples median_ms p99_ms max_ms same_frame cruise staggered quiet',aux)
emit('Encounter','mode creature events firstMetres look gaze inhale tailDegrees globalLight scenery retired mirrorShift wakeReuse',encounters)
emit('Window','mode begin end samples over16 gpu_med thread_med urp_med peakFrame peakMetres wall_ms gpu_ms thread_ms urp_ms starts stops pending loading paced retire kept dropPeak missed glow',events)
emit('Spikes','mode peakFrame delta stage frame metres wall_ms gpu_ms render_thread_ms render_cpu_ms urp_cpu_ms gc0 starts stops mirror_frames pending loading mirror_cpu_ms paint_cpu_ms culler_cpu_ms',spikes)
emit('Gates',key+'centre_m frame stage metres kmh seconds wall_ms gpu_ms render_cpu_ms urp_cpu_ms pending loading texture_bytes mirror_frames gc0 render_thread_ms pre_urp_ms context_begin_ms post_urp_ms starts stops mirror_cpu_ms paint_cpu_ms culler_cpu_ms',regions)



baseline=[]
def cross(name,build,mode,prefix):
    log=(rep/(name+'.txt')).read_text('utf8')
    last=select(log,'R'+prefix+' COMPLETE')[0]
    series=rows(name)
    green=int(next(q['ticks'] for q in select(log,'R165 START') if q['signal']=='4'))
    end=next(i for i,r in enumerate(series) if r['afterFinish']=='1')
    assert last['src']==last['dst']=='3840x2160' and last['splits']=='7' and last['finished']=='8' and last['park']=='True'
    assert last['duplicates']==last['sizeMismatch']==last['mismatch']=='0' and int(last['count'])==len(series)
    assert 'ROUND BENCH done=True driver=real-time' in log and 'OFFSCREEN 3840x2160 samples=2' in log
    live=select(log,'R'+prefix+' LIVE')
    assert len(live)>15 and all(q['speed']=='1' and q['capture']=='0' and q['tier']==('2' if 'High' in mode else '3') for q in live if int(q['frame'])>180)
    grp=series[green+1:end+1]
    assert abs(float(grp[-1]['seconds'])-float(grp[0]['seconds'])-634)<2
    for k,group in [('Full',grp),('Ocean',[q for q in grp if q['stage']=='5'])]:
        baseline.append([build,mode]+report(k,group))
pairs=[]
for name,dst,mode,tier in tests:
    for tag,prefix in [('R14.51','191'),('R14.52','192')]:
        run=name.replace('192',prefix)

        cross(run,tag,mode,prefix)
        data=rows(run)
        log=(rep/(run+'.txt')).read_text('utf8')
        final=select(log,'R'+prefix+' COMPLETE')[0]
        assert final['src']==final['dst']==dst and final['park']=='True'
        assert final['splits']=='7' and final['finished']=='8' and final['mismatch']=='0'
        assert final['duplicates']==final['sizeMismatch']=='0' and len(data)==int(final['count'])
        assert 'OFFSCREEN 3840x2160 samples=2' in log and 'ROUND BENCH done=True driver=real-time' in log
        assert all(v['speed']=='1' and v['capture']=='0' and v['tier']==str(tier) for v in select(log,'R'+prefix+' LIVE') if int(v['frame'])>=180)
        for centre in (185,14812,15102,18056):
            group=[r for r in data if abs(float(r['metres'])-centre)<=60 and r['afterFinish']=='0']
            assert len(group)>85
            pairs.append([mode,tag,centre]+report('±60m',group))
emit('Matched','mode pass mark '+fields,pairs)


cross('Control192','R14.51 repeat','Ultra','192')
emit('Session','build mode '+fields,baseline)
