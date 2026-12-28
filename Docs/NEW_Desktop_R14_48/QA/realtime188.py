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
def emit(tag,head,data):
    buf=io.StringIO()
    w=csv.writer(buf,lineterminator='\n')
    w.writerow(head.split());w.writerows(data)
    file=rep/(tag+'188.csv')
    if '--emit' in sys.argv:file.write_bytes(buf.getvalue().encode())
    else:assert file.read_text('utf8')==buf.getvalue(),tag
def select(text,prefix):
    return [dict(item.split('=',1) for item in line.split() if '=' in item) for line in text.splitlines() if line.startswith(prefix)]
def report(tag,group):
    w=[float(r['wall_ms']) for r in group]
    dt=sum(w)/1000
    q=st.quantiles(w,n=100)
    return [tag,len(w),round(dt,3),round(len(w)/dt,3),round(st.median(w),4),round(q[94],4),round(q[98],4),round(max(w),4),group[w.index(max(w))]['metres'],*[sum(v>bound for v in w) for bound in (13.89,16.67,22.22,33.33)],int(group[-1]['mirror_frames'])-int(group[0]['mirror_frames'])]
def rows(name):return list(csv.DictReader(gzip.decompress((base/'Raw188'/(name+'.csv.gz')).read_bytes()).decode().splitlines()))
def measure(name,dst,dlss):
    unit='4K' if dst=='3840x2160' else '1440p' if dst=='2560x1440' else '1080p'
    version='R14.47' if name.startswith('Real187') else 'R14.48'
    mode='Quality' if dlss else 'Native'
    tag=[unit,mode,version]
    log=(rep/(name+'.txt')).read_text(encoding='utf8')
    prefix='R187 ' if version=='R14.47' else 'R188 '
    final=select(log,prefix+'COMPLETE')[0]
    assert final['splits']=='7' and final['finished']=='8' and final['park']=='True'
    assert final['duplicates']==final['sizeMismatch']=='0'
    assert 'ROUND BENCH done=True driver=real-time' in log
    assert 'OFFSCREEN '+dst+' samples='+('1' if dlss else '2') in log
    assert all(row['speed']=='1' and row['capture']=='0' and row['cap']=='90' for row in select(log,prefix+'LIVE'))
    if version=='R14.48':
        configs=[r for r in select(log,'R188 CONFIG') if int(r['frame'])>=180]
        assert len(configs)>=8 and final['mismatch']=='0' and final['dst']==dst
        assert all(q['valid']=='True' and q['dst']==dst and q['selected']==str(int(dlss)) and q['src']==final['src'] for q in configs)
        if dlss:
            assert int(final['updates'])>200 and 'R172 NGX valid=True' in log and 'R172 DLSS fallback' not in log
            assert all(int(r['updates'])>0 and r['ngx']=='True' for r in configs)
            assert int(final['src'].split('x')[0])<int(dst.split('x')[0])
        else:assert final['src']==dst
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
    runs.append(tag+[final.get('src',dst),dst,final.get('updates',0),final['renders'],green,finish,round(sim,4),wall,final['elapsed'],final['totalReal']])
    for label,centre,rad in [('6414',6414,100),('10670',10670,100),('Gate',1224,105),('Mountain4540',5764,100),('Stone',6890,140),('Bridge',10694,150),('Dive',13296,220),('Tunnel',13600,130),('Rift',18090,160)]:
        window=[r for r in race if abs(float(r['metres'])-centre)<=rad]
        assert len(window)>50
        line=tag+[centre,rad]+report(label,window)
        areas.append(line)
        if label in ('6414','10670'):print(label,'peak',line[12],'over16',line[15])
    for idx in sorted(range(len(race)),key=lambda j:-float(race[j]['wall_ms']))[:30]:
        row=race[idx];pre=race[max(0,idx-1)]
        hitches.append(tag+[row['frame'],labels[int(row['stage'])],row['metres'],row['seconds'],row['wall_ms'],int(row['stage']!=pre['stage']),int(row['gc0'])-int(pre['gc0']),int(row['mirror_frames'])-int(pre['mirror_frames'])])
    bins={}
    for r in race:bins.setdefault(int(r['seconds']),[]).append(r)
    for second,group in bins.items():
        w=[float(r['wall_ms']) for r in group]
        series.append(tag+[second,labels[int(group[-1]['stage'])],group[-1]['metres'],group[-1]['kmh'],len(w),round(1000*len(w)/sum(w),2),round(st.median(w),3),round(max(w),3)])
    for a in select(log,'R188 BED'):
        if a['region'] not in ('Karst','Bridge'):continue
        assert a['before']=='Loaded' and a['async']=='True'
        loc=int(a['frame'])-int(data[0]['frame'])
        regions.append(tag+[a['region'],a['clip'],a['before'],a['ms'],a['frame'],data[loc]['metres'],data[loc]['wall_ms'],data[loc+1]['wall_ms']])
tests=[('Real187NightPark','1920x1080',False)]
for n,dst in [('QHD','2560x1440'),('UHD','3840x2160')]:
    for quality in [False,True]:
        tests.append(('Real188'+n+('DQuality' if quality else '')+'NightPark',dst,quality))
for args in tests:
    if '--partial' in sys.argv and not (rep/(args[0]+'.txt')).is_file():continue
    measure(*args)
if '--partial' in sys.argv:sys.exit()
assert len(runs)==5 and len(regions)==8
key='resolution mode build '
fields='stage frames seconds fps median_ms p95_ms p99_ms max_ms max_at_m over13_89 over16_67 over22_22 over33_33 mirrors'
emit('Realtime',key+fields,out)
emit('Sectors',key+'centre_m radius_m '+fields,areas)
emit('Timeline',key+'second stage m speed samples fps median_ms max_ms',series)
emit('Clock',key+'source target ngxReads renders green finish sim_s wall_s scored_s total_s',runs)
emit('SlowFrames',key+'frame sector m seconds ms change gc0 mirror',hitches)
emit('AudioSwitch',key+'zone clip before start_ms frame metres interval_ms next_ms',regions)


# Same resolution and mode, before and after expanding the preload scope.
comparison=[]
for label,name in [('Pilot','Pilot_Real188QHDNightPark'),('Release','Real188QHDNightPark')]:
    data=rows(name)
    log=(rep/(name+'.txt')).read_text(encoding='utf8')
    assert 'ROUND BENCH done=True driver=real-time' in log
    for event,centre in [('Exit',1236),('Karst',6414),('Bridge',10670),('Slab',10734),('Ocean',13604),('Reef',13993)]:
        near=[q for q in data if abs(float(q['metres'])-centre)<=20]
        assert len(near)>25
        sound=next((x for x in select(log,'R188 BED') if x['region']==('Ridge' if event=='Exit' else event)),None)
        comparison.append([label,event,centre,len(near),round(max(float(q['wall_ms']) for q in near),3),sum(float(q['wall_ms'])>16.67 for q in near),sound['before'] if sound else '',sound['ms'] if sound else ''])
emit('PreloadPair','version event centre_m sampleCount worst_ms over16_67 priorState play_ms',comparison)
print('matched preload windows',comparison)
