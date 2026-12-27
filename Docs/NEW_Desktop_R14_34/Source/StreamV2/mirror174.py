"""Compare display-independent mirror and non-mirror DrawFrame costs.
Supply raw CSV paths or the corresponding gzipped replay files."""
from pathlib import Path
import sys,csv,statistics,gzip,io
def show(file):
    encoded=Path(file).read_bytes()
    if str(file).endswith('.gz'):encoded=gzip.decompress(encoded)
    x=list(csv.DictReader(io.StringIO(encoded.decode('utf8'))))
    rows=[r for r in x if r['stage']=='5']
    assert len(rows)>=2000
    for r in rows:
        r['mirror']=int(r['mirror_frames'])>int(x[int(r['tick'])-1]['mirror_frames'])
    for lo,hi in ((570,834),(836,1200),(1202,8000)):
        for m in (False,True):
            sel=[r for r in rows if lo<=int(r['metres'])<=hi and r['mirror']==m]
            if not sel:continue
            draw=[float(r['draw_ms']) for r in sel]
            peak=sel[draw.index(max(draw))]
            wall=[float(r['wall_ms']) for r in sel]
            print(','.join(map(str,[Path(file).name.split('.')[0],lo,hi,int(m),len(sel),
                round(statistics.mean(draw),4),round(statistics.median(draw),4),round(max(draw),4),peak['metres'],
                round(statistics.mean(wall),4),round(max(wall),4),sel[wall.index(max(wall))]['metres']])))
if __name__=='__main__':
    print('case,start_m,stop_m,mirror,n,draw_mean_ms,draw_median_ms,draw_max_ms,max_draw_at_m,wall_mean_ms,wall_max_ms,max_wall_at_m')
    for p in sys.argv[1:]:show(p)
