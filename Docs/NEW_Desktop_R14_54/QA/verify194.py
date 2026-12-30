"""Recompute both builds and every counter from the independent per-frame traces. Python 3.11+."""
from pathlib import Path
import csv,io,gzip,re,sys,math,hashlib
from collections import defaultdict,Counter
from datetime import datetime
root=Path(__file__).resolve().parent
rep=root.parent/'Reports'
raw=root/'Raw194'
def check(title,table):
    assert table
    buf=io.StringIO()
    writer=csv.DictWriter(buf,fieldnames=list(table[0]),lineterminator='\n')
    writer.writeheader()
    writer.writerows(table)
    out=rep/(title+'194.csv')
    if '--emit' in sys.argv:out.write_bytes(buf.getvalue().encode('utf8'))
    else:assert out.read_text('utf8')==buf.getvalue(),title

def entries(text,tag):
    return [dict(x.split('=',1) for x in line.split() if '=' in x) for line in text.splitlines() if line.startswith(tag)]
def p(a,q):return a[min(len(a)-1,math.ceil(len(a)*q)-1)]
def f(x):return round(x,5)
versions=('R14.53','R14.54')
choices='QHDHz90High QHDHz90Ultra QHDHz120High QHDHz120Ultra QHDHz144High QHDHz144Ultra UHDHz90Ultra'.split()
segments='City Mountain Stone Exit Bridge Ocean Finale'.split()
bins='wait_present_ms present_ms physics_ms fixed_script_ms update_script_ms late_script_ms animation_ms skin_ms render_sync_ms render_finish_ms stream_ms manual_render_ms other_ms'.split()
extra='limiter_ms residual_ms gpu_ms render_thread_ms scripts_ms render_ms mirror_cpu_ms paint_cpu_ms culler_cpu_ms'.split()
runs=[];cost=[];stepping=[];long=[];track=[];reef=[];rawCount=0
journal=(rep/'Paired194.txt').read_text('utf-8-sig')
seq=0
prior=None
for case in choices:
    for version in versions:
        seq+=1
        new=version==versions[1]
        name=('Real' if new else 'Prior')+'194'+case+'NightPark'
        public='Real194'+case+'NightPark'
        log=(rep/(name+'.txt')).read_text('utf8')
        times=[]
        for suffix in ['starting '+str(seq)+' '+version+' '+public,str(seq)+' '+version+' '+public+' exit=0 R194 COMPLETE']:
            rows=[q for q in journal.splitlines() if ' '+suffix in q]
            assert len(rows)==1,(name,suffix)
            times.append(datetime.fromisoformat(rows[0].split()[0]))
        assert 560 < (times[1]-times[0]).total_seconds()<935
        if prior:assert times[0]>=prior
        prior=times[1]
        rate=int(re.search(r'Hz(\d+)',case)[1])
        tier=2 if 'High' in case else 3
        res='2560x1440' if case.startswith('Q') else '3840x2160'
        tag=dict(test=case,version=version,cap=rate,quality=tier)
        final,=entries(log,'R194 COMPLETE')
        assert final['splits']=='7' and final['finished']=='8' and final['park']=='True'
        assert final['duplicates']==final['sizeMismatch']==final['mismatch']=='0'
        assert 'ROUND BENCH done=True driver=real-time' in log and 'R194 LOOP Wait=' in log
        assert 'OFFSCREEN '+res+' samples=2' in log and final['src']==final['dst']==res
        live=entries(log,'R194 LIVE')
        assert len(live)>12
        for rec in live:
            if int(rec['frame'])<180:continue
            assert int(rec['tier'])==tier and rec['capture']=='0' and rec['speed']=='1',rec
            assert int(rec['workers'])==(0 if new and (rate==90 or case=='QHDHz120High') else 15),rec
            assert int(rec['cap'])==rate and int(rec['nativeCap'])==(-1 if new else rate),rec
        configs=[r for r in entries(log,'R194 CONFIG') if int(r['frame'])>=180]
        assert len(configs)>=8 and all(q['valid']=='True' and q['selected']=='0' and q['dst']==q['src']==res for q in configs)
        assert f'tier={tier} target={tier}' in log and 'xr=False' in log and 'backend=Direct3D11' in log
        green=int(next(q['ticks'] for q in entries(log,'R165 START') if q['signal']=='4'))
        if new:
            state=entries(log,'R194 REEF')
            assert max(int(q['groups']) for q in state)>0
            assert state and max(int(q['off']) for q in state)<=1
            for rec in state:reef.append({**tag,**rec})
        cols=defaultdict(list)
        with gzip.open(raw/(name+'.csv.gz'),'rt',encoding='utf8') as fh:
            rd=csv.reader(fh)
            header=next(rd)
            assert len(set(header))==len(header)
            for row in rd:
                assert len(row)==len(header)
                for k,v in zip(header,row):cols[k].append(float(v))
        frames=cols['frame']
        assert len(frames)==int(final['count']) and int(final['renders'])==int(final['manualDraws'])==len(frames)-3
        assert all(n==frames[0]+i for i,n in enumerate(frames))
        assert all(n==i-2 for i,n in enumerate(cols['rendered']) if i>=3)
        rawCount+=len(frames)
        finish=cols['afterFinish'].index(1.)
        race=range(green+1,finish+1)
        wall=cols['wall_ms']
        secs=cols['seconds'][finish]-cols['seconds'][green]
        sim=cols['sim_s'][finish]-cols['sim_s'][green]
        assert 565<secs<780 and abs(sim-secs)/secs<.02
        assert cols['mirror_frames'][finish]>500
        km=cols['metres']
        assert 22090<km[finish]<22100 and 22580<km[-1]<22600,(km[finish],km[-1])
        def add(keys):
            return list(map(sum,zip(*(cols[key] for key in keys))))
        cols['residual_ms']=[a-b for a,b in zip(cols['other_ms'],cols['limiter_ms'])]
        cols['scripts_ms']=add(bins[3:6])
        cols['render_ms']=add(['render_sync_ms','render_finish_ms','manual_render_ms'])
        total=add(bins)
        assert max(abs(total[i]-cols['loop_ms'][i]) for i in race)<.0001
        assert min(cols['physics_mcycles'][i] for i in race)>=0
        assert min(cols['residual_ms'][i] for i in race)>-.01
        assert max(cols['limiter_ms'])>0 if new else max(cols['limiter_ms'])==0
        assert abs(sum(wall[i] for i in race)-secs*1000)<1
        assert abs(sum(total[i] for i in race)-secs*1000)<5
        assert sum(cols['gpu_ms'][i]>0 for i in race)>len(race)*.95
        def stats(index,label):
            a=sorted(wall[i] for i in index)
            pk=max(index,key=wall.__getitem__)
            gpu=sorted(cols['gpu_ms'][i] for i in index if cols['gpu_ms'][i]>0)
            n=len(a);sec=sum(a)/1000
            runs.append(dict(**tag,section=label,frames=n,seconds=f(sec),fps=f(n/sec),median=f(p(a,.5)),
                p95=f(p(a,.95)),p99=f(p(a,.99)),p999=f(p(a,.999)),peak=f(wall[pk]),at=km[pk],
                over16=sum(t>16.67 for t in a),over33=sum(t>33.33 for t in a),
                per10k=f(1e4*sum(t>33.33 for t in a)/n),gpuN=len(gpu),gpuMean=f(sum(gpu)/len(gpu)),gpu99=f(p(gpu,.99)),
                gpuPeak=f(gpu[-1]),aboveBudget10=sum(t>1100/rate for t in a)))
            if label in ('Full','Ocean','15100pm60'):
                for k in bins+extra+['physics_mcycles']:
                    values=sorted(cols[k][i] for i in index if k!='gpu_ms' or cols[k][i]>0)
                    cost.append(dict(**tag,section=label,metric=k,mean=f(sum(values)/len(values)),p50=f(p(values,.5)),p95=f(p(values,.95)),p99=f(p(values,.99)),p999=f(p(values,.999)),peak=f(values[-1])))
                counts=Counter(int(cols['fixed_steps'][i]) for i in index)
                for k,count in sorted(counts.items()):
                    stepping.append(dict(**tag,section=label,steps=k,frames=count,percent=f(100*count/n),physicsMean=f(sum(cols['physics_ms'][i] for i in index if cols['fixed_steps'][i]==k)/count)))
        stats(race,'Full')
        for k,section in enumerate(segments):stats([i for i in race if cols['stage'][i]==k],section)
        for mid,rad in [(15100,60),(15100,10),(14857,60),(185,60),(18056,60),(6414,60),(10670,60)]:
            stats([i for i in race if abs(km[i]-mid)<=rad],str(mid)+'pm'+str(rad))
        stats(range(1,green+1),'Grid')
        stats(range(finish+1,len(frames)),'Dock')
        byDist=defaultdict(list)
        for i in race:
            byDist[int(km[i]//100)*100].append(wall[i])
        for m,items in sorted(byDist.items()):
            track.append(dict(**tag,start=m,n=len(items),p99=f(p(sorted(items),.99)),peak=f(max(items)),over33=sum(t>33.33 for t in items)))
        near=max((i for i in race if abs(km[i]-15100)<=60),key=wall.__getitem__)
        for i in race:
            if wall[i]<=33.33 and i!=near:continue
            parts={k:f(cols[k][i]) for k in bins+extra if k!='other_ms'}
            main=max((k for k in bins[:-1]+['limiter_ms','residual_ms']),key=parts.get)
            long.append(dict(**tag,frame=int(frames[i]),section=segments[int(cols['stage'][i])],metres=km[i],ms=wall[i],flag='severe' if wall[i]>33.33 else 'window',largest=main,prev_gpu_ms=cols['gpu_ms'][i-1],physics_mcycles=cols['physics_mcycles'][i],steps=int(cols['fixed_steps'][i]),gc=int(cols['gc0'][i]-cols['gc0'][i-1]),**parts))
        print(case,version,len(race),f(len(race)/secs),sum(wall[i]>33.33 for i in race),wall[near],flush=True)
for k,v in [('Runs',runs),('Phases',cost),('Steps',stepping),('Outliers',long),('Distance',track),('Reef',reef)]:check(k,v)
print('Verified',seq,'runs with',rawCount,'frames')
