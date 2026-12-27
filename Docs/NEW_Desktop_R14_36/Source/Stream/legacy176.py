"""Read R14.35's archived six new build runs for the original observation."""
from pathlib import Path
import csv,sys,gzip,io,statistics as st
def get(path):
    if path.is_file():return path.read_text('utf8')
    return gzip.decompress(Path(str(path)+'.gz').read_bytes()).decode('utf8')
out=csv.writer(sys.stdout,lineterminator='\n')
out.writerow(('case','start_m','stop_m','frames','manager_mean_ms','manager_p99_ms','manager_peak_ms','peak_at_m','wall_at_peak_ms','loading_frames','pending_peak'))
for phase in ('New','Retry'):
 for scene in ('Night','Dry','Wild'):
    stem='Perf175'+phase+scene
    base=Path(sys.argv[1] if phase=='New' or len(sys.argv)<3 else sys.argv[2])
    data=list(csv.DictReader(io.StringIO(get(base/(stem+'.csv')))))
    times={r['frame']:float(r['UpdateTextureStreamingManager']) for r in csv.DictReader(io.StringIO(get(base/(stem+'_detail.csv'))))}
    for lo,hi in [(0,1200),(1202,4450),(4452,9999)]:
        g=[r for r in data if r['stage']=='5' and lo<=int(r['metres'])<=hi]
        ts=[times[r['frame']] for r in g]
        peak=g[ts.index(max(ts))]
        out.writerow((stem,lo,hi,len(ts),round(st.mean(ts),6),round(st.quantiles(ts,n=100,method='inclusive')[98],6),max(ts),peak['metres'],peak['wall_ms'],sum(int(r['stream_loading'])>0 for r in g),max(int(r['stream_pending']) for r in g)))
