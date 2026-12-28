"""NEW R14.47 full-rate desktop drive. Timings are frame-to-frame wall times."""
from pathlib import Path
import re,gzip,sys,csv,io,statistics as st
qa=Path(__file__).resolve().parent
p=qa.parent/'Reports'
samples=list(csv.DictReader(gzip.decompress((qa/'Raw187/Real187NightPark.csv.gz').read_bytes()).decode().splitlines()))
def write(name,header,rows):
 b=io.StringIO()
 w=csv.writer(b,lineterminator='\n')
 w.writerow(header.split())
 w.writerows(rows)
 if '--emit' in sys.argv:(p/name).write_bytes(b.getvalue().encode())
 else:assert b.getvalue()==(p/name).read_text(encoding='utf-8'),name
labels=['City','Mountain','Stone','Exit','Bridge','Ocean','Finale']
assert set(int(q['stage']) for q in samples)==set(range(7))
assert all(int(a['frame'])+1==int(b['frame']) for a,b in zip(samples,samples[1:]))
assert int(samples[-1]['rendered'])>=len(samples)*.99
assert samples[-1]['afterFinish']=='1'
log=(p/'Real187NightPark.txt').read_text('utf-8')
green=int(re.search(r'R165 START ticks=(\d+) signal=4 ',log).group(1))
finish=next(i for i,r in enumerate(samples) if r['afterFinish']=='1')
assert 0<green<finish and len(samples)>finish+50
race=samples[green+1:finish+1]
origin=float(samples[green]['seconds'])
for r in race:r['seconds']=float(r['seconds'])-origin
wall=race[-1]['seconds']
sim=float(race[-1]['sim_s'])-float(samples[green]['sim_s'])
assert 565<wall<780 and wall*.98<sim<wall*1.02
print('green',green,'finish',finish,'drive wall and sim',wall,sim,'initialization',origin)
def report(tag,group):
 w=[float(r['wall_ms']) for r in group]
 total=sum(w)/1000
 q=st.quantiles(w,n=100)
 i=w.index(max(w))
 return [tag,len(w),round(total,3),round(len(w)/total,2),round(st.median(w),3),round(q[94],3),round(q[98],3),round(max(w),3),group[i]['metres'],*[sum(t>v for t in w) for v in (13.89,16.67,22.22,33.33)],int(group[-1]['mirror_frames'])-int(group[0]['mirror_frames'])]
stats=[report('Full',race)]+[report(label,[r for r in race if int(r['stage'])==i]) for i,label in enumerate(labels)]
stats.append(report('Grid',samples[1:green+1]))
stats.append(report('Dock',samples[finish+1:]))
write('Realtime187.csv','stage frames seconds fps median_ms p95_ms p99_ms max_ms max_at_m over13_89 over16_67 over22_22 over33_33 mirrors',stats)
timeline=[]
by_sec={}
for x in race:by_sec.setdefault(int(x['seconds']),[]).append(x)
for i,group in by_sec.items():
 if not group:continue
 w=[float(x['wall_ms']) for x in group]
 timeline.append([i,labels[int(group[-1]['stage'])],group[-1]['metres'],group[-1]['kmh'],len(w),round(1000*len(w)/sum(w),2),round(st.median(w),3),round(max(w),3)])
write('Timeline187.csv','second stage m speed samples fps median_ms max_ms',timeline)
spikes=[]
for idx in sorted(range(len(race)),key=lambda k:-float(race[k]['wall_ms']))[:30]:
 r=race[idx];prev=race[max(idx-1,0)]
 spikes.append([r['frame'],labels[int(r['stage'])],r['metres'],round(r['seconds'],6),r['wall_ms'],int(r['stage']!=prev['stage']),int(r['gc0'])-int(prev['gc0']),int(r['mirror_frames'])-int(prev['mirror_frames'])])
write('SlowFrames187.csv','frame sector m seconds ms change gc0 mirror',spikes)
for s in stats:print(*s)



zones=[]
# Full-course chainage. R164Course.Start(1)=612*2, Start(5)=6648*2.
for name,centre,radius in [('Gate',1224,105),('Course4540',4540,100),('Climb4540',1224+4540,100),('Pass',9392,140),('Bridge',10694,150),('Dive',13296,220),('Tunnel',13600,130),('Rift',18090,160)]:
 group=[r for r in race if abs(float(r['metres'])-centre)<=radius]
 assert len(group)>50
 zones.append([name,centre,radius]+report(name,group)[1:])
write('Sectors187.csv','window centre_m radius_m frames seconds fps median_ms p95_ms p99_ms max_ms max_at_m over13_89 over16_67 over22_22 over33_33 mirrors',zones)
for z in zones:print(*z)
