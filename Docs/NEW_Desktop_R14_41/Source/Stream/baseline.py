"""Audit NEW R14.40 desktop replay timings by engine frame. Python 3 + NumPy.
Pass the retained VRwork/R14 folder, not the current game's asset tree.
"""
from pathlib import Path
import csv,sys,numpy as np
root=Path(sys.argv[1])
runs=('Night','Dry','Wild','RetryWild','RetryDry','RetryNight')
def fields(path,columns):
    with path.open(encoding='utf-8-sig') as f: keys=f.readline().strip().split(',')
    rows=np.loadtxt(path,delimiter=',',skiprows=1,usecols=[keys.index(c) for c in columns.split()]).T
    return dict(zip(columns.split(),rows))
summary=[]
for name in runs:
    prefix='Perf180New'+name
    source=fields(root/(prefix+'.csv'),'stage tick metres frame wall_ms rear_ms draw_ms gc0 stream_pending stream_loading allocated_bytes texture_bytes')
    timer=fields(root/(prefix+'_detail.csv'),'frame ScriptRunBehaviourLateUpdate FixedUpdate PhysicsFixedUpdate ScriptRunBehaviourUpdate UpdatePreloading UpdateTextureStreamingManager')
    assert 'ROUND BENCH done=True' in (root/(prefix+'.log')).read_text('utf8',errors='replace')
    ix=np.searchsorted(timer['frame'],source['frame'])
    assert np.array_equal(timer['frame'][ix],source['frame'])
    w=source['wall_ms']; m=source['metres']; f=source['frame']; s=source['stage']
    rear=source['rear_ms'];draw=source['draw_ms']
    advance=lambda k:np.diff(source[k],prepend=source[k][0])
    for region,mask in (
        ('City',(s==0)&(m<=180)&(source['tick']>=120)),
        ('Ridge',(s==1)&(m<=180)),
        ('Hill',(s==1)&(m>=4490)&(m<=4590)),
        ('4540m',(s==1)&(m==4540))):
        if not mask.any():continue
        ids=np.where(mask)[0]
        i=ids[np.argmax(w[mask])]
        d=ix[i]
        summary.append(dict(run=name,area=region,n=len(ids),peak_frame=int(f[i]),peak_m=int(m[i]),peak_ms=w[i],avg_ms=w[mask].mean(),p99_ms=np.percentile(w[mask],99),
            draw_ms=draw[i],rear_ms=rear[i],fixed_ms=timer['FixedUpdate'][d],physics_ms=timer['PhysicsFixedUpdate'][d],
            late_excl_draw_ms=timer['ScriptRunBehaviourLateUpdate'][d]-draw[i],
            preload_ms=timer['UpdatePreloading'][d],scan_ms=timer['UpdateTextureStreamingManager'][d],
            gc_delta=int(advance('gc0')[i]),allocated_delta=int(advance('allocated_bytes')[i]),texture_delta=int(advance('texture_bytes')[i]),
            pending=int(source['stream_pending'][i]),loading=int(source['stream_loading'][i]),
            rear_frames=int((mask&(rear>0)).sum()),interval_with_rear=round(w[mask&(rear>0)].mean(),4) if (mask&(rear>0)).any() else '',
            interval_without_rear=round(w[mask&(rear==0)].mean(),4) if (mask&(rear==0)).any() else ''))
        if name=='Night' and region=='4540m':
            for segment in (slice(i-8,i),slice(i,i+1),slice(i+1,i+9)):
                print(segment,'wall draw fixedUpdate scan',*[round(x[segment].mean(),4) for x in (w,draw,timer['FixedUpdate'][ix],timer['UpdateTextureStreamingManager'][ix])])
p=Path(__file__).parent/'Baseline181.csv'
with p.open('w',encoding='utf8',newline='') as f:
    wr=csv.DictWriter(f,fieldnames=summary[0].keys(),lineterminator='\n')
    wr.writeheader()
    for row in summary:
        wr.writerow({k:round(v,5) if isinstance(v,float) else v for k,v in row.items()})
for region in ['City','Ridge','Hill','4540m']:
    rows=[r for r in summary if r['area']==region]
    print(region,'samples',sum(r['n'] for r in rows))
    for r in rows:
        print(r['run'],*(round(r[k],3) if r[k]!='' else '-' for k in ['peak_frame','peak_m','peak_ms','draw_ms','rear_ms','fixed_ms','physics_ms','scan_ms','interval_with_rear','interval_without_rear','gc_delta','pending','loading']))
