from pathlib import Path
import csv,statistics as st
d=Path(__file__).resolve().parent
if d.name=='QA':d=d.parent/'Reports'
else:d=d.parents[1]/'VR_Art/R14_37_NEW/Reports'
def records(name):
 return [r for path in (d,d/'Retry') for r in csv.DictReader((path/(name+'177.csv')).open(encoding='utf-8-sig'))]
raw=records('Streaming')
tables=records('Bridge')
def data(rows,tag,version):
 return [r for r in rows if r['window']==tag and r['version']==version]
def mean(rows,k):
 return sum(float(r[k])*int(r['frames']) for r in rows)/sum(int(r['frames']) for r in rows)
def peak(rows,k):
 return max(float(r[k]) for r in rows)
for v in ('R14.36','R14.37'):
 for tag in ('Settled','Exit','Ocean'):
  a=data(raw,tag,v);b=data(tables,tag,v)
  assert len(a)==len(b)==6
  print(v,tag,'frames',sum(int(r['frames']) for r in a),'scan avg/max',round(mean(a,'scan_mean'),5),peak(a,'scan_max'),'peak MiB',round(peak(a,'texture_max_bytes')/1048576,3),'frame avg/max',round(mean(b,'mean'),4),peak(b,'peak'),'>16ms',sum(int(r['over16']) for r in b))
  if tag=='Ocean':
   for r in b:print(r['case'],r['p99'],r['peak'],r['peak_metres'])
