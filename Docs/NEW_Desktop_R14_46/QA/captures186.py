from pathlib import Path
import csv,gzip,sys,statistics,io
base=Path(__file__).resolve().parent
raw=base/'Raw186'
out=base.parent/'Reports/Captures186.csv'
marks=[13600,14000,14400,14800,15100,15400,15800,16150,16500,16900,17350,17700]
results=[]
for file in sorted(raw.glob("Perf186*Park.csv.gz")):
 rows=[row for row in csv.DictReader(gzip.decompress(file.read_bytes()).decode().splitlines()) if row['stage']=='5']
 times=[float(row['wall_ms']) for row in rows]
 obs=gzip.decompress((raw/file.name.replace('.csv.gz','_observe.csv.gz')).read_bytes()).decode()
 q=[row for row in csv.DictReader(obs.splitlines()) if row['stage']=='5']
 positions=[float(r['m']) for r in q]
 samples=[min(q,key=lambda r:abs(float(r['m'])-mark)) for mark in marks]
 spikes=[i for i,v in enumerate(times) if v>16.67]
 offsets=[]
 for k in spikes:
  j=min(range(len(marks)),key=lambda n:abs(int(samples[n]["tick"])-int(rows[k]["tick"])))
  offsets.append(int(rows[k]["tick"])-int(samples[j]["tick"]))
  results.append([file.name.split('.')[0],marks[j],samples[j]['m'],rows[k]['tick'],times[k],offsets[-1]])
 print(file.name,'tick offsets',offsets)
 assert len(spikes)==12 and max(map(abs,offsets))<=4 and len(set(r[1] for r in results[-12:]))==12
buf=io.StringIO()
writer=csv.writer(buf,lineterminator='\n')
writer.writerow('run capture_m nearest_observed_m tick wall_ms offset_ticks'.split())
writer.writerows(results)
if '--emit' in sys.argv:out.write_bytes(buf.getvalue().encode())
else:assert buf.getvalue()==out.read_text(encoding='utf8')
