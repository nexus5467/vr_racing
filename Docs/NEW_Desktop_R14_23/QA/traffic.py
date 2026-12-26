"""Recompute the reported event counts from captured records."""
from pathlib import Path
import csv,gzip
base=Path(__file__).resolve().parent
rep=base.parent/'Reports'
def read(name):
 with (rep/(name+'.csv')).open(encoding='utf8') as f:return list(csv.DictReader(f))
cases=read('Drivers')
races=read('Races')
tests=read('Vehicles')
assert len(cases)==len(races)==len(tests)==170
assert len(set((e['case'],e['slot']) for e in cases))==170
events='attack pass defence mistake recovery yield touch rub push'.split()
for row,t,a in zip(cases,tests,races):
 assert row['case']==t['case']==a['case'] and row['slot']==t['car']==a['slot']
 assert [int(row[f'model{j}']) for j in range(3)]==[0,1,5]
 assert [int(row[f'style{j}']) for j in range(3)]==[2,1,0]
 assert row['mistake']==row['recovery'] and row['touch']==row['rub']==row['push']
 assert 0<=float(row['dv_mps'])<=.2801 and t['result']=='True' and a['overlap']=='0'
 if row['guard']=='True':
  assert row['push']=='0' and float(row['dv_mps'])==0
 if int(row['touch']):
  assert row['guard']=='False' and row['mode']=='0' and 2990<=float(row['at_m'])<=3182
 if t['case'] in ('jump','coast'):
  assert t['flights']==t['landings']=='1' and float(a['simultaneous'])>0
 if t['case']!='fall':assert a['mask']=='7' and a['count']=='3' and a['P'] in ['1','2','3','4']
seen={}
with gzip.open(base/'pace.csv.gz','rt') as f:
 for a in csv.DictReader(f):
  key=a['case'],a['slot'],a['index']
  z=float(a['other_z'])
  assert z>=seen.get(key,0),key
  seen[key]=z
assert len(seen)==510
def group(name,items):
 totals=[sum(int(e[m]) for e in items) for m in events]
 return [name,len(items),*totals,f"{max(float(e['dv_mps']) for e in items):.4f}"]
scenarios=['duel','error','nudge','guard']
ordinary=[e for e in cases if e['case'] not in scenarios+['fall']]
assert len(ordinary)==110
rows=[group('ordinary',ordinary)]
for key in ['normal','main',*scenarios,'fall']:
 rows.append(group(key,[e for e in cases if e['case']==key]))
for e in cases:
 if e['case']=='nudge' and int(e['touch']):
  mate=next(m for m in cases if m['case']=='guard' and m['slot']==e['slot'])
  assert float(e['z_min_gap_m'])<float(mate['z_min_gap_m'])<900
assert sum(int(t['pass']) for t in ordinary)>0
assert sum(int(t['touch']) for t in ordinary)>0
with (rep/'DriverSummary.csv').open('w',encoding='utf8',newline='') as f:
 w=csv.writer(f,lineterminator='\n')
 w.writerow(['case','count',*events,'peak_dv'])
 w.writerows(rows)
print('Validated 170 tests, 510 rival paths, pairwise guard and standard contacts')
