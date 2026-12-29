"""Check driver viewport using logged active renderer and centre projection tests."""
from pathlib import Path
import sys,math,gzip,itertools,csv,io
root=Path(__file__).resolve().parent
dest=root.parent/'Reports/Viewport191.csv'
def pct(v):
 return round(100*sum(v)/len(v),1)
def gap(v):
 return round(.2*max([len(list(g)) for b,g in itertools.groupby(v) if not b] or [0]),1)
data=[]
for p in sorted((root/'Raw191').glob('Tour*_view.csv.gz')):
 rows=[r for r in csv.DictReader(gzip.decompress(p.read_bytes()).decode().splitlines()) if r['stage']=='1']
 assert len(rows)>500
 assert all(int(r['tick'])+4==int(t['tick']) for r,t in zip(rows,rows[1:]))
 active=[int(r['active'])>0 for r in rows]
 project=[int(r['front'])>0 for r in rows]
 launch=next((i for i,v in enumerate(project) if v),len(rows))
 data.append([p.name.split('_view')[0],len(rows),rows[0]['rank'],pct(active),pct(project),round(launch*.2,1),gap(project)])
assert len(data)==22
s=io.StringIO()
writer=csv.writer(s,lineterminator='\n')
writer.writerow('run samples rankAtEntry active_pct projected110_pct firstFront_s longestNone_s'.split())
writer.writerows(data)
if '--emit' in sys.argv:dest.write_bytes(s.getvalue().encode())
else:assert dest.read_text(encoding='utf8')==s.getvalue()
print(s.getvalue())
