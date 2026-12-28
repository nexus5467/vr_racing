from pathlib import Path
import csv
for p in sorted(Path('.').glob('Perf182New*.csv')):
 if '_' in p.name:continue
 x=list(csv.DictReader(p.open()));d=list(csv.DictReader(p.with_name(p.stem+'_detail.csv').open()))
 for row in sorted(x[120:],key=lambda t:-float(t['wall_ms']))[:4]:
  if float(row['wall_ms'])<10:continue
  print(p.stem,row['stage'],row['metres'],row['wall_ms'],'draw',row['draw_ms'],'rear',row['rear_ms'])
  index=int(row['frame'])
  for t in (index-1,index):
   z=d[t];assert t==int(z['frame'])
   print(t,[(k,v) for k,v in z.items() if k!='frame' and float(v)>1.25])
