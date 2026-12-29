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
def emit(tag,head,data):
    buf=io.StringIO()
    w=csv.writer(buf,lineterminator='\n')
    w.writerow(head.split());w.writerows(data)
    file=rep/(tag+'190.csv')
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
def rows(name):return list(csv.DictReader(gzip.decompress((base/'Raw190'/(name+'.csv.gz')).read_bytes()).decode().splitlines()))
def measure(name,dst,mode,tier):
    tag=['4K',mode,'R14.50']
    log=(rep/(name+'.txt')).read_text('utf8')
    final=select(log,'R190 COMPLETE')[0]
    assert final['splits']=='7' and final['finished']=='8' and final['park']=='True'
    assert final['duplicates']==final['sizeMismatch']=='0'
    assert 'ROUND BENCH done=True driver=real-time' in log
    assert 'OFFSCREEN '+dst+' samples=2' in log
    live=select(log,'R190 LIVE')
    assert all(row['speed']=='1' and row['capture']=='0' and row['cap']=='90' for row in live)
    assert len(live)>12 and all(int(r['tier'])==tier for r in live if int(r['frame'])>=180)
    assert f'tier={tier} target={tier}' in log and 'xr=False' in log and 'backend=Direct3D11' in log
    configs=[r for r in select(log,'R190 CONFIG') if int(r['frame'])>=180]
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
    for label,centre,rad in [('15102',15102,60),('18056',18056,60),('6414',6414,100),('10670',10670,100),('Gate',1224,105),('Mountain4540',5764,100),('Stone',6890,140),('Bridge',10694,150),('Dive',13296,220),('Tunnel',13600,130),('Rift',18090,160)]:
        window=[r for r in race if abs(float(r['metres'])-centre)<=rad]
        assert len(window)>50
        line=tag+[centre,rad]+report(label,window)
        areas.append(line)
        if label in ('15102','18056'):print(label,'peak',line[12],'over16',line[15])
    for idx in sorted(range(len(race)),key=lambda j:-float(race[j]['wall_ms']))[:30]:
        row=race[idx];pre=race[max(0,idx-1)]
        hitches.append(tag+[row['frame'],labels[int(row['stage'])],row['metres'],row['seconds'],row['wall_ms'],int(row['stage']!=pre['stage']),int(row['gc0'])-int(pre['gc0']),int(row['mirror_frames'])-int(pre['mirror_frames']),row['gpu_ms'],row['render_cpu_ms'],pre['gpu_ms']])
    bins={}
    for r in race:bins.setdefault(int(r['seconds']),[]).append(r)
    for second,group in bins.items():
        w=[float(r['wall_ms']) for r in group]
        series.append(tag+[second,labels[int(group[-1]['stage'])],group[-1]['metres'],group[-1]['kmh'],len(w),round(1000*len(w)/sum(w),2),round(st.median(w),3),round(max(w),3),round(st.median([float(r['gpu_ms']) for r in group]),3),round(max(float(r['gpu_ms']) for r in group),3)])
    print('GPU',split[14:],'wait',origin)
    stream=select(log,'R190 STREAM')[0]
    assert int(stream['missed'])==0 and int(stream['retire'])>0 and float(stream['light'])>=0
    for lo,hi in [(125,245),(14950,15225),(15092,15112),(15042,15162),(17996,18116),(0,22590)]:
        chunk=[r for r in race if lo<=float(r['metres'])<=hi]
        sample=max(chunk,key=lambda r:float(r['wall_ms']))
        assert len(chunk)>35
        def med(field):
            n=[float(r[field]) for r in chunk if float(r[field])>0]
            return round(st.median(n),4) if n else ''
        events.append([mode,lo,hi,len(chunk),sum(float(r['wall_ms'])>16.67 for r in chunk),med('gpu_ms'),med('render_thread_ms'),med('urp_cpu_ms')]+[sample[k] for k in 'frame metres wall_ms gpu_ms render_thread_ms urp_cpu_ms starts stops pending loading'.split()]+[stream[k] for k in 'paced retire kept dropPeak missed light'.split()])
    for mark in (15102,18056):
        for rec in race:
            if abs(float(rec['metres'])-mark)<=60:
                regions.append(tag+[mark]+[rec[k] for k in 'frame stage metres kmh seconds wall_ms gpu_ms render_cpu_ms urp_cpu_ms pending loading texture_bytes mirror_frames gc0 render_thread_ms pre_urp_ms context_begin_ms post_urp_ms starts stops'.split()])
tests=[('Real190UHDHighNightPark','3840x2160','High',2),('Real190UHDUltraNightPark','3840x2160','Ultra',3),('Real190UHDHighRepeatNightPark','3840x2160','HighRepeat',2)]
for args in tests:
    if '--partial' in sys.argv and not (rep/(args[0]+'.txt')).is_file():continue
    measure(*args)
if '--partial' in sys.argv:sys.exit()
assert len(runs)==3 and len(regions)>200
key='resolution mode build '
fields='stage frames seconds fps median_ms p95_ms p99_ms max_ms max_at_m over13_89 over16_67 over22_22 over33_33 mirrors gpu_samples gpu_mean gpu_median gpu_p95 gpu_p99 gpu_max gpu_over16 cpu_submit_median cpu_submit_max'
emit('Realtime',key+fields,out)
emit('Sectors',key+'centre_m radius_m '+fields,areas)
emit('Timeline',key+'second stage m speed samples fps median_ms max_ms gpu_median gpu_max',series)
emit('Clock',key+'source target ngxReads renders green finish sim_s wall_s scored_s total_s green_wall_s first_render_cpu_ms',runs)
emit('SlowFrames',key+'frame sector m seconds ms change gc0 mirror gpu_ms render_cpu_ms prior_gpu_ms',hitches)
emit('Window','mode begin end samples over16 gpu_med thread_med urp_med peakFrame peakMetres wall_ms gpu_ms thread_ms urp_ms starts stops pending loading paced retire kept dropPeak missed glow',events)
emit('Gates',key+'centre_m frame stage metres kmh seconds wall_ms gpu_ms render_cpu_ms urp_cpu_ms pending loading texture_bytes mirror_frames gc0 render_thread_ms pre_urp_ms context_begin_ms post_urp_ms starts stops',regions)



pairs=[]
for name,dst,mode,tier in tests:
    for tag,prefix in [('R14.49','189'),('R14.50','190')]:
        run=name.replace('190',prefix)
        if prefix=='189':run=run.replace('HighRepeat','High')
        data=rows(run)
        log=(rep/(run+'.txt')).read_text('utf8')
        final=select(log,'R'+prefix+' COMPLETE')[0]
        assert final['src']==final['dst']==dst and final['park']=='True'
        assert final['splits']=='7' and final['finished']=='8' and final['mismatch']=='0'
        assert final['duplicates']==final['sizeMismatch']=='0' and len(data)==int(final['count'])
        assert 'OFFSCREEN 3840x2160 samples=2' in log and 'ROUND BENCH done=True driver=real-time' in log
        assert all(v['speed']=='1' and v['capture']=='0' and v['tier']==str(tier) for v in select(log,'R'+prefix+' LIVE') if int(v['frame'])>=180)
        for centre in (15102,18056):
            group=[r for r in data if abs(float(r['metres'])-centre)<=60 and r['afterFinish']=='0']
            assert len(group)>85
            pairs.append([mode,tag,centre]+report('±60m',group))
emit('Matched','mode pass mark '+fields,pairs)
